using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Security.Cryptography;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeGame;

namespace DbzLotss.RemakeDataCompiler;

public static class PcDendeMenuArtworkConverter
{
    public static void Upgrade(string rom, string previous, string destination, string reportPath)
    {
        if (File.Exists(destination) || File.Exists(destination + ".partial") || File.Exists(reportPath))
            throw new IOException("Choose fresh Dende artwork and report paths.");
        var source = new OriginalEffectData(File.ReadAllBytes(rom));
        // IDA01:99A7/99C8: roster0B, level03/C38, messages09/0A.
        // 01:A0D1 requests schedule06 at02:E394: windows14/15/16.
        if (source.ReadWord(0x0199A7) != 0x0BC9 || source.ReadWord(0x0199C7) != 0x09A9 ||
            source.ReadWord(0x0199CB) != 0x0AA9 || source.ReadWord(0x02E394) != 0x1403 ||
            source.ReadWord(0x02E396) != 0x1615 ||
            source.ReadWord(0x02E0F2 + 0x16 * 4) != 0x0808 ||
            source.ReadWord(0x02E0F4 + 0x16 * 4) != 0x0584 ||
            source.ReadWord(0x02E0F2 + 0x36 * 4) != 0x0814 ||
            source.ReadWord(0x02E0F4 + 0x36 * 4) != 0x0554)
            throw new InvalidDataException("Original Dende menu dispatch/layout pins differ.");
        var document = Document(previous);
        var root = JsonNode.Parse(document)!.AsObject();
        var messages = root["BattleUi"]?["MessageTiles"]?.AsObject()
            ?? throw new InvalidDataException("Existing battle artwork required.");
        var windows = root["FieldMenuArtwork"]?["Windows"]?.AsObject()
            ?? throw new InvalidDataException("Existing recovery artwork required.");
        foreach (var id in new[] { 9, 10 })
            Add(messages, id.ToString(), JsonSerializer.SerializeToNode(PcScouterUiConverter.Caption(source, id, 0x36))!);
        foreach (var id in new[] { 0x16, 0x36 })
        {
            var size = source.ReadWord(0x02E0F2 + id * 4);
            Add(windows, id.ToString(), JsonSerializer.SerializeToNode(new PcBattleUiWindow(
                source.ReadWord(0x02E0F4 + id * 4), size & 255, size >> 8,
                source.ReadWord(0x02E233 + id * 3)))!);
        }
        var parent = Hash(document);
        AddIdentity(root["PreviousContentIdentities"]!.AsArray(), parent);
        AddIdentity(root["Opening"]!["CompatibleParentIdentities"]!.AsArray(), parent);
        var beforePayloads = Payloads(previous);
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
            var afterPayloads = Payloads(partial);
            if (beforePayloads.Count != afterPayloads.Count || beforePayloads.Any(pair =>
                !afterPayloads.TryGetValue(pair.Key, out var hash) || hash != pair.Value))
                throw new InvalidDataException("Original non-document package payload changed.");
            using (var check = new PcContent(partial, validateImagePixels: false, deferAnimations: true))
                if (!check.Data.BattleUi!.MessageTiles.ContainsKey(9) || !check.Data.BattleUi.MessageTiles.ContainsKey(10) ||
                    !check.Data.FieldMenuArtwork!.Windows.ContainsKey(0x16) || !check.Data.FieldMenuArtwork.Windows.ContainsKey(0x36))
                    throw new InvalidDataException("Original Dende artwork failed reload.");
            File.Move(partial, destination);
        }
        catch { if (File.Exists(partial)) File.Delete(partial); throw; }
        File.WriteAllText(reportPath, JsonSerializer.Serialize(new
        {
            Passed = true, ParentIdentity = parent, ContentIdentity = Hash(Document(destination)),
            Messages = new[] { 9, 10 }, Windows = new[] { 0x16, 0x36 },
            PreservedNonDocumentPayloads = beforePayloads.Count, AllNonDocumentPayloadHashesPreserved = true,
            RuntimeRomRequired = false, OriginalCpuExecuted = false
        }, new JsonSerializerOptions { WriteIndented = true }));
    }

    private static void Add(JsonObject target, string key, JsonNode value)
    {
        if (target[key] is not null && !JsonNode.DeepEquals(target[key], value))
            throw new InvalidDataException("Existing optional Dende artwork differs.");
        target[key] = value;
    }
    private static void AddIdentity(JsonArray identities, string parent)
    { if (!identities.Any(n => n?.GetValue<string>() == parent)) identities.Add(parent); }
    private static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
    private static byte[] Document(string path)
    {
        using var zip = ZipFile.OpenRead(path);
        using var source = (zip.GetEntry("game.json") ?? throw new InvalidDataException("Missing game.json.")).Open();
        using var buffer = new MemoryStream(); source.CopyTo(buffer); return buffer.ToArray();
    }
    private static Dictionary<string, string> Payloads(string path)
    {
        var result = new Dictionary<string, string>();
        using var zip = ZipFile.OpenRead(path);
        foreach (var entry in zip.Entries.Where(e => e.FullName != "game.json"))
        { using var data = entry.Open(); result.Add(entry.FullName, Convert.ToHexString(SHA256.HashData(data))); }
        return result;
    }
}
