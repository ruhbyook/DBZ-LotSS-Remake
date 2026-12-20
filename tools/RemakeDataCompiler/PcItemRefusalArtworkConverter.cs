using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

// Offline optional artwork upgrade. Runtime needs only the packaged tilemaps.
public static class PcItemRefusalArtworkConverter
{
    public static void Upgrade(string rom, string previous, string destination)
    {
        var reportPath = destination + ".item-refusal.json";
        if (File.Exists(destination) || File.Exists(destination + ".partial") || File.Exists(reportPath))
            throw new IOException("Choose fresh item-refusal content and report paths.");
        var source = new OriginalEffectData(File.ReadAllBytes(rom));
        if (source.ReadWord(0x02DA16 + 0x32 * 2) != 0xDE5E ||
            source.ReadWord(0x02DA16 + 0x34 * 2) != 0xDE92 ||
            source.ReadWord(0x02DA16 + 0x33 * 2) != 0xDE78 ||
            source.ReadWord(0x02E0F2 + 0x16 * 4) != 0x0808 ||
            source.ReadWord(0x02E0F4 + 0x16 * 4) != 0x0584 ||
            source.ReadWord(0x02E0F2 + 0x1A * 4) != 0x0610 ||
            source.ReadWord(0x02E0F4 + 0x1A * 4) != 0x011C ||
            source.ReadWord(0x02E0F2 + 0x1B * 4) != 0x080D ||
            source.ReadWord(0x02E0F4 + 0x1B * 4) != 0x02A2 ||
            source.ReadWord(0x02E0F2 + 0x2C * 4) != 0x0610 ||
            source.ReadWord(0x02E0F4 + 0x2C * 4) != 0x041C ||
            source.ReadWord(0x01A4F5 + 0x2C * 2) != 0xB0A0 ||
            source.ReadWord(0x01B0A1) != 0x04A0)
            throw new InvalidDataException("Original item-refusal layout/text pins changed.");
        var document = Document(previous);
        var root = JsonNode.Parse(document)!.AsObject();
        var art = root["FieldMenuArtwork"]?.AsObject() ?? throw new InvalidDataException("Existing field artwork required.");
        foreach (var pair in new[] { (Window: 0x1A, Template: 0x32), (Window: 0x1A, Template: 0x33), (Window: 0x1B, Template: 0x34) })
        {
            var size = source.ReadWord(0x02E0F2 + pair.Window * 4);
            var window = new PcBattleUiWindow(source.ReadWord(0x02E0F4 + pair.Window * 4), size & 255, size >> 8,
                source.ReadWord(0x02E233 + pair.Window * 3));
            var memory = new EffectVmMemory(new byte[0x20000]);
            memory.WriteByte(0xD66, pair.Window);
            new OriginalMessageWindows(source, memory).Redraw();
            // 01:AB4F / ABB0 dispatch fixed-layout messages32 /34.
            // Template33 is the protected Drop refusal;41 is a separate branch.
            new OriginalPlanningMenuArtwork(source, memory).Template(pair.Template);
            var tiles = Enumerable.Range(0, 1024).Select(i => (ushort)memory.ReadWord(0x3000 + i * 2)).ToArray();
            Add(art["Windows"]!.AsObject(), pair.Window.ToString(), JsonSerializer.SerializeToNode(window)!);
            Add(art["Templates"]!.AsObject(), pair.Template.ToString(), JsonSerializer.SerializeToNode(tiles)!);
        }
        // Repeated BP cards use dynamic labels in source window2C. Only add
        // the window definition: template2C has an unrelated source meaning.
        var powerSize = source.ReadWord(0x02E0F2 + 0x2C * 4);
        Add(art["Windows"]!.AsObject(), "44", JsonSerializer.SerializeToNode(new PcBattleUiWindow(
            source.ReadWord(0x02E0F4 + 0x2C * 4), powerSize & 255, powerSize >> 8,
            source.ReadWord(0x02E233 + 0x2C * 3)))!);
        if (root["BattleUi"]?["Labels"] is not JsonObject labels ||
            new[] { 0x21, 0x22, 0x23 }.Any(id => labels[id.ToString()] is null))
            throw new InvalidDataException("Original repeated BP-card source labels are unavailable.");
        var itemSize = source.ReadWord(0x02E0F2 + 0x16 * 4);
        Add(art["Windows"]!.AsObject(), "22", JsonSerializer.SerializeToNode(new PcBattleUiWindow(
            source.ReadWord(0x02E0F4 + 0x16 * 4), itemSize & 255, itemSize >> 8,
            source.ReadWord(0x02E233 + 0x16 * 3)))!);
        var category = source.ReadWord(0x02E233 + 0x0C * 3);
        art["BattleItems"]!["CategoryCursors"] = JsonSerializer.SerializeToNode(Enumerable.Range(0, 3)
            .Select(row => category + source.ReadWord(0x01BF61 + row * 2)).ToArray());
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
                if (!check.Data.FieldMenuArtwork!.Templates.ContainsKey(0x32) ||
                    !check.Data.FieldMenuArtwork.Templates.ContainsKey(0x34) ||
                    !check.Data.FieldMenuArtwork.Windows.ContainsKey(0x2C))
                    throw new InvalidDataException("Original item-refusal artwork failed reload.");
            File.Move(partial, destination);
        }
        catch { if (File.Exists(partial)) File.Delete(partial); throw; }
        File.WriteAllText(reportPath, JsonSerializer.Serialize(new
        {
            Passed = true, ParentIdentity = parent, ContentIdentity = Hash(Document(destination)),
            Templates = new[] { 0x32, 0x33, 0x34 }, Windows = new[] { 0x16, 0x1A, 0x1B, 0x2C }, CategoryRows = 3,
            PreservedNonDocumentPayloads = beforePayloads.Count, AllNonDocumentPayloadHashesPreserved = true,
            RuntimeRomRequired = false, OriginalCpuExecuted = false
        }, new JsonSerializerOptions { WriteIndented = true }));
    }

    private static void Add(JsonObject target, string key, JsonNode value)
    {
        if (target[key] is not null && !JsonNode.DeepEquals(target[key], value))
            throw new InvalidDataException("Existing optional refusal artwork differs.");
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
