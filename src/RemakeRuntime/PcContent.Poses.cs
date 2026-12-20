using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace DbzLotss.RemakeRuntime;

public sealed partial class PcContent
{
    private const string PoseEntry = "actors/parts.json";
    private sealed record Shape(int Width, int Height, byte[] Indices);
    private sealed record Placement(int X, int Y, int Shape, int Palette, bool Mirror);
    private sealed record PoseBank(Shape[] Shapes, uint[][] Palettes, Placement[][] Poses, int[] Images);
    private readonly Dictionary<string, (PcImage Image, int Index)> poseLocations = new(StringComparer.Ordinal);
    private Lazy<PoseBank>? poseBank;

    private static bool IsCharacter(PcImage image) =>
        image.Id.StartsWith("actors/", StringComparison.Ordinal) ||
        image.Id.StartsWith("field/player/", StringComparison.Ordinal) ||
        image.Id.StartsWith("field/npc/", StringComparison.Ordinal);

    // Keep individual image identities, origins, depth and column masks. Even
    // identical-looking characters can have different anchors or mod overrides.
    private void IndexPoses(string checksum)
    {
        if (archive.GetEntry(PoseEntry)?.Length is not (> 0 and <= 32000000))
            throw new InvalidDataException("Missing character parts.");
        foreach (var image in Data.Images.Where(IsCharacter))
            poseLocations.Add(image.Entry, (image, poseLocations.Count));
        poseBank = new(() =>
        {
            var bytes = Read(PoseEntry);
            if (Digest(bytes) != checksum) throw new InvalidDataException("Character bank checksum failed.");
            var bank = JsonSerializer.Deserialize<PoseBank>(bytes);
            if (bank == null || bank.Images.Length != poseLocations.Count ||
                bank.Images.Any(p => (uint)p >= bank.Poses.Length) ||
                bank.Shapes.Any(s => s.Width < 1 || s.Height < 1 || (long)s.Width * s.Height != s.Indices.Length))
                throw new InvalidDataException("Invalid character pose directory.");
            return bank;
        });
    }

    private static byte[] Compose(PoseBank bank, PcImage image, int index)
    {
        var pixels = new byte[checked(image.Width * image.Height * 4)];
        var destination = MemoryMarshal.Cast<byte, uint>(pixels.AsSpan());
        foreach (var part in bank.Poses[bank.Images[index]])
        {
            if ((uint)part.Shape >= bank.Shapes.Length || (uint)part.Palette >= bank.Palettes.Length)
                throw new InvalidDataException("Missing character part.");
            var shape = bank.Shapes[part.Shape];
            var colors = bank.Palettes[part.Palette];
            if (part.X < 0 || part.Y < 0 || part.X > image.Width - shape.Width || part.Y > image.Height - shape.Height)
                throw new InvalidDataException("Character part outside pose.");
            for (int y = 0; y < shape.Height; y++)
            for (int x = 0; x < shape.Width; x++)
            {
                var color = shape.Indices[y * shape.Width + (part.Mirror ? shape.Width - x - 1 : x)];
                if (color >= colors.Length) throw new InvalidDataException("Character color outside palette.");
                destination[(part.Y + y) * image.Width + part.X + x] = colors[color];
            }
        }
        return pixels;
    }

    // Only the compiler needs full reference poses. First discard exact copies,
    // then find which 8x8 cells travel together across the remaining poses.
    private sealed record PoseSource(PcImage Image, uint[] Pixels, int[] Cells);
    private static byte[] PackPoses(ZipArchive input, IEnumerable<PcImage> images)
    {
        return JsonSerializer.SerializeToUtf8Bytes(CompilePoses(images, image =>
        {
            using var raw = input.GetEntry(image.Entry)!.Open();
            var bytes = new byte[checked(image.Width * image.Height * 4)];
            raw.ReadExactly(bytes);
            return bytes;
        }));
    }

    internal static Lazy<byte[]>[] CompileSheet(PcImage[] images, Dictionary<string, byte[]> source)
    {
        var bank = CompilePoses(images, image => source[image.Id]);
        return images.Select((image, index) => new Lazy<byte[]>(() => Compose(bank, image, index))).ToArray();
    }

