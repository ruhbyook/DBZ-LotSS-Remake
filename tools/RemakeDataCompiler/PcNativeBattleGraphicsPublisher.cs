using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

public static class PcNativeBattleGraphicsPublisher
{
    public static void Upgrade(string previous, string module, string destination)
    {
        var report = destination + ".native-graphics.json";
        var partial = destination + ".partial";
        if (File.Exists(destination) || File.Exists(partial) || File.Exists(report))
            throw new IOException("Choose fresh native graphics package outputs.");
        var moduleBytes = File.ReadAllBytes(module);
        _ = PcNativeBattleGraphics.Load(moduleBytes);
        var moduleHash = Convert.ToHexString(SHA256.HashData(moduleBytes));
        byte[] previousJson;
        using (var archive = ZipFile.OpenRead(previous))
        using (var stream = (archive.GetEntry("game.json") ?? throw new InvalidDataException("Missing PC game manifest.")).Open())
        using (var buffer = new MemoryStream())
        {
            stream.CopyTo(buffer);
            previousJson = buffer.ToArray();
        }
        var previousIdentity = Convert.ToHexString(SHA256.HashData(previousJson));
        var data = JsonNode.Parse(previousJson) as JsonObject ?? throw new InvalidDataException("Invalid PC game manifest.");
        var modules = new List<PcNativeBattleGraphicsAsset>();
        if (data["NativeBattleGraphics"] is { } current)
            modules.Add(current.Deserialize<PcNativeBattleGraphicsAsset>() ?? throw new InvalidDataException("Invalid current native module."));
        if (data["RetainedNativeBattleGraphics"] is { } retained)
            modules.AddRange(retained.Deserialize<PcNativeBattleGraphicsAsset[]>() ?? throw new InvalidDataException("Invalid retained native modules."));
        foreach (var asset in modules) asset.Validate();
        if (modules.Select(asset => asset.Sha256).Distinct(StringComparer.OrdinalIgnoreCase).Count() != modules.Count)
            throw new InvalidDataException("Duplicate native graphics module identities.");
        var selected = modules.SingleOrDefault(asset => asset.Sha256.Equals(moduleHash, StringComparison.OrdinalIgnoreCase))
            ?? new PcNativeBattleGraphicsAsset(PcNativeBattleGraphicsAsset.EntryFor(moduleHash), moduleHash);
        var older = modules.Where(asset => !asset.Sha256.Equals(moduleHash, StringComparison.OrdinalIgnoreCase)).ToArray();
        data["NativeBattleGraphics"] = JsonSerializer.SerializeToNode(selected);
        if (older.Length == 0) data.Remove("RetainedNativeBattleGraphics");
        else data["RetainedNativeBattleGraphics"] = JsonSerializer.SerializeToNode(older);
        var ancestors = data["PreviousContentIdentities"]?.Deserialize<string[]>() ?? [];
        data["PreviousContentIdentities"] = JsonSerializer.SerializeToNode(ancestors.Append(previousIdentity).Distinct(StringComparer.Ordinal).ToArray());
        var nextJson = JsonSerializer.SerializeToUtf8Bytes(data);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        File.Copy(previous, partial);
        using (var archive = ZipFile.Open(partial, ZipArchiveMode.Update))
        {
            if (archive.GetEntry(selected.Entry) is { } existing)
            {
                using var stream = existing.Open();
                if (!Convert.ToHexString(SHA256.HashData(stream)).Equals(moduleHash, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("An existing native module entry has conflicting bytes.");
            }
            else
            {
                using var stream = archive.CreateEntry(selected.Entry, CompressionLevel.Fastest).Open();
                stream.Write(moduleBytes);
            }
            (archive.GetEntry("game.json") ?? throw new InvalidDataException("Missing copied PC game manifest.")).Delete();
            using var manifest = archive.CreateEntry("game.json", CompressionLevel.Fastest).Open();
            manifest.Write(nextJson);
        }
        string identity;
        using (var verified = new PcContent(partial))
        {
            if (verified.NativeBattleGraphics is null ||
                !string.Equals(verified.Data.NativeBattleGraphics?.Sha256, moduleHash, StringComparison.OrdinalIgnoreCase) ||
                !verified.Data.PreviousContentIdentities.Contains(previousIdentity))
                throw new InvalidDataException("Native graphics package verification failed.");
            identity = verified.Identity;
        }
        File.Move(partial, destination);
        File.WriteAllText(report, JsonSerializer.Serialize(new
        {
            Produced = true, PreviousContentIdentity = previousIdentity, ContentIdentity = identity,
            ModuleSha256 = moduleHash, ModuleEntry = selected.Entry, ModuleBytes = moduleBytes.Length,
            RetainedModules = older.Length, ExistingPayloadsCopiedByZipUpdate = true,
            SourceRomRequiredByPlayer = false, RuntimeCampaignAcceptanceComplete = false
        }, new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine(File.ReadAllText(report));
    }
}
