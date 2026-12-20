using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

internal static partial class PcOrdinaryBarrageBindingChecks
{
    internal static object RunSyougekihaReuse(PcContent content, byte[] rom, string actualContext,
        string sourceProof, string p0ComponentManifest,
        string qualifiedNativeProof = "generated/gameplay14518-syougekiha-native.json")
    {
        const string contextSha = "7CACD1B1113C9663AE4EC495F1A6D857372541C2A1749F7394597760273392AB";
        const string p0ManifestSha = "2808882D7504FB4160FC746953EF493CD225701FACA24A17F4800F0B2C4D2379";
        const string nativeSha = "7FCB120BD20C63951A27FFD18C942A8F413D7ECF6E272DF723A2AFAD4092C0EB";
        const string p0SourceSha = "A94B36B17250A9307E95897F13FD74C06E54A557D03CEA69D54784ABE70570AA";
        var checks = 0;
        var bodyComparisons = 0;
        var offsetComparisons = 0;
        var visible = new int[2];
        void Check(bool condition, string message)
        {
            checks++;
            if (!condition) throw new InvalidDataException(message);
        }
        byte[] Pin(string path, string expected)
        {
            var bytes = File.ReadAllBytes(path);
            Check(Sha(bytes) == expected, "Exact retained Syougekiha reuse input " + path);
            return bytes;
        }
        var contextBytes = Pin(actualContext, contextSha);
        var sourceBytes = File.ReadAllBytes(sourceProof);
        var sourceSha = Sha(sourceBytes);
        var componentBytes = Pin(p0ComponentManifest, p0ManifestSha);
        using var contextDocument = JsonDocument.Parse(contextBytes);
        using var sourceDocument = JsonDocument.Parse(sourceBytes);
        using var componentDocument = JsonDocument.Parse(componentBytes);
        using var retainedDocument = JsonDocument.Parse(Pin(qualifiedNativeProof, nativeSha));
        var input = contextDocument.RootElement;
        var proof = sourceDocument.RootElement;
        var component = componentDocument.RootElement;
        var retained = retainedDocument.RootElement;
        Check(Sha(rom) == "F5226E5174E8EEE85FF4700A99BE8E35759F41419C97295C73DD33B3CD16010C" &&
              proof.GetProperty("Passed").GetBoolean() && proof.GetProperty("ReferenceSha256").GetString() == Sha(rom) &&
              proof.GetProperty("NativeContextSha256").GetString() == contextSha &&
              proof.GetProperty("NativeLibraryCalls").GetInt32() == 0 && !proof.GetProperty("OriginalCpuExecuted").GetBoolean() &&
              proof.GetProperty("SourceCases").GetInt32() == 1 && proof.GetProperty("DeterministicRepeats").GetInt32() == 1,
            "One independent actual Super Saiyan source movie retains its exact input and deterministic repeat.");
        Check(input.GetProperty("Actor").GetInt32() == 59 && input.GetProperty("Action").GetInt32() == 1 &&
              input.GetProperty("SelectedEnemyIdentity").GetInt32() == 56 && input.GetProperty("PlayerIndex").GetInt32() == 0 &&
              input.GetProperty("Map").GetInt32() == 24 && !input.GetProperty("Air").GetBoolean() &&
              input.GetProperty("MapFlags").GetInt32() == 1 && input.GetProperty("Terrain").GetInt32() == 0 &&
              input.GetProperty("BackgroundIndex").GetInt32() == 0 && input.GetProperty("SourceClock4F").GetInt32() == 22746 &&
              input.GetProperty("SourceClock51").GetInt32() == 750 && !input.GetProperty("SourcePreviousKaioken").GetBoolean(),
            "Actual Super Saiyan59/Frieza56 ground venue and independent original clocks are retained.");
        var actual = proof.GetProperty("Cases").EnumerateArray().Single();
        Check(actual.GetProperty("Hits").GetInt32() == 2 && actual.GetProperty("Rank").GetInt32() == 2 &&
              actual.GetProperty("Modifier").GetInt32() == 0 && actual.GetProperty("RawDamage").GetInt32() == 38 &&
              actual.GetProperty("Latch").GetInt32() == 111 && actual.GetProperty("Staged").GetInt32() == 0 &&
              actual.GetProperty("Frames").GetInt32() == 286,
            "The actual eligible public cast preserves two hits, rank2, damage38 and its source latch.");
        var beforePath = input.GetProperty("NativeCheckpoint").GetString()!;
        var afterPath = input.GetProperty("AfterCheckpoint").GetString()!;
        var beforeBytes = Pin(beforePath, input.GetProperty("NativeCheckpointSha256").GetString()!);
        var afterBytes = Pin(afterPath, input.GetProperty("AfterCheckpointSha256").GetString()!);
        Check(retained.GetProperty("Passed").GetBoolean() && retained.GetProperty("ComponentManifestSha256").GetString() == p0ManifestSha &&
              retained.GetProperty("ContentIdentity").GetString() == content.Identity &&
              component.GetProperty("ContentSha256").GetString() == retained.GetProperty("ContentSha256").GetString(),
            "Reuse starts with the unchanged P0 archive already qualified by complete native bodies and pictures.");
        var binding = component.GetProperty("Contexts").EnumerateArray().Single(row =>
            row.GetProperty("Hits").GetInt32() == 1 && row.GetProperty("Rank").GetInt32() == 2 && row.GetProperty("Modifier").GetInt32() == 0);
        var clipIndex = binding.GetProperty("NativeClip").GetInt32();
        Check(clipIndex == 5480 && binding.GetProperty("SourceEqual").GetBoolean() &&
              retained.GetProperty("ResolvedComponentCases").EnumerateArray().Any(row =>
                  row.GetProperty("Hits").GetInt32() == 1 && row.GetProperty("Rank").GetInt32() == 2 &&
                  row.GetProperty("NativeClip").GetInt32() == clipIndex && row.GetProperty("Frames").GetInt32() == 286),
            "The selected reused clip is the fully qualified P0 one-hit rank2 basis.");
        using var p0SourceDocument = JsonDocument.Parse(Pin(binding.GetProperty("SourceProof").GetString()!, p0SourceSha));
        var basis = p0SourceDocument.RootElement.GetProperty("Cases").EnumerateArray().Single(row =>
            row.GetProperty("Hits").GetInt32() == 1 && row.GetProperty("Rank").GetInt32() == 2 && row.GetProperty("Modifier").GetInt32() == 0);
        var clip = content.Data.BattleArtwork!.Skills!.Clips[clipIndex];
        var expected = actual.GetProperty("FrameHashes").Deserialize<string[]>()!;
        var motions = actual.GetProperty("MotionFields").Deserialize<PcMotionFrame[]>()!;
        var sounds = actual.GetProperty("Sounds").Deserialize<PcMotionCue[]>()!;
        var basisMotion = basis.GetProperty("MotionFields").Deserialize<PcMotionFrame[]>()!;
        var basisSounds = basis.GetProperty("Sounds").Deserialize<PcMotionCue[]>()!;
        Check(expected.Length == 286 && clip.Motion.Frames.SequenceEqual(motions) && motions.SequenceEqual(basisMotion) &&
              clip.Motion.Cues.SequenceEqual(sounds) && sounds.SequenceEqual(basisSounds),
            "Actual two-hit Super Saiyan source directly closes reuse of the one-hit P0 motion and finite cue clock.");
        var draws = actual.GetProperty("DrawComponents").EnumerateArray().ToArray();
        var oldDraws = basis.GetProperty("DrawComponents").EnumerateArray().ToArray();
        var plans = binding.GetProperty("Components").EnumerateArray().ToArray();
        Check(draws.Length == expected.Length && oldDraws.Length == expected.Length && plans.Length == expected.Length,
            "Every actual and retained source component frame is represented.");
        var art = content.Data.BattleArtwork!;
        var original = new OriginalEffectData(rom);
        foreach (var id in new[] { 59, 56 })
            Check(art.Poses!.Families[id] == original.ReadByte(0x1ECB09 + id * 4) &&
                  art.LargeActors[id] == original.ReadByte(0x0D8200 + id), "Actual body source family and attributes.");
        var firstBackground = actual.GetProperty("PaletteEvents").EnumerateArray()
            .Where(value => value.GetProperty("BackgroundUpdated").GetBoolean())
            .Select(value => value.GetProperty("AfterFrame").GetInt32() + 1).DefaultIfEmpty(int.MaxValue).Min();
        byte[] columns = [255, 255];
        bool[] guarded = [false, false];
        var changedBodyFrames = 0;
        for (var frame = 0; frame < expected.Length; frame++)
        {
            var observed = draws[frame].GetProperty("Components");
            var prior = oldDraws[frame].GetProperty("Components");
            var plan = plans[frame];
            var motion = clip.Motion.Frames[frame];
            var visual = clip.Visuals.Frames[frame];
            foreach (var name in new[] { "FrontEnd", "ActorEnd", "BackEnd", "FinalEnd" })
                Check(observed.GetProperty(name).GetInt32() == plan.GetProperty(name).GetInt32(), "Retained native OAM body/nonbody span at " + frame);
            var color = observed.GetProperty("Backdrop").GetInt32();
            static byte Expand(int value) => (byte)((value & 31) << 3 | (value & 31) >> 2);
            Check((visual.Fills[0] ?? art.Motion!.Backdrops[0]) == new PcBattleBackdrop(Expand(color), Expand(color >> 5), Expand(color >> 10)) &&
                  (frame < firstBackground ? visual.Fills[0] is null : visual.Fills[0] is not null), "Actual inherited venue and source-owned backdrop boundary.");
            for (var side = 0; side < 2; side++)
            {
                var lane = side * 2;
                var id = side == 0 ? 59 : 56;
                var span = observed.GetProperty("ActorSpans").EnumerateArray().Single(value => value.GetProperty("Lane").GetInt32() == lane);
                var prototype = plan.GetProperty(side == 0 ? "Left" : "Right");
                var pose = span.GetProperty("Pose").GetInt32();
                var flags = span.GetProperty("Flags").GetInt32() ^ (span.GetProperty("MirrorState").GetInt32() == 25 ? 64 : 0);
                var hidden = span.GetProperty("Hidden").GetBoolean();
                var family = span.GetProperty("DistanceIndex").GetInt32();
                Check(span.GetProperty("Identity").GetInt32() == id && prototype.GetProperty("Pose").GetInt32() == pose &&
                      prototype.GetProperty("Flags").GetInt32() == flags && prototype.GetProperty("Family").GetInt32() == family &&
                      prototype.GetProperty("Hidden").GetBoolean() == hidden && (hidden || family == art.Poses!.Families[id]),
                    "Actual59 identity uses the same qualified geometry without rebinding its prototype body pixels.");
                var maskElement = span.GetProperty("Mask");
                if (span.GetProperty("UploadedBytes").ValueKind != JsonValueKind.Null)
                {
                    var mask = maskElement.ValueKind == JsonValueKind.Null ? 65535 : maskElement.GetInt32();
                    Check((mask & 255) == (mask >> 8), "Symmetric source column-mask fade remains representable.");
                    columns[side] = (byte)mask;
                    guarded[side] = maskElement.ValueKind != JsonValueKind.Null && span.GetProperty("Fade").GetInt32() < 128;
                }
                Check((side == 0 ? visual.LeftColumns : visual.RightColumns) == (hidden ? 0 : columns[side]) &&
                      (side == 0 ? visual.LeftGuarded : visual.RightGuarded) == (!hidden && guarded[side]), "Actual source body columns and fade guard.");
                Check(art.Poses!.Offset(id, pose, (flags & 64) != 0) == Offset(original, id, pose, (flags & 64) != 0), "Actual source family-distance pose offset.");
                offsetComparisons++;
                var isolated = observed.GetProperty("BodyOnly").EnumerateArray().Single(value => value.GetProperty("Lane").GetInt32() == lane);
                Check(Sha(Body(content, motion, visual, id, side)) == isolated.GetProperty("Sha256").GetString(),
                    "Actual Super Saiyan/Frieza isolated atlas palette, pose and offset equal independent source " + frame + "/" + side);
                bodyComparisons++;
                if (isolated.GetProperty("OpaquePixels").GetInt32() > 0) visible[side]++;
                if (side == 0 && isolated.GetProperty("Sha256").GetString() != prior.GetProperty("BodyOnly").EnumerateArray()
                    .Single(value => value.GetProperty("Lane").GetInt32() == 0).GetProperty("Sha256").GetString()) changedBodyFrames++;
            }
            void Effects(PcEffectSprite[] sprites, string side)
            {
                var pixels = new byte[256 * 128 * 4];
                PcBattleRenderer.RenderEffects(content, sprites, pixels);
                Clip(pixels);
                var observedHash = observed.GetProperty(side + "Effects").GetProperty("Sha256").GetString();
                Check(Sha(pixels) == observedHash && observedHash == prior.GetProperty(side + "Effects").GetProperty("Sha256").GetString(),
                    "Actual two-hit nonbody effects retain the source-qualified P0 one-hit plan.");
            }
            Effects(clip.Effects[frame].Front, "Front");
            Effects(clip.Effects[frame].Back, "Back");
            var background = new byte[256 * 128 * 4];
            var depth = new byte[256 * 128];
            PcBattleRenderer.RenderBackdrop(content, 0, motion with { Layers = visual.TerrainMask }, background, depth, visual.Fills[0]);
            for (var pixel = 0; pixel < depth.Length; pixel++)
                if (depth[pixel] == 0) background.AsSpan(pixel * 4, 4).Clear();
            if (visual.Overlays.Single() is { } overlay) PcBattleRenderer.RenderImpact(content, overlay, background, depth);
            Clip(background);
            var backgroundHash = observed.GetProperty("BackgroundOnlySha256").GetString();
            Check(Sha(background) == backgroundHash && backgroundHash == prior.GetProperty("BackgroundOnlySha256").GetString(),
                "Super Saiyan uses the same actual venue and dynamic background plan.");
            Check(Sha(PcResolvedSkillRenderer.Render(content, clip, frame, 59, 56, 0, true)) == expected[frame],
                "Every actual native Super Saiyan frame equals independent source " + frame);
        }
        Check(visible.All(value => value > 0) && changedBodyFrames > 0,
            "Both actual bodies are visible and Super Saiyan uses its distinct existing body pixels.");
        Check(Sha(File.ReadAllBytes(actualContext)) == contextSha && Sha(File.ReadAllBytes(sourceProof)) == sourceSha &&
              Sha(File.ReadAllBytes(p0ComponentManifest)) == p0ManifestSha && Sha(File.ReadAllBytes(qualifiedNativeProof)) == nativeSha &&
              Sha(File.ReadAllBytes(beforePath)) == Sha(beforeBytes) && Sha(File.ReadAllBytes(afterPath)) == Sha(afterBytes),
            "All retained source, qualified component and actual checkpoint files remain byte-identical.");
        return new { Passed = true, Checks = checks, Actor = 59, ActualRecipient = 56,
            ContentIdentity = content.Identity, ContentSha256 = retained.GetProperty("ContentSha256").GetString(),
            NativeContextSha256 = contextSha, SourceProofSha256 = sourceSha, RetainedNativeProofSha256 = nativeSha,
            ComponentManifestSha256 = p0ManifestSha, NativeClip = clipIndex, ActualSourceFrames = expected.Length,
            StrictNativeSourceFrames = expected.Length, IsolatedBodyRgbaComparisons = bodyComparisons,
            SourcePoseOffsetComparisons = offsetComparisons, QualifiedBasisHits = 1, ActualHits = 2,
            RawRank = 2, Modifier = 0, ActualRawDamage = 38, HitCountAliasQualified = true,
            SourceClock4F = 22746, SourceClock51 = 750, DistinctSuperSaiyanBodyFrames = changedBodyFrames,
            NewClips = 0, NewImages = 0, NewAudio = 0, OldNativeFramesRenderedAgain = 0,
            PublicGameplayInputs = 0, RetainedAssistedComponent = true, OriginalCpuExecuted = false, CampaignComplete = false };
    }
}
