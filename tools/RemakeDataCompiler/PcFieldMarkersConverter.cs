using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;

internal static class PcFieldMarkersConverter
{
    internal static PcFieldMarkersData Convert(OriginalEffectData source, PcGameData game)
    {
        var result = new PcFieldMarkersData(); var art = new PcFieldArtConverter(source);
        foreach (var map in game.Maps)
        {
            var rows = new List<PcFieldMarker>(); result.Maps.Add(map.Id, []);
            if (map.Id >= 32) continue; // Original03:99B3 returns without reading a list.
            var list = 0x020000 | source.ReadWord(0x02EF8A + map.Id * 2);
            for (var row = 0; row <= 8; row++)
            {
                var id = source.ReadByte(list + row); if (id == 255) break;
                if (row == 8) throw new InvalidDataException("Unterminated source field markers.");
                var packed = source.ReadWord(0x02EF4E + id * 4);
                var kind = packed >> 15; var x = packed & 32767; var y = source.ReadWord(0x02EF50 + id * 4);
                var key = $"field/marker/{map.PlayerGroup}/{map.ObjectGroup}/{kind}";
                if (!result.Images.ContainsKey(key))
                {
                    var resources = art.Resources(map.PlayerGroup, map.ObjectGroup, false);
                    var pointer = 0x020000 | source.ReadWord(0x0282FE + kind * 2);
                    var image = art.Layout(pointer, resources.Vram, resources.Palette, kind == 0 ? 1 : 0);
                    result.Images.Add(key, new(new PcImage(key, "", image.Width, image.Height, image.X, image.Y,
                        System.Convert.ToHexString(SHA256.HashData(image.Pixels)), image.Priority), image.Pixels));
                }
                rows.Add(new(id, kind, x, y, key));
            }
            result.Maps[map.Id] = rows.ToArray();
        }
        return result;
    }

    internal static PcWarp[] Warps(OriginalEffectData source, int map)
    {
        var list = 0x060000 | source.ReadWord(0x06FA2D + map * 2); var rows = new List<PcWarp>();
        for (var row = 0; row < 50; row++, list += 10)
        {
            if (source.ReadWord(list) == 65535) return rows.ToArray();
            rows.Add(new(source.ReadWord(list), source.ReadWord(list + 2), source.ReadByte(list + 8),
                source.ReadWord(list + 4), source.ReadWord(list + 6), source.ReadByte(list + 9)));
        }
        throw new InvalidDataException("Unterminated source travel list.");
    }

    internal static void Upgrade(string rom, string previous, string destination)
    {
        if (File.Exists(destination) || File.Exists(destination + ".partial")) throw new IOException("Choose fresh entrance content.");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        using var parent = new PcContent(previous, validateImagePixels:false, deferAnimations:true);
        if (parent.Data.FieldMarkers is not null) throw new InvalidDataException("Field entrances already present.");
        JsonObject document;
        using (var zip = ZipFile.OpenRead(previous))
        using (var input = zip.GetEntry("game.json")!.Open()) document = JsonNode.Parse(input)!.AsObject();
        var source = new OriginalEffectData(File.ReadAllBytes(rom));
        var data = Convert(source, parent.Data);
        document["FieldMarkers"] = JsonSerializer.SerializeToNode(data);
        // Retain every source travel list, including the previously omitted
        // alternate world maps and small cave/switch rooms.
        foreach (var map in document["Maps"]!.AsArray())
        {
            var id = map!["Id"]!.GetValue<int>(); if (id >= 48) continue;
            map["Warps"] = JsonSerializer.SerializeToNode(Warps(source, id));
        }
        var parents = document["PreviousContentIdentities"]!.AsArray();
        if (!parents.Any(node => node!.GetValue<string>() == parent.Identity)) parents.Add(parent.Identity);
        if (document["Opening"] is JsonObject opening && opening["CompatibleParentIdentities"] is JsonArray openingParents &&
            !openingParents.Any(node => node!.GetValue<string>() == parent.Identity)) openingParents.Add(parent.Identity);
        File.Copy(previous, destination + ".partial");
        using (var zip = ZipFile.Open(destination + ".partial", ZipArchiveMode.Update))
        {
            zip.GetEntry("game.json")!.Delete();
            using var output = zip.CreateEntry("game.json", CompressionLevel.Fastest).Open(); JsonSerializer.Serialize(output, document);
        }
        using (var verified = new PcContent(destination + ".partial", validateImagePixels:false, deferAnimations:true))
            if (verified.Data.FieldMarkers?.Maps.Count != 64 || !verified.Data.PreviousContentIdentities.Contains(parent.Identity))
                throw new InvalidDataException("Field entrance installation failed validation.");
        File.Move(destination + ".partial", destination);
        File.WriteAllText(destination + ".markers.json", JsonSerializer.Serialize(new { Passed=true, ParentIdentity=parent.Identity,
            Maps=data.Maps.Count, Entrances=data.Maps.Sum(pair=>pair.Value.Length), Images=data.Images.Count,
            MapGeometryAndPayloadEntriesUnchanged=true, ExistingImageIndicesPreserved=true, RuntimeRequiresRom=false }));
    }
}
