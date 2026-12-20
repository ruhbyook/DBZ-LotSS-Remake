using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

// Offline-only bounded Scene22 conversion. Inputs are the retained selected
// source-record wrappers already used by PcSyougekihaComponentConverter.
// No ROM, CPU implementation or captured runtime owner enters the PC build.
public static class PcSyougekihaUpperConverter
{
    public static object Upgrade(string reference, string previous, string class0SourceRecords,
        string class1SourceRecords, string destination)
    {
        if (File.Exists(destination) || File.Exists(destination + ".partial"))
            throw new IOException("Choose a fresh Syougekiha upper output.");
        static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
        var rom = File.ReadAllBytes(reference);
        if (Hash(rom) != "F5226E5174E8EEE85FF4700A99BE8E35759F41419C97295C73DD33B3CD16010C")
            throw new InvalidDataException("The qualified Syougekiha reference changed.");
        using var parent = new PcContent(previous, validateImagePixels: false, deferAnimations: true);
        var bank = parent.Data.BattleArtwork!.Skills!;
        if (bank.SyougekihaUpper is not null)
            throw new InvalidDataException("Syougekiha upper ownership is already present.");
        static JsonObject Context(string path)
        {
            var wrapper = JsonNode.Parse(File.ReadAllBytes(path))!.AsObject();
            return (JsonObject)(wrapper["NormalizedContext"] ?? throw new InvalidDataException(
                "Missing retained normalized Syougekiha source context.")).DeepClone();
        }
        var contexts = new[] { Context(class0SourceRecords), Context(class1SourceRecords) };
        var groups = bank.Tracks.Where(track => track.Scene == PcSyougekihaContext.Scene)
            .GroupBy(track => track.Clip).ToArray();
        if (groups.Length != 14)
            throw new InvalidDataException("The qualified Syougekiha family requires exactly 14 retained clips.");
        var data = new PcSyougekihaUpperData();
        var frames = 0;
        var checks = 0;
        var evidence = new List<object>();
        foreach (var group in groups)
        {
            var track = group.First();
            var style = PcSyougekihaContext.Palette(track.Context);
            var hits = PcSyougekihaContext.Hits(track.Context) == 0 ? 0 : 1;
            var rank = hits == 0 ? 0 : Math.Min(3, PcSyougekihaContext.RawRank(track.Context));
            var retained = bank.Clips[group.Key];
            var phases = new Dictionary<int, string[]>();
            foreach (var phase in PcSkillPaletteData.RequiredPhases(bank, group.Key))
            {
                var context = (JsonObject)contexts[style].DeepClone();
                var clock = context["SourceClock4F"]!.GetValue<int>();
                context["SourceClock4F"] = (clock & ~7) | phase;
                context["EffectEntryAfterHeader"] = true;
                context["SourceRecipe"] = "ordinary-selected-phase2-after-header-1";
                var entry = JsonSerializer.SerializeToElement(context);
                var actor = entry.GetProperty("Party").EnumerateArray().Single(row =>
                    row.GetProperty("Index").GetInt32() == entry.GetProperty("PlayerIndex").GetInt32())
                    .GetProperty("Record").GetProperty("CardId").GetInt32();
                var rawDamage = entry.GetProperty("RawDamage").GetInt32();
                var source = new OriginalEffectData(rom);
                var graphics = new OriginalBattleGraphics(rom);
                var drawing = new PcSkillLayerReference();
                var keys = new List<string>();
                var motion = PcPhysicalMotionReference.Build(source, 0x20, false, false,
                    hits == 0 ? 0 : 1 + rank, 1, graphics: graphics, skill: true,
                    playerIdentity: actor, enemyIdentity: 56,
                    resultOverride: new BattleResultState(hits, rank, rawDamage), syougekiha: entry,
                    observeWrites: drawing.Writes, observePalette: drawing.Palette,
                    observeEffects: (frame, memory, video, front, body, back) =>
                    {
                        var (pixels, depth, indices) = drawing.IndexedUpperOverlay(memory, video);
                        var independent = drawing.UpperBackground(memory, video);
                        if (!pixels.SequenceEqual(independent))
                            throw new InvalidDataException("Indexed upper BG differs from independent source raster.");
                        var palette = video.Cgram.Span;
                        for (var index = 0; index < indices.Length; index++)
                        {
                            if (depth[index] == 0) continue;
                            var rgb = palette[indices[index] * 2] | palette[indices[index] * 2 + 1] << 8;
                            for (var channel = 0; channel < 3; channel++)
                            {
                                var component = (rgb >> (channel * 5)) & 31;
                                if (pixels[index * 4 + channel] != (byte)(component << 3 | component >> 2))
                                    throw new InvalidDataException("Upper index palette mismatch.");
                            }
                        }
                        var layer = new PcSyougekihaUpperLayer(indices, depth);
                        var key = layer.Identity();
                        data.Layers.TryAdd(key, layer);
                        keys.Add(key);
                        frames++;
                        checks += 2;
                    });
                var expected = Enumerable.Range(0, retained.Motion.Frames.Length).Select(frame =>
                    bank.PaletteAnimations!.Frame(group.Key,
                        entry.GetProperty("SourceClock51").GetInt32() & 255, frame, phase).Motion).ToArray();
                if (!motion.Frames.SequenceEqual(expected) || !motion.Cues.SequenceEqual(retained.Motion.Cues) ||
                    keys.Count != retained.Motion.Frames.Length)
                    throw new InvalidDataException($"Retained motion/audio changed at clip{group.Key}/phase{phase}; frames{keys.Count}/{retained.Motion.Frames.Length}.");
                phases.Add(phase, keys.ToArray());
                evidence.Add(new { Clip = group.Key, Phase = phase, Style = style,
                    Frames = keys.Count, MotionAndCuesPreserved = true });
                Console.WriteLine($"Qualified Syougekiha upper clip{group.Key}, phase{phase}: {keys.Count}frames.");
            }
            data.Clips.Add(group.Key, phases);
        }
        byte[] document;
        using (var archive = ZipFile.OpenRead(previous))
        using (var input = archive.GetEntry("game.json")!.Open())
        using (var copy = new MemoryStream())
        {
            input.CopyTo(copy);
            document = copy.ToArray();
        }
        var root = JsonNode.Parse(document)!;
        var identity = Hash(document);
        root["BattleArtwork"]!["Skills"]!["SyougekihaUpper"] = JsonSerializer.SerializeToNode(data);
        var ancestry = root["PreviousContentIdentities"]!.AsArray();
        if (!ancestry.Any(node => node!.GetValue<string>() == identity)) ancestry.Add(identity);
        // Preserve both compatibility owners: otherwise loading a same-assets
        // parent save could enter unrelated previous-content story migrations.
        if (root["Opening"] is JsonObject opening)
        {
            var compatible = opening["CompatibleParentIdentities"]?.AsArray() ?? new JsonArray();
            if (opening["CompatibleParentIdentities"] is null) opening["CompatibleParentIdentities"] = compatible;
            if (!compatible.Any(node => node!.GetValue<string>() == identity)) compatible.Add(identity);
        }
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        var copied = 0;
        using (var input = ZipFile.OpenRead(previous))
        using (var output = ZipFile.Open(destination + ".partial", ZipArchiveMode.Create))
        foreach (var entry in input.Entries)
        {
            using var target = output.CreateEntry(entry.FullName, CompressionLevel.Fastest).Open();
            if (entry.FullName == "game.json") target.Write(JsonSerializer.SerializeToUtf8Bytes(root));
            else
            {
                using var stream = entry.Open();
                stream.CopyTo(target);
                copied++;
            }
        }
        File.Move(destination + ".partial", destination);
        using (var check = new PcContent(destination, validateImagePixels: false, deferAnimations: true))
            if (check.Data.BattleArtwork!.Skills!.SyougekihaUpper!.Clips.Count != data.Clips.Count)
                throw new InvalidDataException("Published Syougekiha upper clips mismatch.");
        return new { Passed = true, ParentContent = identity, ReferenceSha256 = Hash(rom),
            SourceContext0 = Hash(File.ReadAllBytes(class0SourceRecords)),
            SourceContext1 = Hash(File.ReadAllBytes(class1SourceRecords)),
            Clips = data.Clips.Count, Layers = data.Layers.Count, Frames = frames, Checks = checks,
            CopiedNonDocumentEntries = copied, ScenesReplaced = false, MotionAndAudioPreserved = true,
            OriginalCpuExecuted = false, RuntimeRomRequired = false, Cases = evidence };
    }
}
