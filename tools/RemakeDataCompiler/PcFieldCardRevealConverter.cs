using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

public static class PcFieldCardRevealConverter
{
    public static void Upgrade(string rom, string previous, string destination)
    {
        if (File.Exists(destination) || File.Exists(destination + ".partial") || File.Exists(destination + ".field-card-reveal.json"))
            throw new IOException("Choose fresh field-card reveal content paths.");
        var source = new OriginalEffectData(File.ReadAllBytes(rom));
        if (source.ReadWord(0x02DA68) != 0xDD6E || source.ReadWord(0x02DD6E) != 0x0503 ||
            source.ReadWord(0x019073) != 0x10A9 || source.ReadWord(0x0190A8) != 0x10A9)
            throw new InvalidDataException("Original card-back resource or17-tick reveal pins changed.");
        var memory = new EffectVmMemory(new byte[0x20000]);
        OriginalHudResource.Draw(source, memory, 0x29, 0, null);
        var back = new PcBattleUiTiles(4, 6, Enumerable.Range(0, 6).SelectMany(row =>
            Enumerable.Range(0, 4).Select(col => (ushort)memory.ReadWord(0x3000 + row * 64 + col * 2))).ToArray());
        var document = Document(previous);
        var root = JsonNode.Parse(document)!.AsObject();
        var resources = root["BattleUi"]?["Resources"]?.AsObject() ?? throw new InvalidDataException("Original shared UI required.");
        var key = (0xFF29).ToString();
        var node = JsonSerializer.SerializeToNode(back)!;
        if (resources[key] is not null && !JsonNode.DeepEquals(resources[key], node))
            throw new InvalidDataException("Existing card-back resource differs.");
        resources[key] = node;
        var parent = Hash(document);
        foreach (var identities in new[] { root["PreviousContentIdentities"]!.AsArray(), root["Opening"]!["CompatibleParentIdentities"]!.AsArray() })
            if (!identities.Any(value => value?.GetValue<string>() == parent)) identities.Add(parent);
        var payloads = Payloads(previous);
        var partial = destination + ".partial";
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        try
        {
            File.Copy(previous, partial);
            using (var zip = ZipFile.Open(partial, ZipArchiveMode.Update))
            {
                zip.GetEntry("game.json")!.Delete();
                using var output = zip.CreateEntry("game.json", CompressionLevel.Fastest).Open();
                JsonSerializer.Serialize(output, root);
            }
            var after = Payloads(partial);
            if (after.Count != payloads.Count || payloads.Any(pair => !after.TryGetValue(pair.Key, out var hash) || pair.Value != hash))
                throw new InvalidDataException("Existing non-document archive payload changed.");
            using (var check = new PcContent(partial, validateImagePixels: false, deferAnimations: true))
                if (!check.Data.BattleUi!.Resources[0xFF29].Words.SequenceEqual(back.Words))
                    throw new InvalidDataException("Original field-card back failed runtime reload.");
            File.Move(partial, destination);
        }
        catch { if (File.Exists(partial)) File.Delete(partial); throw; }
        File.WriteAllText(destination + ".field-card-reveal.json", JsonSerializer.Serialize(new
        {
            Passed = true, ParentIdentity = parent, ContentIdentity = Hash(Document(destination)),
            Resource = 0x29, ResourceKey = 0xFF29, SourcePointer = 0x02DD6E, Columns = 4, Rows = 6,
            Words = back.Words.Length, StepTicks = 17, ReadyTicks = 102,
            PreservedNonDocumentPayloads = payloads.Count, AllNonDocumentPayloadHashesPreserved = true,
            RuntimeRomRequired = false, OriginalCpuExecuted = false
        }, new JsonSerializerOptions { WriteIndented = true }));
    }

    private static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
    private static byte[] Document(string path)
    {
        using var zip = ZipFile.OpenRead(path);
        using var input = zip.GetEntry("game.json")!.Open();
        using var data = new MemoryStream(); input.CopyTo(data); return data.ToArray();
    }
    private static Dictionary<string, string> Payloads(string path)
    {
        var hashes = new Dictionary<string, string>();
        using var zip = ZipFile.OpenRead(path);
        foreach (var entry in zip.Entries.Where(entry => entry.FullName != "game.json"))
        { using var data = entry.Open(); hashes.Add(entry.FullName, Convert.ToHexString(SHA256.HashData(data))); }
        return hashes;
    }
}
