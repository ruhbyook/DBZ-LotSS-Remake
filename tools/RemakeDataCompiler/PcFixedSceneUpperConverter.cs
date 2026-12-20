using System.Collections.Concurrent;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

public static class PcFixedSceneUpperConverter
{
    private sealed record CachedLayer(string? Key);

    public static object Upgrade(string reference, string previous, string destination, bool spiritBomb = false)
    {
        if (File.Exists(destination) || File.Exists(destination + ".partial"))
            throw new IOException("Choose a fresh fixed-scene output.");
        using var parent = new PcContent(previous, validateImagePixels: false, deferAnimations: true);
        var bank = parent.Data.BattleArtwork!.Skills!;
        var inherited = bank.FixedSceneUpper;
        if (spiritBomb ? inherited is null || inherited.AdditionalScenes?.Contains(6) == true : inherited is not null)
            throw new InvalidDataException("The requested fixed-scene upper family is already present or lacks its parent.");
        var groups = bank.Tracks.Where(track => spiritBomb ? track.Scene == 6 : track.Scene is >= 1 and <= 4)
            .GroupBy(track => track.Clip).ToArray();
        // Materialize the retained read-only clocks before parallel reference work.
        var retained = groups.ToDictionary(group => group.Key, group => bank.Clips[group.Key].Motion);
        var rom = File.ReadAllBytes(reference);
        var layers = new ConcurrentDictionary<string, PcFixedSceneUpperLayer>(inherited?.Layers ?? []);
        var backgrounds = new ConcurrentDictionary<string, CachedLayer>();
        var bindings = new ConcurrentDictionary<int, string?[]>(inherited?.Clips ?? []);
        var frames = 0;
        var contexts = 0;
        var completed = 0;
        Parallel.ForEach(groups, new ParallelOptions { MaxDegreeOfParallelism = Math.Min(4, Environment.ProcessorCount) }, group =>
        {
            var source = new OriginalEffectData(rom);
            var graphics = new OriginalBattleGraphics(rom);
            string?[]? bound = null;
            foreach (var track in group)
            {
                var drawing = new PcSkillLayerReference();
                var upper = new List<string?>();
                var support = track.Scene == 3 ? 9 : track.Scene == 4 ? 83 : 0;
                var effect = track.Scene == 6 ? PcSpiritBombVisualContext.Effect(track.Context) :
                    track.Scene == 3 ? 0x5C : track.Scene == 4 ? 0x6B : track.Action + 31;
                var target = track.Scene is 4 or 6 ? track.Target!.Value : 2;
                var stage = track.Scene == 1 ? 1 : track.Scene == 2 ? 2 : track.Scene == 6 ? 0 : track.Context;
                var motion = PcPhysicalMotionReference.Build(source, effect, track.Air, false,
                    track.Result, track.Flags, graphics: graphics, skill: support == 0,
                    playerIdentity: track.Actor, enemyIdentity: target,
                    playerFavorite: (track.Context & 4) != 0 ? 6 : 0,
                    presentationCounter: stage, supportActor: support,
                    resultOverride: track.Scene == 2 ? new BattleResultState(3, 3, 65535) : track.Scene == 6 ?
                        new BattleResultState(track.Result == 0 ? 0 : 1, track.Result == 0 ? 0 : track.Result - 1, 0) : null,
                    spiritBombState: track.Scene == 6 ? effect == 0x59 ? 129 : 0 : null,
                    observeEffects: (frame, memory, video, front, body, back) =>
                    {
                        var sourceKey = drawing.UpperKey(memory, video);
                        var layer = backgrounds.GetOrAdd(sourceKey, _ =>
                        {
                            var (pixels, depth) = drawing.UpperOverlay(memory, video);
                            if (!pixels.SequenceEqual(drawing.UpperBackground(memory, video)))
                                throw new InvalidDataException("Upper layer differs from the independent source raster.");
                            if (!depth.Any(value => value != 0)) return new CachedLayer(null);
                            var capture = new PcFixedSceneUpperLayer(pixels, depth);
                            var key = capture.Identity();
                            layers.TryAdd(key, capture);
                            return new CachedLayer(key);
                        });
                        upper.Add(layer.Key);
                    }, observeWrites: drawing.Writes, observePalette: drawing.Palette);
                var old = retained[group.Key];
                if (!motion.Frames.SequenceEqual(old.Frames) || !motion.Cues.SequenceEqual(old.Cues) ||
                    upper.Count != old.Frames.Length)
                    throw new InvalidDataException($"Retained fixed-scene motion/audio differs at clip{group.Key}.");
                if (bound is not null && !bound.SequenceEqual(upper))
                    throw new InvalidDataException($"Aliased fixed-scene upper drawing differs at clip{group.Key}.");
                bound ??= upper.ToArray();
                Interlocked.Add(ref frames, upper.Count);
                Interlocked.Increment(ref contexts);
            }
            if (!bindings.TryAdd(group.Key, bound!) && !bindings[group.Key].SequenceEqual(bound!))
                throw new InvalidDataException("An inherited fixed-scene binding differs from the new family.");
            var count = Interlocked.Increment(ref completed);
            if (count % 25 == 0) Console.WriteLine($"Resolved fixed-scene clips{count}/{groups.Length}, contexts{contexts}, frames{frames}.");
        });
        var upperData = new PcFixedSceneUpperData
        {
            AdditionalScenes = spiritBomb ? [6] : null,
            Clips = bindings.OrderBy(pair => pair.Key).ToDictionary(pair => pair.Key, pair => pair.Value),
            Layers = layers.OrderBy(pair => pair.Key).ToDictionary(pair => pair.Key, pair => pair.Value)
        };
        using var archive = ZipFile.OpenRead(previous);
        using var input = archive.GetEntry("game.json")!.Open();
        var document = JsonNode.Parse(input)!.AsObject();
        document["BattleArtwork"]!["Skills"]!["FixedSceneUpper"] = JsonSerializer.SerializeToNode(upperData);
        foreach (var ancestry in new[] { document["PreviousContentIdentities"]!.AsArray(),
            document["Opening"]!["CompatibleParentIdentities"]!.AsArray() })
            if (!ancestry.Any(value => value!.GetValue<string>() == parent.Identity)) ancestry.Add(parent.Identity);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        File.Copy(previous, destination + ".partial");
        using (var updated = ZipFile.Open(destination + ".partial", ZipArchiveMode.Update))
        {
            updated.GetEntry("game.json")!.Delete();
            using var output = updated.CreateEntry("game.json", CompressionLevel.Fastest).Open();
            JsonSerializer.Serialize(output, document);
        }
        using (var loaded = new PcContent(destination + ".partial", validateImagePixels: false, deferAnimations: true))
            if (loaded.Data.BattleArtwork!.Skills!.FixedSceneUpper!.Clips.Count != bindings.Count)
                throw new InvalidDataException("Fixed-scene upper loader round trip failed.");
        File.Move(destination + ".partial", destination);
        return new { Passed = true, Contexts = contexts, Clips = groups.Length, SourceFrames = frames,
            UpperLayers = layers.Count, SourceBackgroundStates = backgrounds.Count,
            ParentIdentity = parent.Identity, ExistingImagesAndAnimationPayloadsRetained = true,
            SourceCpuExecuted = false, NewGlobalImages = 0, UpperRows = 40 };
    }
}
