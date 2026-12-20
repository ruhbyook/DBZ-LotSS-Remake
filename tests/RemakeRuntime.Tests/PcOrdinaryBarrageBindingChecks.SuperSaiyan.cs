using System.Buffers.Binary;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

internal static partial class PcOrdinaryBarrageBindingChecks
{
    internal static object RunSuperSaiyanBarrage(PcContent content, byte[] rom, string nativeContext,
        string sourceProof, string currentContent)
    {
        var checks = 0;
        var bodies = 0;
        var offsets = 0;
        var paletteWords = 0;
        void Check(bool condition, string message)
        {
            checks++;
            if (!condition) throw new InvalidDataException(message);
        }
        var packetBytes = File.ReadAllBytes(nativeContext);
        var proofBytes = File.ReadAllBytes(sourceProof);
        var packetSha = Sha(packetBytes);
        var proofSha = Sha(proofBytes);
        var charged = packetSha == "D344DBAC4B3937709DFCF3136B463012B8A757AC8960E96C80F481931F64C8AD";
        Check(charged || packetSha == "F18B689DCED72E378FB618EC3268F89D31DA32AB4ACC849CCDE3A419E1D6D668",
            "Exact observed normal or actually held Kami6 Super Saiyan raw3 fixture.");
        Check(proofSha == (charged ? "15C4BBF7800038F0AAE2CA85947ED17111F45D773340118D3420940DAD89A58D" :
            "264318FF5FCF0AA13DF69F2243578C7481103992DAA924C45F0F4542199E8485"), "Exact independently completed actual source movie.");
        using var packetDocument = JsonDocument.Parse(packetBytes);
        using var proofDocument = JsonDocument.Parse(proofBytes);
        var input = packetDocument.RootElement;
        var proof = proofDocument.RootElement;
        string contentSha;
        using (var stream = File.OpenRead(currentContent)) contentSha = Convert.ToHexString(SHA256.HashData(stream));
        using (var archive = ZipFile.OpenRead(currentContent))
        using (var stream = archive.GetEntry("game.json")!.Open())
            Check(Convert.ToHexString(SHA256.HashData(stream)) == content.Identity, "Loaded content is the exact unchanged current archive.");
        Check(Sha(rom) == "F5226E5174E8EEE85FF4700A99BE8E35759F41419C97295C73DD33B3CD16010C" &&
              input.GetProperty("ContentIdentity").GetString() == "A2EDE100A079B88D6905950C597A8DD8B824014617A048EB4C8A8EBDE901B4E1" &&
              input.GetProperty("Actor").GetInt32() == 59 && input.GetProperty("Action").GetInt32() == 3 &&
              input.GetProperty("SelectedEnemyIdentity").GetInt32() == 56 && input.GetProperty("PlayerIndex").GetInt32() == 0 &&
              input.GetProperty("SelectedEnemyIndex").GetInt32() == 0 && input.GetProperty("Map").GetInt32() == 24 &&
              input.GetProperty("MapFlags").GetInt32() == 1 && input.GetProperty("Encounter").GetInt32() == 86 &&
              !input.GetProperty("Air").GetBoolean() && input.GetProperty("Terrain").GetInt32() == 0 &&
              input.GetProperty("BackgroundIndex").GetInt32() == 0 && input.GetProperty("SourceSelectionFinish").GetBoolean() &&
              input.GetProperty("SourcePlayerPalettePulse").GetInt32() == (charged ? 3 : 0) && input.GetProperty("SourceEnemyPalettePulse").GetInt32() == 0,
            "The actual Super Saiyan59 chosen Barrage retains its observed palette kind and final-Frieza ground venue.");
        Check(proof.GetProperty("Passed").GetBoolean() && proof.GetProperty("SourceCases").GetInt32() == 1 &&
              proof.GetProperty("DeterministicRepeats").GetInt32() == 1 &&
              proof.GetProperty("NativeContextSha256").GetString() == packetSha &&
              proof.GetProperty("ReferenceSha256").GetString() == Sha(rom) &&
              proof.GetProperty("NativeLibraryCalls").GetInt32() == 0 && !proof.GetProperty("OriginalCpuExecuted").GetBoolean(),
            "The exact actual profile has one independent complete source movie and deterministic repeat.");
        var beforePath = input.GetProperty("NativeCheckpoint").GetString()!;
        var afterPath = input.GetProperty("AfterCheckpoint").GetString()!;
        var beforeBytes = File.ReadAllBytes(beforePath);
        var afterBytes = File.ReadAllBytes(afterPath);
        Check(Sha(beforeBytes) == input.GetProperty("NativeCheckpointSha256").GetString() &&
              Sha(afterBytes) == input.GetProperty("AfterCheckpointSha256").GetString(), "Immutable real public before/after cast inputs.");
        var actual = input.GetProperty("ActualLocalResult");
        var row = proof.GetProperty("Cases").EnumerateArray().Single();
        var hits = actual.GetProperty("Hits").GetInt32();
        var rank = actual.GetProperty("Rank").GetInt32();
        var modifier = actual.GetProperty("Modifier").GetInt32();
        Check(hits == 2 && rank == (charged ? 3 : 2) && modifier == 4 && actual.GetProperty("RawDamage").GetInt32() == (charged ? 257 : 171) &&
              actual.GetProperty("Latch").GetInt32() == 111 && actual.GetProperty("Staged").GetInt32() == 0,
            "The immutable actual strong Barrage profile is retained without clamping or synthetic replacement.");
        foreach (var field in new[] { "Hits", "Rank", "Modifier", "RawDamage", "Latch", "Staged" })
            Check(row.GetProperty(field).GetInt32() == actual.GetProperty(field).GetInt32(), "The movie retains actual local result " + field);
        var art = content.Data.BattleArtwork!;
        var palette = art.Motion!.Visuals!.PaletteStyles[59];
        var baseContext = PcOrdinaryBarrageContext.Create(hits, rank, modifier, palette);
        var context = baseContext;
        var result = PcOrdinaryBarrageContext.Result(hits, rank);
        var bank = art.Skills!;
        var selected = bank.Find(59, 3, false, false, 1, result, context, PcOrdinaryBarrageContext.Scene, 56);
        Check(palette == 0 && PcOrdinaryBarrageContext.Bodies(content.Data, 59, 56, 3) && selected is not null,
            "The existing P0 raw3 selector has a legitimate default body-class candidate.");
        var clipIndex = selected!.Value;
        var clip = bank.Clips[clipIndex];
        var paletteData = bank.PaletteAnimations ?? throw new InvalidDataException("Indexed source palettes are missing.");
        Check(paletteData.HasClip(clipIndex), "The resolved actual clip has a source-indexed palette plan.");
        var hashes = row.GetProperty("FrameHashes").Deserialize<string[]>()!;
        var motions = row.GetProperty("MotionFields").Deserialize<PcMotionFrame[]>()!;
        var sounds = row.GetProperty("Sounds").Deserialize<PcMotionCue[]>()!;
        var draws = row.GetProperty("DrawComponents").EnumerateArray().ToArray();
        Check(clip.Motion.Frames.Length == hashes.Length &&
              clip.Motion.Cues.SequenceEqual(sounds) && draws.Length == hashes.Length,
            "The actual profile retains the established finite movie length and exact source cue clock.");
        var original = new OriginalEffectData(rom);
        var playerPulse = (byte)(charged ? 3 : 0);
        const byte enemyPulse = 0;
        var phase = input.GetProperty("SourceClock4F").GetInt32() & 7;
        Check(phase == 2 && !input.GetProperty("SourcePreviousKaioken").GetBoolean(), "Observed elapsed4F supplies the exact charged palette phase.");
        var paletteClip = paletteData.Clips.Single(value => value.Clip == clipIndex);
        Check(paletteClip.Phases.Length == 8 && paletteClip.Phases.Select(value => value.Phase).Order().SequenceEqual(Enumerable.Range(0, 8)) &&
              paletteClip.Phases.All(value => value.Motion.Length == hashes.Length && value.Frames.Length == hashes.Length),
            "The indexed source plan retains all eight distinct elapsed4F geometry phases.");
        var rawBase = Convert.FromBase64String(draws[0].GetProperty("Components").GetProperty("PaletteState").GetProperty("BasePalettes").GetString()!);
        Check(rawBase.Length == 64, "Both actual source body base palettes are retained.");
        Check(original.ReadWord(0x05FBDE + 2) == 0x017F && original.ReadWord(0x05FBEE + 2) == 0x7FFF,
            "Primary tier31 sources retain the genuine ordinary orange and Favorite6 white words.");
        Check(original.ReadByte(0x0D823B) == 0 && original.ReadByte(0x05DEB2) == 0x10,
            "Primary actor59 class0 uses the ordinary tier10hex profile replacing palette31 before firing.");
        Check(input.GetProperty("SelectedActorRecord").GetProperty("FavoriteCardStyle").GetInt32() == 6 &&
              art.Poses!.Families[59] == original.ReadByte(0x1ECB09 + 59 * 4) && art.Poses.Families[59] == 0 &&
              art.Poses.Families[56] == original.ReadByte(0x1ECB09 + 56 * 4), "The actual body follows source family0 with Favorite6.");
        var paletteCopies = row.GetProperty("PaletteCopies").EnumerateArray().ToArray();
        var favoriteCopies = 0;
        foreach (var tick in paletteCopies)
        foreach (var copy in tick.GetProperty("Copies").EnumerateArray())
        {
            if (copy.GetProperty("Handler").GetInt32() != 0xFBBA) continue;
            Check(copy.GetProperty("Tier").GetInt32() == 31 && copy.GetProperty("Lane").GetInt32() == 1 &&
                  (copy.GetProperty("Source").GetInt32() & 0x7FFFFF) == 0x05FBEE &&
                  copy.GetProperty("Destination").GetInt32() == 0x240 && copy.GetProperty("Length").GetInt32() == 64 &&
                  (tick.GetProperty("ActiveLayers").GetInt32() & 2) == 0,
                "Actual Favorite6 palette31 copy executes while its BG2 plane is disabled.");
            favoriteCopies++;
        }
        Check(favoriteCopies > 0, "The actual source reaches and observes the Favorite6 consumer.");
        var visibleBg2Frames = 0;
        byte[] columns = [255, 255];
        var visibleBodies = new int[2];
        var command22 = row.GetProperty("SourceCommandSites").EnumerateArray().Count(command => command.GetProperty("Command").GetInt32() == 0x22);
        Check(command22 == 0, "Neither actual profile executes an additional command22 cue-parity consumer.");
        for (var frame = 0; frame < hashes.Length; frame++)
        {
            var draw = draws[frame];
            var components = draw.GetProperty("Components");
            var tiers = draw.GetProperty("RememberedPaletteTiers");
            var layers = draw.GetProperty("ActiveLayers").GetInt32();
            var visual = clip.Visuals.Frames[frame];
            var paletteView = paletteData.Frame(clipIndex, input.GetProperty("SourceClock51").GetInt32() & 255, frame, phase);
            var motion = paletteView.Motion;
            Check(motion == motions[frame], "The selected actual elapsed4F motion equals its immutable source frame at " + frame);
            var effectiveVisual = visual;
            var state = components.GetProperty("PaletteState");
            var working = Convert.FromBase64String(state.GetProperty("WorkingPalettes").GetString()!);
            var cgram = Convert.FromBase64String(state.GetProperty("Cgram").GetString()!);
            Check(Convert.FromBase64String(state.GetProperty("BasePalettes").GetString()!).SequenceEqual(rawBase) &&
                  working.Length == 64 && cgram.Length == 512 && working.AsSpan().SequenceEqual(cgram.AsSpan(0x120, 64)) &&
                  state.GetProperty("Clock4F").GetInt32() == ((input.GetProperty("SourceClock4F").GetInt32() + frame) & 65535) &&
                  (state.GetProperty("PlayerControl").GetInt32() & 127) == playerPulse &&
                  (state.GetProperty("EnemyControl").GetInt32() & 127) == enemyPulse,
                "Raw source base/working/uploaded body palettes retain the actual phase and C1C8 controls.");
            for (var side = 0; side < 2; side++)
            for (var color = 0; color < 16; color++)
            {
                var at = side * 32 + color * 2;
                var baseColor = BinaryPrimitives.ReadUInt16LittleEndian(rawBase.AsSpan(at, 2));
                Check(baseColor < 0x8000 && BinaryPrimitives.ReadUInt16LittleEndian(working.AsSpan(at, 2)) ==
                      PcActorPalettePulse.Color(baseColor, side == 0 ? playerPulse : enemyPulse, phase, frame),
                    "Independent source palette word equals the already qualified native RGB555 operation.");
                paletteWords++;
            }
            if ((layers & 2) != 0)
            {
                Check(tiers[1].GetInt32() != 31, "Palette31 was replaced before BG2 becomes visible at frame " + frame);
                visibleBg2Frames++;
            }
            Check(motion.Layers == layers && draw.GetProperty("SourceClock4F").GetInt32() ==
                  ((input.GetProperty("SourceClock4F").GetInt32() + frame) & 65535) &&
                  draw.GetProperty("SourceClock51").GetInt32() == ((input.GetProperty("SourceClock51").GetInt32() + frame) & 65535),
                "Every picture retains both actual source counters and active plane mask.");
            for (var side = 0; side < 2; side++)
            {
                var lane = side * 2;
                var id = side == 0 ? 59 : 56;
                var span = components.GetProperty("ActorSpans").EnumerateArray().Single(value => value.GetProperty("Lane").GetInt32() == lane);
                var pose = span.GetProperty("Pose").GetInt32();
                var flags = span.GetProperty("Flags").GetInt32() ^ (span.GetProperty("MirrorState").GetInt32() == 25 ? 64 : 0);
                var hidden = span.GetProperty("Hidden").GetBoolean();
                Check(span.GetProperty("Fade").GetInt32() == 0,
                    "Selected-skill phase2 retains both actors after the completed header fade at " + frame + "/" + side);
                Check(span.GetProperty("Identity").GetInt32() == id &&
                      (side == 0 ? motion.LeftPose : motion.RightPose) == pose &&
                      (side == 0 ? motion.LeftFlags : motion.RightFlags) == flags &&
                      (hidden || span.GetProperty("DistanceIndex").GetInt32() == art.Poses!.Families[id]),
                    "Source identity, pose and family match the actual native body.");
                var maskElement = span.GetProperty("Mask");
                if (span.GetProperty("UploadedBytes").ValueKind != JsonValueKind.Null)
                {
                    var mask = maskElement.ValueKind == JsonValueKind.Null ? 65535 : maskElement.GetInt32();
                    Check((mask & 255) == (mask >> 8), "Source body column mask remains native-representable.");
                    columns[side] = (byte)mask;
                }
                // The resolved renderer consumes columns, body pixels and shadow
                // flags. Legacy Guarded booleans have no reader on this path.
                Check((side == 0 ? effectiveVisual.LeftColumns : effectiveVisual.RightColumns) == (hidden ? 0 : columns[side]),
                    "Exact source-derived observable body columns at " + frame + "/" + side);
                Check(art.Poses!.Offset(id, pose, (flags & 64) != 0) == Offset(original, id, pose, (flags & 64) != 0), "Independent source body pose offset.");
                offsets++;
                var body = components.GetProperty("BodyOnly").EnumerateArray().Single(value => value.GetProperty("Lane").GetInt32() == lane);
                var pixels = Body(content, motion, effectiveVisual, id, side);
                var kind = side == 0 ? playerPulse : enemyPulse;
                var bright = PcActorPalettePulse.IsBright(phase, frame);
                for (var at = 0; at < pixels.Length; at += 4)
                    if (pixels[at + 3] != 0) PcActorPalettePulse.CopyPixel(pixels.AsSpan(at, 4), pixels.AsSpan(at, 4), kind, bright);
                var actualBodySha = Sha(pixels);
                Check(actualBodySha == body.GetProperty("Sha256").GetString(),
                    "Isolated actual body mismatch at " + frame + "/" + id + ", native=" + actualBodySha + ", source=" + body.GetProperty("Sha256").GetString());
                bodies++;
                if (body.GetProperty("OpaquePixels").GetInt32() > 0) visibleBodies[side]++;
            }
            void Effects(PcEffectSprite[] sprites, string side)
            {
                var rgba = new byte[256 * 128 * 4];
                PcBattleRenderer.RenderEffects(content, sprites, rgba, null, paletteView); Clip(rgba);
                Check(Sha(rgba) == components.GetProperty(side + "Effects").GetProperty("Sha256").GetString(), "Exact existing nonbody " + side + " effects at " + frame);
            }
            Effects(paletteView.Frame.Front, "Front"); Effects(paletteView.Frame.Back, "Back");
            var background = new byte[256 * 128 * 4];
            var depth = new byte[256 * 128];
            PcBattleRenderer.RenderBackdrop(content, 0, motion with { Layers = visual.TerrainMask }, background, depth, paletteView.Frame.Background.Fill);
            for (var pixel = 0; pixel < depth.Length; pixel++) if (depth[pixel] == 0) background.AsSpan(pixel * 4, 4).Clear();
            if (paletteView.Frame.Background.Image is { } overlay) PcBattleRenderer.RenderImpact(content, overlay, background, depth, paletteView);
            Clip(background);
            var backgroundSha = Sha(background);
            Check(backgroundSha == components.GetProperty("BackgroundOnlySha256").GetString(),
                "Indexed P0 background mismatch at " + frame + ", layers=" + layers + ", tier1503=" + tiers[1].GetInt32() +
                ", native=" + backgroundSha + ", source=" + components.GetProperty("BackgroundOnlySha256").GetString());
            var renderedSha = Sha(PcResolvedSkillRenderer.Render(content, clip, frame, 59, 56, 0, true, playerPulse, enemyPulse, phase, paletteView));
            Check(renderedSha == hashes[frame], "Existing P0 full native frame mismatch at " + frame + ", native=" + renderedSha + ", source=" + hashes[frame]);
        }
        Check(visibleBodies.All(value => value > 0), "Both actual source bodies are visible and independently compared.");
        Check(Sha(File.ReadAllBytes(nativeContext)) == packetSha && Sha(File.ReadAllBytes(sourceProof)) == proofSha &&
              Sha(File.ReadAllBytes(beforePath)) == Sha(beforeBytes) && Sha(File.ReadAllBytes(afterPath)) == Sha(afterBytes),
            "All actual native and independent-source inputs remain byte-identical.");
        return new { Passed = true, Checks = checks, Actor = 59, Target = 56, Action = 3, NativeClip = clipIndex,
            Context = context, BaseContext = baseContext, Result = result, ContentIdentity = content.Identity, ContentSha256 = contentSha,
            NativeContextSha256 = packetSha, SourceProofSha256 = proofSha,
            StrictNativeSourceFrames = hashes.Length, IsolatedBodyRgbaComparisons = bodies, SourcePoseOffsetComparisons = offsets,
            RawHits = hits, RawRank = rank, Modifier = modifier, Favorite6PaletteCopies = favoriteCopies,
            Charged = charged, PlayerPalettePulse = playerPulse, EnemyPalettePulse = enemyPulse,
            PalettePhase = charged ? (int?)phase : null, RawPaletteColourComparisons = paletteWords,
            SourcePhase2FadeZero = true, UnusedGuardMetadataCompared = false,
            Command22Sites = command22, SourcePhaseMotionAndCuesEqual = true, GeometryClock4FPhase = phase,
            BaseMotionComparedToAllPhases = false,
            Favorite6PaletteCopyAlwaysHidden = true, Bg2FramesAfterTierReplacement = visibleBg2Frames,
            SourceClock4F = input.GetProperty("SourceClock4F").GetInt32(), SourceClock51 = input.GetProperty("SourceClock51").GetInt32(),
            IndexedPaletteImages = paletteData.Images.Length, IndexedPaletteClips = paletteData.Clips.Length,
            NewAudio = 0, OldMovieCatalogueRerendered = false, SourcePaletteClock51 = input.GetProperty("SourceClock51").GetInt32() & 255,
            PublicGameplayInputs = 0, OriginalCpuExecuted = false, RetainedAssistedComponent = true, CampaignComplete = false };
    }
}