    private static PoseBank CompilePoses(IEnumerable<PcImage> images, Func<PcImage, byte[]> read)
    {
        var unique = new Dictionary<(int, int, string), int>();
        var sources = new List<PoseSource>();
        var ids = new List<int>();
        var tiles = new Dictionary<byte[], int>(new TileComparer());
        var owners = new List<HashSet<int>> { new() };
        foreach (var image in images)
        {
            ValidateImageMetadata(image);
            var bytes = read(image);
            ValidateImagePixels(image, bytes);
            var key = (image.Width, image.Height, image.Sha256);
            if (unique.TryGetValue(key, out int shared)) { ids.Add(shared); continue; }
            int pose = sources.Count;
            unique.Add(key, pose);
            ids.Add(pose);
            var cells = new int[Cells(image)];
            var stride = (image.Width + 7) / 8;
            for (int i = 0; i < cells.Length; i++)
            {
                int x = i % stride * 8, y = i / stride * 8;
                var cell = new byte[256];
                for (int row = 0; row < 8 && y + row < image.Height; row++)
                    Buffer.BlockCopy(bytes, ((y + row) * image.Width + x) * 4, cell, row * 32, Math.Min(8, image.Width - x) * 4);
                if (!cell.AsSpan().ContainsAnyExcept((byte)0)) continue;
                if (!tiles.TryGetValue(cell, out var tile))
                {
                    tile = owners.Count;
                    tiles.Add(cell, tile);
                    owners.Add(new());
                }
                owners[tile].Add(pose);
                cells[i] = tile;
            }
            sources.Add(new(image, MemoryMarshal.Cast<byte, uint>(bytes.AsSpan()).ToArray(), cells));
        }

        // Adjacent cells with identical reuse sets make a single moving part.
        // For example, several punches can share the legs while the arm moves.
        var groups = new Dictionary<HashSet<int>, int>(HashSet<int>.CreateSetComparer());
        var labels = new int[owners.Count];
        for (int i = 1; i < owners.Count; i++)
        {
            groups.TryAdd(owners[i], groups.Count + 1);
            labels[i] = groups[owners[i]];
        }
        var shapes = new List<Shape>();
        var palettes = new List<uint[]>();
        var shapeIds = new Dictionary<byte[], int>(new TileComparer());
        var paletteIds = new Dictionary<byte[], int>(new TileComparer());

        Placement[] Assemble(PoseSource source)
        {
            var result = new List<Placement>();
            int width = source.Image.Width, height = source.Image.Height;
            var grid = source.Cells.Select(cell => labels[cell]).ToArray();
            int stride = (width + 7) / 8;
            for (int i = 0; i < grid.Length; i++)
            {
                var group = grid[i];
                if (group == 0) continue;
                int columns = 1, rows = 1;
                while (i % stride + columns < stride && grid[i + columns] == group) columns++;
                while (i + rows * stride < grid.Length &&
                    !grid.AsSpan(i + rows * stride, columns).ContainsAnyExcept(group)) rows++;
                for (int r = 0; r < rows; r++) Array.Clear(grid, i + r * stride, columns);

                int x = i % stride * 8, y = i / stride * 8;
                int w = Math.Min(width - x, columns * 8), h = Math.Min(height - y, rows * 8);
                // Normalize color order independently of the character palette.
                // Match a horizontal reflection too, without flipping its masks.
                for (int direction = 0; direction < 2; direction++)
                {
                    var indices = new byte[w * h + 4];
                    BitConverter.TryWriteBytes(indices.AsSpan(), w);
                    var colors = new Dictionary<uint, byte>();
                    for (int row = 0; row < h; row++)
                    for (int col = 0; col < w; col++)
                    {
                        var color = source.Pixels[(y + row) * width + x + (direction == 0 ? col : w - 1 - col)];
                        if (!colors.TryGetValue(color, out var slot))
                            colors.Add(color, slot = checked((byte)colors.Count));
                        indices[4 + row * w + col] = slot;
                    }
                    if (!shapeIds.TryGetValue(indices, out var shape))
                    {
                        if (direction == 0) continue;
                        shapeIds.Add(indices, shape = shapes.Count);
                        shapes.Add(new(w, h, indices[4..]));
                    }
                    var palette = colors.Keys.ToArray();
                    var key = MemoryMarshal.AsBytes(palette.AsSpan()).ToArray();
                    if (!paletteIds.TryGetValue(key, out var id))
                    {
                        paletteIds.Add(key, id = palettes.Count);
                        palettes.Add(palette);
                    }
                    result.Add(new(x, y, shape, id, direction != 0));
                    break;
                }
            }
            return result.ToArray();
        }
        var poses = sources.Select(Assemble).ToArray();
        return new PoseBank(shapes.ToArray(), palettes.ToArray(), poses, ids.ToArray());
    }
}
