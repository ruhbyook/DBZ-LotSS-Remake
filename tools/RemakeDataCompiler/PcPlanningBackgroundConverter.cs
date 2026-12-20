using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

public static class PcPlanningBackgroundConverter
{
    public static void Upgrade(string rom, string previous, string destination)
    {
        var partial = destination + ".partial";
        var report = destination + ".planning-backgrounds.json";
        if (File.Exists(destination) || File.Exists(partial) || File.Exists(report))
            throw new IOException("Choose fresh planning background outputs.");
        byte[] original;
        using (var archive = ZipFile.OpenRead(previous))
        using (var input = archive.GetEntry("game.json")!.Open())
        using (var buffer = new MemoryStream()) { input.CopyTo(buffer); original = buffer.ToArray(); }
        var document = JsonNode.Parse(original)!.AsObject();
        var ui = document["BattleUi"]?.AsObject() ?? throw new InvalidDataException("Package the original battle UI first.");
        if (ui["PlanningBackgrounds"] is not null) throw new InvalidDataException("Planning backgrounds already exist.");
        var source = new OriginalEffectData(File.ReadAllBytes(rom));
        var data = new PcPlanningBackgroundData
        {
            MapIndices = Enumerable.Range(0, 48).Select(index => source.ReadByte(0x02E44B + index)).ToArray(),
            Frames = Enumerable.Range(0, 7).ToDictionary(index => index, index => Build(source, index)),
            MapPalettes = document["Maps"]!.AsArray().Select(map => map!["Id"]!.GetValue<int>())
                .Where(map => map < 48).ToDictionary(map => map, map =>
                {
                    var entry = 0x06F876 + map * 3;
                    var pointer = source.ReadWord(entry) | source.ReadByte(entry + 2) << 16;
                    return Enumerable.Range(0, 64).Select(colour => (ushort)source.ReadWord(pointer + colour * 2)).ToArray();
                })
        };
        ui["PlanningBackgrounds"] = JsonSerializer.SerializeToNode(data);
        var parent = Convert.ToHexString(SHA256.HashData(original));
        foreach (var list in new[] { document["PreviousContentIdentities"]!.AsArray(),
                     document["Opening"]!["CompatibleParentIdentities"]!.AsArray() })
            if (!list.Any(value => value!.GetValue<string>() == parent)) list.Add(parent);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        File.Copy(previous, partial);
        try
        {
            using (var archive = ZipFile.Open(partial, ZipArchiveMode.Update))
            {
                archive.GetEntry("game.json")!.Delete();
                using var output = archive.CreateEntry("game.json", CompressionLevel.Fastest).Open();
                JsonSerializer.Serialize(output, document);
            }
            using (var loaded = new PcContent(partial, validateImagePixels: false, deferAnimations: true))
                if (JsonSerializer.Serialize(loaded.Data.BattleUi!.PlanningBackgrounds) != JsonSerializer.Serialize(data))
                    throw new InvalidDataException("Planning background metadata failed its real loader round trip.");
            File.Move(partial, destination);
        }
        catch { if (File.Exists(partial)) File.Delete(partial); throw; }
        File.WriteAllText(report, JsonSerializer.Serialize(new
        {
            Passed = true, ParentIdentity = parent, ParentSha256 = Hash(previous), ContentSha256 = Hash(destination),
            SourceSha256 = Hash(rom), PlanningProfiles = 7, MapSelectors = 48, NewGlobalImages = 0,
            NewArchivePayloadEntries = 0, ExistingPayloadEntriesPreserved = true,
            ExistingNativePaletteBankAndSkillCataloguePreserved = true, NoSourceCpuExecuted = true,
            BackgroundMetadataSha256 = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(data)))
        }, new JsonSerializerOptions { WriteIndented = true }));
    }

    private static PcPlanningBackgroundFrame Build(OriginalEffectData source, int index)
    {
        var memory = new EffectVmMemory(new byte[0x20000]);
        var loader = new OriginalGraphicsResourceLoader(source, memory);
        var vram = new byte[65536];
        loader.LoadPlanar(index == 6 ? 0x0CF233 : 0x0983FA, 0x9000);
        memory.Bytes.Span.Slice(0x9000, memory.ReadWord(0x89)).CopyTo(vram.AsSpan(0x6000));
        var background = source.ReadWord(0x02E47B + index * 2);
        var entry = 0x02E489 + (background >> 8) * 3;
        loader.LoadRaw(source.ReadWord(entry) | source.ReadByte(entry + 2) << 16);
        memory.Bytes.Span.Slice(0x9000, memory.ReadWord(0x89)).CopyTo(vram.AsSpan(0xC000));
        var colours = new ushort[128];
        for (var colour = 0; colour < 32; colour++) colours[colour] = (ushort)source.ReadWord(0x08DD44 + colour * 2);
        entry = index == 3 ? 0x06F876 : 0x02E4AA + (background & 255) * 3;
        var palette = source.ReadWord(entry) | source.ReadByte(entry + 2) << 16;
        for (var colour = 0; colour < 64; colour++) colours[64 + colour] = (ushort)source.ReadWord(palette + colour * 2);
        var indices = new byte[256 * 239];
        for (var y = 0; y < 239; y++)
        for (var x = 0; x < 256; x++)
        {
            var sy = y + 1;
            var at = 0xC000 + ((sy / 8) * 32 + x / 8) * 2;
            var word = vram[at] | vram[at + 1] << 8;
            var row = (sy & 7) ^ ((word & 0x8000) != 0 ? 7 : 0);
            var bit = (x & 7) ^ ((word & 0x4000) != 0 ? 0 : 7);
            at = 0x6000 + (word & 1023) * 32 + row * 2;
            var colour = (vram[at] >> bit & 1) | (vram[at + 1] >> bit & 1) << 1 |
                (vram[at + 16] >> bit & 1) << 2 | (vram[at + 17] >> bit & 1) << 3;
            indices[y * 256 + x] = colour == 0 ? (byte)0 : (byte)(((word >> 10) & 7) * 16 + colour);
        }
        var cgram = new byte[512];
        for (var colour = 0; colour < 128; colour++)
        { cgram[colour * 2] = (byte)colours[colour]; cgram[colour * 2 + 1] = (byte)(colours[colour] >> 8); }
        var original = OriginalTiledBackgroundRenderer.Render(new OriginalVideoMemory(vram, cgram, new byte[544]),
            [new(0x68, 5), new(0x60, 3), new(0x2C, 2)], 2, 0, true,
            mode1: true, bg3Priority: true, renderHeight: 239);
        for (var pixel = 0; pixel < indices.Length; pixel++)
        {
            var rgb = colours[indices[pixel]];
            for (var channel = 0; channel < 3; channel++)
            {
                var component = rgb >> (channel * 5) & 31;
                if (original[pixel * 4 + channel] != (byte)(component << 3 | component >> 2))
                    throw new InvalidDataException($"Indexed planning source raster differs at{index}/{pixel}/{channel}.");
            }
            if (original[pixel * 4 + 3] != 255) throw new InvalidDataException("Source planning backdrop lost opacity.");
        }
        return new(indices, colours);
    }

    private static string Hash(string path)
    { using var stream = File.OpenRead(path); return Convert.ToHexString(SHA256.HashData(stream)); }
}
