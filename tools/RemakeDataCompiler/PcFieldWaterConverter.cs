using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

public static class PcFieldWaterConverter
{
    public static void Upgrade(string rom, string previous, string destination)
    {
        var partial = destination + ".partial";
        var report = destination + ".water.json";
        if (File.Exists(destination) || File.Exists(partial) || File.Exists(report))
            throw new IOException("Choose a fresh water animation destination.");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        using var parent = new PcContent(previous, validateImagePixels: false, deferAnimations: true);
        byte[] manifest;
        using (var zip = ZipFile.OpenRead(previous))
        using (var input = zip.GetEntry("game.json")!.Open())
        using (var output = new MemoryStream())
        {
            input.CopyTo(output);
            manifest = output.ToArray();
        }
        var document = JsonNode.Parse(manifest)!.AsObject();
        if (document["FieldWater"] is not null) throw new InvalidDataException("Field water is already present.");
        var source = new OriginalEffectData(File.ReadAllBytes(rom));
        var waterRoutine = Convert.FromHexString("ADA1013043A900EBA54F2907D03AA54F4A4A2906AAA90C850264006401ADE70130264A9002E601C220BF0AEC061865008500A00000B700998002C8C8C0200090F4E220A9018D15076B40D1C0D1E0D1C0D1");
        for (var at = 0; at < waterRoutine.Length; at++)
            if (source.ReadByte(0x06EBC1 + at) != waterRoutine[at])
                throw new InvalidDataException("Unsupported original field water routine/table.");
        var graphics = OriginalGraphicsDecompressor.Decode(source.ReadByte, 0x088D4C,
            new byte[0x8000], new bool[0x8000]);
        var water = new PcFieldWaterData();
        var contexts = new List<object>();
        foreach (var map in parent.Data.Maps.Where(map => !map.Interior && map.Id < 48))
        {
            var flags = source.ReadByte(0x02E41B + map.Id);
            if (flags >= 128) continue;
            var original = new OriginalFieldMap(source, (byte)map.Id);
            var atlas = parent.Image(map.Atlas);
            var indices = new byte[atlas.Width * atlas.Height];
            var seen = new Dictionary<int, ushort>();
            var columns = map.Width / 8;
            for (var row = 0; row < map.Height / 8; row++)
            for (var column = 0; column < columns; column++)
            {
                var tile = original.Sample(column * 8, row * 8)!.Value.Tile;
                var slot = map.Tiles[row * columns + column];
                if (seen.TryGetValue(slot, out var previousTile))
                {
                    if (tile != previousTile) throw new InvalidDataException("Field atlas tile identity changed.");
                    continue;
                }
                seen.Add(slot, tile);
                if (((tile >> 10) & 7) != 4) continue;
                for (var y = 0; y < 8; y++)
                for (var x = 0; x < 8; x++)
                {
                    var tx = (tile & 0x4000) == 0 ? x : 7 - x;
                    var ty = (tile & 0x8000) == 0 ? y : 7 - y;
                    var at = (tile & 1023) * 32 + ty * 2;
                    var bit = 7 - tx;
                    var index = ((graphics[at] >> bit) & 1) | (((graphics[at + 1] >> bit) & 1) << 1) |
                        (((graphics[at + 16] >> bit) & 1) << 2) | (((graphics[at + 17] >> bit) & 1) << 3);
                    var pixel = (slot / (atlas.Width / 8) * 8 + y) * atlas.Width + slot % (atlas.Width / 8) * 8 + x;
                    indices[pixel] = (byte)index;
                }
            }
            if (!indices.Any(index => index != 0)) continue;
            var animation = new PcFieldWaterMap { Indices = indices, Frames = new ushort[4][],
                AtlasSubtractions = new() { [map.Atlas] = 0 } };
            for (var phase = 0; phase < 4; phase++)
            {
                var address = 0x0C0000 | (source.ReadWord(0x06EC0A + phase * 2) + ((flags & 1) * 256));
                animation.Frames[phase] = Enumerable.Range(0, 16)
                    .Select(index => (ushort)(source.ReadWord(address + index * 2) & 32767)).ToArray();
            }
            var basePixels = parent.Pixels(map.Atlas);
            var color = new byte[4];
            for (var pixel = 0; pixel < indices.Length; pixel++)
            {
                if (indices[pixel] == 0) continue;
                basePixels.AsSpan(pixel * 4, 4).CopyTo(color);
                animation.CopyColor(pixel, 0, 0, color);
                if (!basePixels.AsSpan(pixel * 4, 4).SequenceEqual(color))
                    throw new InvalidDataException("Water entry palette differs from the retained atlas.");
            }
            if (map.Id == 16 && parent.Data.GinyuField.FrozenAtlas != map.Atlas)
            {
                var frozen = parent.Image(parent.Data.GinyuField.FrozenAtlas);
                var pixels = parent.Pixels(frozen.Id);
                if (frozen.Width != atlas.Width || frozen.Height != atlas.Height)
                    throw new InvalidDataException("Frozen field atlas size changed.");
                for (var at = 0; at < pixels.Length; at += 4)
                {
                    if (pixels[at + 3] != basePixels[at + 3]) throw new InvalidDataException("Frozen atlas alpha changed.");
                    for (var channel = 0; channel < 3; channel++)
                    {
                        var value = Math.Max(0, (basePixels[at + channel] >> 3) - 12);
                        if (pixels[at + channel] != (byte)((value << 3) | (value >> 2)))
                            throw new InvalidDataException("Frozen atlas is outside the existing subtract12 color transform.");
                    }
                }
                animation.AtlasSubtractions.Add(frozen.Id, 12);
            }
            water.Maps.Add(map.Id, animation);
            contexts.Add(new { Map = map.Id, Flags = flags, WaterPixels = indices.Count(index => index != 0),
                Atlas = map.Atlas, Overrides = animation.AtlasSubtractions });
        }
        document["FieldWater"] = JsonSerializer.SerializeToNode(water);
        var parents = document["PreviousContentIdentities"]!.AsArray();
        if (!parents.Any(node => node!.GetValue<string>() == parent.Identity)) parents.Add(parent.Identity);
        if (document["Opening"] is JsonObject opening && opening["CompatibleParentIdentities"] is JsonArray openingParents &&
            !openingParents.Any(node => node!.GetValue<string>() == parent.Identity)) openingParents.Add(parent.Identity);
        File.Copy(previous, partial);
        using (var zip = ZipFile.Open(partial, ZipArchiveMode.Update))
        {
            zip.GetEntry("game.json")!.Delete();
            using var output = zip.CreateEntry("game.json", CompressionLevel.Fastest).Open();
            JsonSerializer.Serialize(output, document);
        }
        using (var verified = new PcContent(partial, validateImagePixels: false, deferAnimations: true))
            if (verified.Data.FieldWater?.Maps.Count != water.Maps.Count ||
                !verified.Data.PreviousContentIdentities.Contains(parent.Identity))
                throw new InvalidDataException("Water metadata or retained save identity failed to load.");
        File.Move(partial, destination);
        File.WriteAllText(report, JsonSerializer.Serialize(new { Passed = true, ParentIdentity = parent.Identity,
            SourceSha256 = FileSha(rom), ContentSha256 = FileSha(destination), Maps = contexts,
            ExistingImageCatalogueUnchanged = true, ExistingTilesAndTerrainUnchanged = true,
            ExistingPayloadEntriesRetained = true, RuntimeRequiresRom = false, SourceFilms = 0 },
            new JsonSerializerOptions { WriteIndented = true }));
    }

    private static string FileSha(string path)
    {
        using var input = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(input));
    }
}
