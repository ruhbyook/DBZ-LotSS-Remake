using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

public static class PcBattleResultArtworkConverter
{
    public static void Upgrade(string rom, string previous, string destination)
    {
        var partial = destination + ".partial";
        if (File.Exists(destination) || File.Exists(partial)) throw new IOException("Choose a fresh result artwork package.");
        byte[] before;
        PcNativeBattleGraphicsAssets module;
        using (var archive = ZipFile.OpenRead(previous))
        {
            using (var input = archive.GetEntry("game.json")!.Open())
            using (var copy = new MemoryStream()) { input.CopyTo(copy); before = copy.ToArray(); }
            var metadata = JsonNode.Parse(before)!.AsObject();
            var descriptor = metadata["NativeBattleGraphics"]?.AsObject()
                ?? throw new InvalidDataException("Result artwork requires the native battle graphics package.");
            using var stream = archive.GetEntry(descriptor["Entry"]!.GetValue<string>())!.Open();
            module = JsonSerializer.Deserialize<PcNativeBattleGraphicsAssets>(stream)
                ?? throw new InvalidDataException("Missing native graphics resource module.");
        }
        var game = JsonNode.Parse(before)!.AsObject();
        var ui = game["BattleUi"]?.AsObject() ?? throw new InvalidDataException("Package original battle UI first.");
        var earlier = ui["Results"]?.Deserialize<PcBattleResultArtwork>();
        var resources = EffectGraphicsAssetCompiler.CollectBattleResults(File.ReadAllBytes(rom), module.Programs);
        if (earlier is not null)
        {
            var expanded = new DbzLotss.RemakeCore.Content.Effects.EffectGraphicsData(resources);
            foreach (var resource in earlier.Resources)
            for (var index = 0; index < resource.Data.Length; index++)
                if (expanded.ReadByte(resource.Address + index) != resource.Data[index])
                    throw new InvalidDataException("Existing result message data changed.");
        }
        ui["Results"] = JsonSerializer.SerializeToNode(new PcBattleResultArtwork(resources) { CardRefusal = true, JumpTraining = true, TrainingRewards = true });
        var parent = Convert.ToHexString(SHA256.HashData(before));
        var parents = game["PreviousContentIdentities"]?.AsArray() ?? new JsonArray();
        if (game["PreviousContentIdentities"] is null) game["PreviousContentIdentities"] = parents;
        if (!parents.Any(value => value!.GetValue<string>() == parent)) parents.Add(parent);
        if (game["Opening"] is { } opening)
        {
            var compatible = opening["CompatibleParentIdentities"]?.AsArray() ?? new JsonArray();
            if (opening["CompatibleParentIdentities"] is null) opening["CompatibleParentIdentities"] = compatible;
            if (!compatible.Any(value => value!.GetValue<string>() == parent)) compatible.Add(parent);
        }
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        File.Copy(previous, partial);
        try
        {
            using (var archive = ZipFile.Open(partial, ZipArchiveMode.Update))
            {
                archive.GetEntry("game.json")!.Delete();
                using var output = archive.CreateEntry("game.json", CompressionLevel.Fastest).Open();
                JsonSerializer.Serialize(output, game);
            }
            using (var loaded = new PcContent(partial, validateImagePixels: false, deferAnimations: true))
                if (JsonSerializer.Serialize(loaded.Data.BattleUi!.Results) != JsonSerializer.Serialize(new PcBattleResultArtwork(resources) { CardRefusal = true, JumpTraining = true, TrainingRewards = true }))
                    throw new InvalidDataException("Result artwork failed the native loader round trip.");
            File.Move(partial, destination);
        }
        catch
        {
            if (File.Exists(partial)) File.Delete(partial);
            throw;
        }
        File.WriteAllText(destination + ".battle-results.json", JsonSerializer.Serialize(new
        {
            Passed = true, ParentIdentity = parent, ParentSha256 = FileSha(previous), ContentSha256 = FileSha(destination),
            SourceSha256 = FileSha(rom), Resources = resources.Length, ResourceBytes = resources.Sum(resource => resource.Data.Length),
            SourceMessages = new[] { 1, 2, 3, 4, 7, 0x0B, 0x0C, 0x21, 0x30, 0x40, 0x49, 0x5F, 0x60, 0x61, 0x64, 0x65, 0x67, 0xA4, 0xA5, 0xA6, 0xA7, 0xA8, 0xA9, 0xAA, 0xAB, 0xAC, 0xAD, 0xE8, 0x13F },
            ExistingArchivePayloadsRetained = true, NativeModuleUnchanged = true, NewImages = 0, NewAudio = 0,
            SourceCpuExecuted = false, RuntimeRequiresRom = false
        }, new JsonSerializerOptions { WriteIndented = true }));
    }

    private static string FileSha(string path)
    {
        using var input = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(input));
    }
}
