using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

public static class PcFieldFlightArtworkConverter
{
    public static void Upgrade(string rom, string previous, string destination)
    {
        var partial = destination + ".partial";
        var report = destination + ".flight-artwork.json";
        if (File.Exists(destination) || File.Exists(partial) || File.Exists(report))
            throw new IOException("Choose a fresh flight artwork destination.");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);

        byte[] originalManifest;
        using (var zip = ZipFile.OpenRead(previous))
        using (var input = (zip.GetEntry("game.json") ?? throw new InvalidDataException("Missing game.json.")).Open())
        using (var output = new MemoryStream())
        {
            input.CopyTo(output);
            originalManifest = output.ToArray();
        }
        var parent = Convert.ToHexString(SHA256.HashData(originalManifest));
        var document = JsonNode.Parse(originalManifest)!.AsObject();
        if (document["FieldFlightArtwork"] is not null)
            throw new InvalidDataException("Flight artwork is already present.");
        var source = new OriginalEffectData(File.ReadAllBytes(rom));
        var decoder = new PcFieldArtConverter(source);
        var poses = Enumerable.Range(0, 4).Select(direction => source.ReadByte(0x0183BD + direction * 3))
            .SelectMany(pose => new[] { (int)pose, pose + 2 }).Distinct().Order().ToArray();
        var artwork = new PcFieldFlightArtwork();
        var contexts = new HashSet<(int Family, int Group)>();
        var exteriorGroups = document["Maps"]!.AsArray()
            .Where(map => !map!["Interior"]!.GetValue<bool>())
            .Select(map => map!["ObjectGroup"]!.GetValue<int>()).ToHashSet();

        // Existing image prefixes include story-selected player overrides.
        // Flights always use exterior resources, even when a shared prefix
        // was originally populated while converting an interior room.
        foreach (var image in document["Images"]!.AsArray())
        {
            var pieces = image!["Id"]!.GetValue<string>().Split('/');
            if (pieces.Length == 5 && pieces[0] == "field" && pieces[1] == "player" &&
                int.TryParse(pieces[2], out var family) && int.TryParse(pieces[3], out var group) &&
                exteriorGroups.Contains(group))
                contexts.Add((family, group));
        }
        foreach (var map in document["Maps"]!.AsArray().Where(map => !map!["Interior"]!.GetValue<bool>()))
            contexts.Add((map!["PlayerGroup"]!.GetValue<int>(), map["ObjectGroup"]!.GetValue<int>()));

        foreach (var (family, group) in contexts.OrderBy(context => context.Family).ThenBy(context => context.Group))
        {
            var resources = decoder.Resources(family, group, false);
            var table = 0x020000 | source.ReadWord(0x028000 + family * 2);
            foreach (var pose in poses)
            {
                var id = $"field/player/{family}/{group}/{pose}";
                var decoded = decoder.Layout(0x020000 | source.ReadWord(table + pose * 2),
                    resources.Vram, resources.Palette, 0);
                var descriptor = new PcImage(id, string.Empty, decoded.Width, decoded.Height,
                    decoded.X, decoded.Y, Convert.ToHexString(SHA256.HashData(decoded.Pixels)), decoded.Priority);
                artwork.Images.Add(id, new(descriptor, decoded.Pixels));
            }
        }
        document["FieldFlightArtwork"] = JsonSerializer.SerializeToNode(artwork);
        var identities = document["PreviousContentIdentities"]!.AsArray();
        if (!identities.Any(identity => identity!.GetValue<string>() == parent)) identities.Add(parent);
        if (document["Opening"]?["CompatibleParentIdentities"] is JsonArray openingParents &&
            !openingParents.Any(identity => identity!.GetValue<string>() == parent)) openingParents.Add(parent);

        // Modify only the JSON entry. File.Copy and ZipArchive.Update retain
        // the existing payload entries, including every packed native bank.
        File.Copy(previous, partial);
        using (var zip = ZipFile.Open(partial, ZipArchiveMode.Update))
        {
            zip.GetEntry("game.json")!.Delete();
            using var output = zip.CreateEntry("game.json", CompressionLevel.Fastest).Open();
            JsonSerializer.Serialize(output, document);
        }
        using (var verified = new PcContent(partial, validateImagePixels: false, deferAnimations: true))
        {
            if (verified.Data.FieldFlightArtwork?.Images.Count != artwork.Images.Count ||
                !verified.Data.PreviousContentIdentities.Contains(parent))
                throw new InvalidDataException("Flight artwork or parent-save compatibility failed.");
            foreach (var (id, image) in artwork.Images)
                if (!verified.Data.FieldFlightArtwork.Images.TryGetValue(id, out var restored) ||
                    JsonSerializer.Serialize(image) != JsonSerializer.Serialize(restored))
                    throw new InvalidDataException("Flight artwork changed while loading " + id);
        }
        File.Move(partial, destination);
        File.WriteAllText(report, JsonSerializer.Serialize(new
        {
            Passed = true, ParentIdentity = parent, ContentSha256 = FileSha(destination),
            SourceSha256 = FileSha(rom), SourcePoseTable = "01:83BD", Poses = poses,
            Contexts = contexts.OrderBy(context => context.Family).ThenBy(context => context.Group)
                .Select(context => new { context.Family, context.Group }).ToArray(),
            Images = artwork.Images.Count, GlobalImageCatalogueUnchanged = true,
            PackedBanksAndPayloadEntriesRetained = true, RuntimeRequiresRom = false,
            SourceFilms = 0, OriginalCpuExecuted = false
        }, new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine($"Added {artwork.Images.Count} stopped-flight and landing images in {contexts.Count} field contexts.");
    }

    private static string FileSha(string path)
    {
        using var input = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(input));
    }
}
