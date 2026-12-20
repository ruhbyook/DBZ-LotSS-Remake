using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

public static class PcScouterUiConverter
{
    public static void Upgrade(string rom, string previous, string destination)
    {
        if (File.Exists(destination) || File.Exists(destination + ".partial"))
            throw new IOException("Choose a fresh Scouter UI package path.");
        byte[] original;
        using (var archive = ZipFile.OpenRead(previous))
        using (var input = archive.GetEntry("game.json")!.Open())
        using (var output = new MemoryStream()) { input.CopyTo(output); original = output.ToArray(); }
        var document = JsonNode.Parse(original)!.AsObject();
        var ui = document["BattleUi"]?.Deserialize<PcBattleUiData>() ??
            throw new InvalidDataException("Package the original battle UI first.");
        if (ui.Scouter is not null) throw new InvalidDataException("Scouter UI already exists.");
        var source = new OriginalEffectData(File.ReadAllBytes(rom));
        if (source.ReadWord(0x01F3C7) != 0x3133 || source.ReadWord(0x01F3CE) != 0x3134 ||
            source.ReadByte(0x01F455) != 0xA9 || source.ReadByte(0x01F45F) != 0xA9)
            throw new InvalidDataException("Original Scouter display primary bytes differ.");
        var art = new PcScouterUiData { Analyzing = Caption(source, 2), Broken = Caption(source, 4) };
        foreach (var id in new[] { 0x3A, 0x3B, 0x3C })
        {
            var memory = new EffectVmMemory(new byte[0x20000]);
            OriginalHudResource.Draw(source, memory, id, 0x200, null);
            art.Markers.Add(id, Enumerable.Range(0, 1024)
                .Where(index => memory.ReadWord(0x3000 + index * 2) != 0)
                .Select(index => new PcScouterTile(index * 2 - 0x200,
                    (ushort)memory.ReadWord(0x3000 + index * 2))).ToArray());
        }
        art.BarPatterns = Enumerable.Range(0, 12).Select(index =>
        {
            var phase = index / 3;
            var column = index % 3;
            var attributes = phase >= 2 && column >= 2 ? 0x3000 : 0x3100;
            return (ushort)(attributes | source.ReadByte(0x01F3B1 + index));
        }).ToArray();
        foreach (var actor in document["Actors"]!.Deserialize<PcActor[]>()!)
        {
            art.MainScroll.Add(actor.Id, source.ReadWord(0x01E918 + actor.Id * 2));
            art.SmallScroll.Add(actor.Id, source.ReadWord(0x01E9BE + actor.Id * 2));
        }
        ui.Scouter = art;
        document["BattleUi"] = JsonSerializer.SerializeToNode(ui);
        var parent = Convert.ToHexString(SHA256.HashData(original));
        foreach (var identities in new[] { document["PreviousContentIdentities"]!.AsArray(),
                     document["Opening"]!["CompatibleParentIdentities"]!.AsArray() })
            if (!identities.Any(value => value!.GetValue<string>() == parent)) identities.Add(parent);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        var partial = destination + ".partial";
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
                if (JsonSerializer.Serialize(loaded.Data.BattleUi!.Scouter) != JsonSerializer.Serialize(art))
                    throw new InvalidDataException("Original Scouter art failed its loader round trip.");
            File.Move(partial, destination);
        }
        catch { if (File.Exists(partial)) File.Delete(partial); throw; }
        File.WriteAllText(destination + ".scouter-ui.json", JsonSerializer.Serialize(new
        {
            Passed = true, ParentIdentity = parent, ContentSha256 = Hash(destination),
            SourceSha256 = Hash(rom), SourceCpuExecuted = false, NewImagePayloads = 0,
            ExistingArchivePayloadsPreserved = true, ExistingGameplayDataPreserved = true,
            CaptionScripts = new[] { 2, 4 }, SourceMask = "BG2 subtract RGB555(18,14,29)",
            Scope = "Original Scouter bitmap display using existing native scan phases and timing."
        }, new JsonSerializerOptions { WriteIndented = true }));
    }

    internal static ushort[] Caption(OriginalEffectData source, int id, int kind = 0x20, bool immediate = false)
    {
        var memory = new EffectVmMemory(new byte[0x20000]);
        memory.WriteByte(0x61, 1);
        memory.WriteByte(0x25, 2);
        memory.WriteByte(0x27, 2);
        memory.WriteByte(0xD66, kind);
        memory.WriteByte(0x1D0, 5);
        new OriginalMessageWindows(source, memory).Redraw();
        var script = new OriginalBattleVisualScript(source, memory);
        script.InitializeFieldTable();
        script.Start(id);
        if (immediate) memory.WriteByte(0x71B, 0xA0);
        var runner = new PcCaptionMessageReference(source, memory, null, _ => { }, false);
        for (var tick = 0; tick < 2048; tick++)
        {
            runner.ExecuteTick();
            memory.WriteByte(0x800, 0);
            memory.WriteByte(0x808, 0);
            if ((memory.ReadByte(0x71B) & 15) == 3 || memory.ReadByte(0x71B) < 128)
                return Enumerable.Range(0, 1024).Select(index =>
                    (ushort)memory.ReadWord(0x3000 + index * 2)).ToArray();
        }
        throw new InvalidDataException("Scouter source caption did not reach its complete text boundary.");
    }

    private static string Hash(string path)
    { using var input = File.OpenRead(path); return Convert.ToHexString(SHA256.HashData(input)); }
}
