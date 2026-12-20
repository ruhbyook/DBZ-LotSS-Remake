using System.Buffers.Binary;
using System.Drawing;
using System.Drawing.Imaging;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakePc;

internal static partial class PcModTools
{
    internal static string ModsDirectory => Path.Combine(Program.GameDirectory, "mods");
    internal static PcContent LoadPlayable(string contentPath, string? selected = null, bool disabled = false)
    {
        var content = Program.LoadGameContent(contentPath);
        try { ApplySelected(content, ModsDirectory, selected, disabled); return content; }
        catch { content.Dispose(); throw; }
    }
    internal static void ApplySelected(PcContent content, string modsDirectory, string? selected, bool disabled = false)
    {
        var directory = PcModFiles.Select(modsDirectory, selected, disabled);
        if (directory is not null)
        {
            try { content.ApplyMod(directory, ReadPng); }
            catch (Exception ex) when (ex is IOException or InvalidDataException or ArgumentException or UnauthorizedAccessException)
            { throw new InvalidDataException($"Could not load mod '{Path.GetFileName(directory)}': {ex.Message}\nFix its files or launch with --no-mods.", ex); }
        }
    }
    internal static string? SaveDirectory(PcContent content) => content.Mod is {} mod ? SaveDirectory(mod.Id) : null;
    // Studio playtests keep their own saves next to the player's mod saves.
    internal static string SaveDirectory(string id, bool test = false, string? root = null) =>
        Path.Combine(root ?? PcPlayerSaveStore.DefaultDirectory, test ? "studio-tests" : "mods", id);

    internal static byte[] ReadPng(string path, int width, int height)
    {
        Span<byte> header = stackalloc byte[24];
        using (var stream = File.OpenRead(path)) stream.ReadExactly(header);
        ReadOnlySpan<byte> signature = [137, 80, 78, 71, 13, 10, 26, 10];
        if (!header[..8].SequenceEqual(signature) || !header.Slice(12, 4).SequenceEqual("IHDR"u8) ||
            BinaryPrimitives.ReadInt32BigEndian(header[16..]) != width || BinaryPrimitives.ReadInt32BigEndian(header[20..]) != height)
            throw new InvalidDataException($"{Path.GetFileName(path)} must be a {width} x {height} PNG. Keep the exported canvas size.");
        using var bitmap = new Bitmap(path);
        var rgba = new byte[checked(width * height * 4)];
        // A saga can have millions of sheet pixels. Lock once instead of
        // making a GDI+ call per pixel. Use straight alpha for mod revisions.
        var bits = bitmap.LockBits(new(0, 0, width, height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try
        {
            for (var y = 0; y < height; y++)
                Marshal.Copy(bits.Scan0 + y * bits.Stride, rgba, y * width * 4, width * 4);
        }
        finally { bitmap.UnlockBits(bits); }
        for (int i = 0; i < rgba.Length; i += 4)
            (rgba[i], rgba[i + 2]) = (rgba[i + 2], rgba[i]);
        return rgba;
    }
    internal static void WritePng(string path, byte[] rgba, int width, int height)
    {
        if (File.Exists(path)) throw new IOException("Choose a new PNG filename: " + path);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        using var bitmap = StudioUi.BitmapOf(rgba, width, height);
        bitmap.Save(path, ImageFormat.Png);
    }
    private static void WriteJson<T>(string path, T value) => File.WriteAllText(path, JsonSerializer.Serialize(value, PcModFiles.Json) + "\n");

    internal static void CreateExample(PcContent content, string destination)
    {
        destination = Path.GetFullPath(destination);
        if (Directory.Exists(destination) || File.Exists(destination)) throw new IOException("Choose a new mod folder; existing edits are never replaced.");
        var temporary = destination + ".creating-" + Guid.NewGuid().ToString("N");
        Directory.CreateDirectory(Path.Combine(temporary, "sprites"));
        try
        {
            foreach (var name in new[] { "mod.json", "stats.json", "dialogue.json", "sprites.json" })
            {
                using var input = Assembly.GetExecutingAssembly().GetManifestResourceStream("PcModTemplate." + name)
                    ?? throw new InvalidDataException("Missing example mod template: " + name);
                using var output = File.Create(Path.Combine(temporary, name)); input.CopyTo(output);
            }
            var map = content.Data.Map(content.Data.InitialSpawn.Map);
            var prefix = $"field/player/{map.PlayerGroup}/{map.ObjectGroup}/";
            var images = content.Data.Images.Where(i => i.Id.StartsWith(prefix, StringComparison.Ordinal) &&
                int.TryParse(i.Id[prefix.Length..], out _)).OrderBy(i => i.Id, StringComparer.Ordinal).ToArray();
            if (images.Length == 0) throw new InvalidDataException("No starting player sprites were found in this content pack.");
            var replacements = new List<PcModSprite>(); var changed = 0;
            foreach (var image in images)
            {
                var rgba = content.Pixels(image.Id).ToArray();
                for (var at = 0; at < rgba.Length; at += 4)
                    if (rgba[at + 3] != 0 && rgba[at] > 170 && rgba[at + 1] > 45 && rgba[at + 1] < 215 && rgba[at + 2] < 85)
                    { rgba[at] = 30; rgba[at + 1] = 155; rgba[at + 2] = 255; changed++; }
                var file = "sprites/goku-" + image.Id[prefix.Length..] + ".png";
                WritePng(Path.Combine(temporary, file), rgba, image.Width, image.Height);
                replacements.Add(new() { Image = image.Id, File = file });
            }
            if (changed == 0) throw new InvalidDataException("The example outfit recolour did not change any sprite pixels.");
            WriteJson(Path.Combine(temporary, "sprites.json"), new PcModSprites { Replacements = replacements.ToArray() });
            ExportCatalog(content, Path.Combine(temporary, "catalog.json"));
            // Validate the same manifest, values, PNGs and target IDs used at startup.
            _ = PcModFiles.Prepare(content.Data, temporary, ReadPng);
            Directory.Move(temporary, destination);
        }
        catch
        {
            // Keep a failed scaffold for diagnosis; never touch an author's existing folder.
            throw;
        }
    }
    internal static void ExportCatalog(PcContent content, string destination)
    {
        if (File.Exists(destination)) throw new IOException("Choose a new catalogue filename: " + destination);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        WriteJson(destination, new
        {
            actors = content.Data.Actors.Select(a => new { a.Id, a.Name, a.Hp, a.Ki, a.Bp, a.Defense, a.Experience }),
            curves = content.Data.Curves.Select(c => new { c.Id, c.Name, c.Levels }),
            dialogue = content.Data.Messages.SelectMany(m => m.Operations.SelectMany((o, operation) =>
                (o.Pages ?? []).Select((p, page) => new { script = m.Id, operation, page, p.Text }))),
            sprites = content.AllImages.Select(i => new { image = i.Id, i.Width, i.Height, i.OriginX, i.OriginY })
        });
    }
    internal static void ExportSprite(PcContent content, string imageId, string path)
    { var image = content.Image(imageId); WritePng(path, content.Pixels(imageId), image.Width, image.Height); }
}
