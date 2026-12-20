using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

public static class PcWorldFlightConverter
{
    public static void Upgrade(string rom, string previous, string destination)
    {
        var partial = destination + ".partial";
        var report = destination + ".world-flight.json";
        if (File.Exists(destination) || File.Exists(partial) || File.Exists(report))
            throw new IOException("Choose a fresh world flight artwork destination.");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        byte[] manifest;
        using (var zip = ZipFile.OpenRead(previous))
        using (var input = (zip.GetEntry("game.json") ?? throw new InvalidDataException("Missing game.json.")).Open())
        using (var output = new MemoryStream())
        {
            input.CopyTo(output);
            manifest = output.ToArray();
        }
        var document = JsonNode.Parse(manifest)!.AsObject();
        if (document["WorldFlight"] is not null)
            throw new InvalidDataException("World flight artwork is already present.");
        var parent = Convert.ToHexString(SHA256.HashData(manifest));
        var source = new OriginalEffectData(File.ReadAllBytes(rom));
        var decoder = new PcFieldArtConverter(source);
        var art = document["FieldFlightArtwork"]?.Deserialize<PcFieldFlightArtwork>() ?? new();
        var preserved = art.Images.Count;
        var globalIds = document["Images"]!.AsArray().Select(image => image!["Id"]!.GetValue<string>())
            .ToHashSet(StringComparer.Ordinal);
        var maps = document["Maps"]!.AsArray().Where(map => !map!["Interior"]!.GetValue<bool>()).ToArray();
        var exteriorGroups = maps.Select(map => map!["ObjectGroup"]!.GetValue<int>()).ToHashSet();
        var contexts = maps.Select(map => new PcWorldFlightContext(map!["PlayerGroup"]!.GetValue<int>(),
            map["ObjectGroup"]!.GetValue<int>())).ToHashSet();
        foreach (var id in globalIds)
        {
            var pieces = id.Split('/');
            if (pieces.Length == 5 && pieces[0] == "field" && pieces[1] == "player" &&
                int.TryParse(pieces[2], out var family) && int.TryParse(pieces[3], out var group) && exteriorGroups.Contains(group))
                contexts.Add(new(family, group));
        }
        var flight = new PcWorldFlightData
        {
            StoppedPoses = Enumerable.Range(0, 4).Select(facing => source.ReadByte(0x0183BD + facing * 3)).ToArray(),
            Contexts = contexts.OrderBy(context => context.Family).ThenBy(context => context.Group).ToArray()
        };
        var moving = document["FlyingPoses"]!.Deserialize<byte[]>()!;
        foreach (var context in flight.Contexts)
        {
            var resources = decoder.Resources(context.Family, context.Group, false);
            var table = 0x020000 | source.ReadWord(0x028000 + context.Family * 2);
            foreach (var pose in flight.StoppedPoses.Concat(moving)
                .SelectMany(pose => new[] { (int)pose, pose + 1 }).Append(0).Distinct())
                Image($"field/player/{context.Family}/{context.Group}/{pose}", pose, 0);
            foreach (var facing in Enumerable.Range(0, 4))
            foreach (var stopped in new[] { false, true })
                Image(PcWorldFlightData.Streak(context.Family, context.Group, facing, stopped),
                    stopped ? 2 : source.ReadByte(0x0183B8 + facing), source.ReadByte(0x0183A4 + facing));

            void Image(string id, int pose, int flags)
            {
                if (globalIds.Contains(id) || art.Images.ContainsKey(id)) return;
                var decoded = decoder.Layout(0x020000 | source.ReadWord(table + pose * 2),
                    resources.Vram, resources.Palette, 0, flags, (flags & 64) != 0, (flags & 128) != 0);
                art.Images.Add(id, new(new PcImage(id, string.Empty, decoded.Width, decoded.Height,
                    decoded.X, decoded.Y, Convert.ToHexString(SHA256.HashData(decoded.Pixels)), decoded.Priority), decoded.Pixels));
            }
        }
        foreach (var map in maps)
        {
            var id = map!["Id"]!.GetValue<int>();
            var original = new OriginalFieldMap(source, (byte)id);
            var columns = original.Width / 32;
            var rows = original.Height / 32;
            var heights = new byte[columns * rows];
            for (var y = 0; y < original.Height; y += 32)
            for (var x = 0; x < original.Width; x += 32)
            {
                var metatile = original.Sample(x, y)!.Value.Metatile;
                var index = ((metatile >> 1) & 15) | ((metatile >> 2) & 0xFF0);
                heights[y / 32 * columns + x / 32] = source.ReadByte(0x0186D8 + index);
            }
            flight.Shadows.Add(id, new(columns, rows, heights));
        }
        document["FieldFlightArtwork"] = JsonSerializer.SerializeToNode(art);
        document["WorldFlight"] = JsonSerializer.SerializeToNode(flight);
        var parents = document["PreviousContentIdentities"]!.AsArray();
        if (!parents.Any(id => id!.GetValue<string>() == parent)) parents.Add(parent);
        if (document["Opening"]?["CompatibleParentIdentities"] is JsonArray openingParents &&
            !openingParents.Any(id => id!.GetValue<string>() == parent)) openingParents.Add(parent);
        File.Copy(previous, partial);
        using (var zip = ZipFile.Open(partial, ZipArchiveMode.Update))
        {
            zip.GetEntry("game.json")!.Delete();
            using var output = zip.CreateEntry("game.json", CompressionLevel.Fastest).Open();
            JsonSerializer.Serialize(output, document);
        }
        using (var verified = new PcContent(partial, validateImagePixels: false, deferAnimations: true))
        {
            if (JsonSerializer.Serialize(verified.Data.WorldFlight) != JsonSerializer.Serialize(flight) ||
                verified.Data.FieldFlightArtwork?.Images.Count != art.Images.Count ||
                !verified.Data.PreviousContentIdentities.Contains(parent))
                throw new InvalidDataException("World flight content failed native loading.");
        }
        File.Move(partial, destination);
        File.WriteAllText(report, JsonSerializer.Serialize(new
        {
            Passed = true, ParentIdentity = parent, Contexts = flight.Contexts.Length,
            ShadowMaps = flight.Shadows.Count, PreservedArtworkImages = preserved,
            AddedArtworkImages = art.Images.Count - preserved,
            OriginalPoseTables = new[] { "01:83B0", "01:83BD", "01:83B8", "01:83A4" },
            GlobalImagesAndPackedPayloadsPreserved = true, RuntimeRequiresRom = false, SourceFilms = 0
        }, new JsonSerializerOptions { WriteIndented = true }));
    }
}
