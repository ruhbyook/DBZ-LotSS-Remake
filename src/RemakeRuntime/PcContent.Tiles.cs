using System.IO.Compression;
using System.Runtime.InteropServices;

namespace DbzLotss.RemakeRuntime;

public sealed partial class PcContent
{
    // One small independent dictionary per neighbourhood of related images.
    // Page boundaries cap random-access cost even on the first frame of a scene.
    private sealed record TilePage(int Count, int TileCount, int References);
    private sealed record TileLocation(PcImage Image, int Page, int Offset);
    private readonly Dictionary<string, TileLocation> tileLocations = new(StringComparer.Ordinal);
    private readonly Dictionary<int, (byte[] Tiles, int[] Order)> tileCache = [];
    private readonly Queue<int> tileQueue = new();
    private static string PageName(int page) => $"tiles/{page}.bin";
    private static int Cells(PcImage image) => ((image.Width + 7) / 8) * ((image.Height + 7) / 8);

    private sealed class TileComparer : IEqualityComparer<byte[]>
    {
        public bool Equals(byte[]? x, byte[]? y) => x.AsSpan().SequenceEqual(y);
        public int GetHashCode(byte[] key)
        {
            var hash = new HashCode();
            hash.AddBytes(key);
            return hash.ToHashCode();
        }
    }

    private static void PackTiles(ZipArchive input, ZipArchive output, List<PcImage> images, List<TilePage> pages)
    {
        int first = 0;
        var cell = new byte[256];
        while (first < images.Count)
        {
            var tiles = new Dictionary<byte[], int>(new TileComparer());
            var order = new List<int>();
            var start = first;
            while (first < images.Count && order.Count < 65536)
            {
                var image = images[first++];
                ValidateImageMetadata(image);
                var pixels = new byte[checked(image.Width * image.Height * 4)];
                using var source = input.GetEntry(image.Entry)!.Open();
                source.ReadExactly(pixels);
                ValidateImagePixels(image, pixels);
                for (int y = 0; y < image.Height; y += 8)
                for (int x = 0; x < image.Width; x += 8)
                {
                    if (y + 8 > image.Height || x + 8 > image.Width) Array.Clear(cell);
                    int width = Math.Min(8, image.Width - x) * 4;
                    for (int row = 0; row < 8 && y + row < image.Height; row++)
                        Buffer.BlockCopy(pixels, ((y + row) * image.Width + x) * 4, cell, row * 32, width);
                    if (!tiles.TryGetValue(cell, out var index))
                    {
                        index = tiles.Count;
                        tiles.Add(cell, index);
                        cell = new byte[256];
                    }
                    order.Add(index);
                }
            }
            using var writer = new BinaryWriter(output.CreateEntry(PageName(pages.Count)).Open());
            pages.Add(new(first - start, tiles.Count, order.Count));
            var palette = new Dictionary<uint, int>();
            foreach (var tile in tiles.Keys)
                foreach (var color in MemoryMarshal.Cast<byte, uint>(tile))
                    palette.TryAdd(color, palette.Count);
            bool indexed = palette.Count <= 256;
            writer.Write(indexed ? palette.Count : 0);
            if (indexed) foreach (var color in palette.Keys) writer.Write(color);
            var indices = new byte[64];
            foreach (var tile in tiles.Keys)
            {
                if (!indexed) writer.Write(tile);
                else
                {
                    var colors = MemoryMarshal.Cast<byte, uint>(tile);
                    for (int i = 0; i < 64; i++) indices[i] = (byte)palette[colors[i]];
                    writer.Write(indices);
                }
            }
            foreach (var index in order) writer.Write7BitEncodedInt(index);
        }
    }

    private void IndexTiles(List<TilePage> pages)
    {
        var images = poseBank == null ? Data.Images : Data.Images.Where(i => !IsCharacter(i)).ToList();
        var next = 0;
        for (int page = 0; page < pages.Count; page++)
        {
            var info = pages[page];
            if (info.Count < 1 || info.Count > images.Count - next ||
                info.References is < 1 or > 1114112 || info.TileCount < 1 || info.TileCount > info.References ||
                archive.GetEntry(PageName(page)) is null)
                throw new InvalidDataException("Invalid tile page.");
            int offset = 0;
            for (int i = 0; i < info.Count; i++)
            {
                var image = images[next++];
                tileLocations.Add(image.Entry, new(image, page, offset));
                offset = checked(offset + Cells(image));
            }
            if (offset != info.References) throw new InvalidDataException("Invalid tile count.");
        }
        if (next != images.Count) throw new InvalidDataException("Incomplete image coverage.");
    }

    private byte[] ReadTiles(TileLocation location)
    {
        int page = location.Page;
        if (!tileCache.TryGetValue(page, out var decoded))
        {
            var info = compact!.Pages[page];
            // The variable-length tile indices need small reads. Do not ask
            // DeflateStream to inflate one byte at a time for every cell.
            using var reader = new BinaryReader(new BufferedStream(
                archive.GetEntry(PageName(page))!.Open(), 64 * 1024));
            int count = reader.ReadInt32();
            if (count is < 0 or > 256) throw new InvalidDataException("Invalid tile palette.");
            var palette = new uint[count];
            for (int i = 0; i < count; i++) palette[i] = reader.ReadUInt32();
            var tiles = new byte[info.TileCount * 256];
            if (count == 0) reader.BaseStream.ReadExactly(tiles);
            else
            {
                var colors = MemoryMarshal.Cast<byte, uint>(tiles.AsSpan());
                var indices = new byte[colors.Length];
                reader.BaseStream.ReadExactly(indices);
                for (int i = 0; i < colors.Length; i++)
                    colors[i] = indices[i] < count ? palette[indices[i]] : throw new InvalidDataException("Invalid tile color.");
            }
            var order = new int[info.References];
            for (int i = 0; i < order.Length; i++)
            {
                order[i] = reader.Read7BitEncodedInt();
                if ((uint)order[i] >= info.TileCount) throw new InvalidDataException("Invalid tile index.");
            }
            if (reader.BaseStream.ReadByte() != -1) throw new InvalidDataException("Trailing tile data.");
            if (tileQueue.Count >= 4) tileCache.Remove(tileQueue.Dequeue());
            tileQueue.Enqueue(page);
            tileCache.Add(page, decoded = (tiles, order));
        }
        var image = location.Image;
        var bytes = new byte[checked(image.Width * image.Height * 4)];
        int cell = location.Offset;
        for (int y = 0; y < image.Height; y += 8)
        for (int x = 0; x < image.Width; x += 8)
        {
            var offset = decoded.Order[cell++] * 256;
            int width = Math.Min(8, image.Width - x) * 4;
            for (int row = 0; row < 8 && y + row < image.Height; row++)
                Buffer.BlockCopy(decoded.Tiles, offset + row * 32, bytes, ((y + row) * image.Width + x) * 4, width);
        }
        return bytes;
    }
}
