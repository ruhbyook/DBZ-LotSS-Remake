using System.Buffers.Binary;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

internal static partial class PcOrdinaryBarrageBindingChecks
{
    internal static object RunModernIndexed(PcContent content, byte[] rom, string configuration, string outputDirectory)
    {
        using var document = JsonDocument.Parse(File.ReadAllBytes(configuration));
        var config = document.RootElement;
        var contentPath = ModernPin(config.GetProperty("Content"));
        var manifestPath = ModernPin(config.GetProperty("PaletteManifest"));
        var inputsPath = ModernPin(config.GetProperty("ConversionInputs"));
        using (var receipt = JsonDocument.Parse(File.ReadAllBytes(manifestPath)))
            if (receipt.RootElement.GetProperty("InputsSha256").GetString() != ModernFileSha(inputsPath))
                throw new InvalidDataException("The conversion request manifest differs from its qualified receipt.");
        using (var archive = ZipFile.OpenRead(contentPath))
        using (var input = archive.GetEntry("game.json")!.Open())
            if (Convert.ToHexString(SHA256.HashData(input)) != content.Identity)
                throw new InvalidDataException("The qualification content differs from the pinned archive.");
        if (Sha(rom) != "F5226E5174E8EEE85FF4700A99BE8E35759F41419C97295C73DD33B3CD16010C")
            throw new InvalidDataException("The independent cartridge formula input differs from its pin.");
        var bank = content.Data.BattleArtwork!.Skills!;
        var selectedTracks = bank.Tracks.Where(track => track.Scene == PcOrdinaryBarrageContext.Scene && track.Action == 7 ||
            track.Scene == PcSyougekihaContext.Scene && track.Action == 1).ToArray();
        if (selectedTracks.Length != 185) throw new InvalidDataException("The raw7/raw1 selector domain differs from its qualified185 keys.");
        foreach (var track in selectedTracks)
        {
            var actor = track.Action == 7 ? 61 : PcSyougekihaContext.Palette(track.Context) == 0 ? 57 : 80;
            var target = track.Action == 7 ? 38 : 56;
            if (bank.PaletteAnimations?.HasClip(track.Clip) != true ||
                bank.Find(actor, track.Action, false, track.Air, track.Flags, track.Result, track.Context, track.Scene, target) != track.Clip)
                throw new InvalidDataException("A registered raw7/raw1 selector lost its exact indexed clip.");
        }
        var specs = config.GetProperty("Cases").EnumerateArray().ToArray();
        var names = specs.Select(spec => spec.GetProperty("Name").GetString()!).ToArray();
        if (names.Length == 0 || names.Distinct(StringComparer.Ordinal).Count() != names.Length ||
            names.Any(name => name.Length == 0 || name.Any(character => !(char.IsAsciiLetterOrDigit(character) || character == '-'))))
            throw new InvalidDataException("Each qualification case requires a unique file-safe name.");
        if (Directory.Exists(outputDirectory) || File.Exists(outputDirectory))
            throw new IOException("Preserve previous native qualification output.");
        var cases = specs.Select(spec => ModernRead(content, spec, contentPath, manifestPath, inputsPath)).ToArray();
        Directory.CreateDirectory(outputDirectory);
        var rows = new List<object>();
        var options = new JsonSerializerOptions { WriteIndented = true };
        foreach (var item in cases)
        {
            var native = ModernNative(content, rom, item);
            var nativePath = Path.Combine(outputDirectory, item.Name + ".native.json");
            File.WriteAllText(nativePath, JsonSerializer.Serialize(native, options));
            var palettes = ModernPaletteTables(content, rom, item);
            var palettePath = Path.Combine(outputDirectory, item.Name + ".palettes.json");
            File.WriteAllText(palettePath, JsonSerializer.Serialize(palettes, options));
            var geometry = ModernGeometry(content, item);
            var geometryPath = Path.Combine(outputDirectory, item.Name + ".geometry.json");
            File.WriteAllText(geometryPath, JsonSerializer.Serialize(geometry, options));
            rows.Add(new { item.Name, item.Actor, item.Target, item.Action, item.Hits, item.Rank, item.Modifier,
                item.Clip, item.Clock4F, item.Clock51, item.ClockOnlyProjection, item.SourceProfileOnly,
                NativeProof = new { Path = Path.GetFullPath(nativePath), Sha256 = ModernFileSha(nativePath) },
                PaletteProof = new { Path = Path.GetFullPath(palettePath), Sha256 = ModernFileSha(palettePath) },
                GeometryProof = new { Path = Path.GetFullPath(geometryPath), Sha256 = ModernFileSha(geometryPath) } });
            Console.WriteLine("Qualified indexed native skill " + item.Name);
        }
        return new { Passed = true, Cases = rows, ContentSha256 = ModernFileSha(contentPath),
            PaletteManifestSha256 = ModernFileSha(manifestPath), ConfigurationSha256 = ModernFileSha(configuration),
            RegisteredSelectorsVerified = selectedTracks.Length, UniqueReferencedIndexedClips = selectedTracks.Select(track => track.Clip).Distinct().Count(),
            RetainedAssistedComponents = true, OriginalCpuExecuted = false, SourceVmExecuted = false,
            PublicGameplayInputs = 0, NewSourceFilms = 0, NewPcmRenders = 0, CampaignComplete = false };
    }

    private sealed record ModernIndexedInput(string Name, string PacketPath, string SourcePath, string ContentPath,
        string ManifestPath, string InputsPath, string PacketSha, string SourceSha, JsonElement Row,
        int Actor, int Target, int Action, int Hits, int Rank, int Modifier, int Context, int Result, int Clip,
        int Clock4F, int Clock51, byte PlayerPulse, byte EnemyPulse, int Arena, bool ClockOnlyProjection, bool SourceProfileOnly);

    private static ModernIndexedInput ModernRead(PcContent content, JsonElement spec, string contentPath, string manifestPath, string inputsPath)
    {
        var packetPath = ModernPin(spec.GetProperty("NativeContext"));
        var sourcePath = ModernPin(spec.GetProperty("SourceProof"));
        var packetSha = ModernFileSha(packetPath);
        var sourceSha = ModernFileSha(sourcePath);
        using var packetDocument = JsonDocument.Parse(File.ReadAllBytes(packetPath));
        using var sourceDocument = JsonDocument.Parse(File.ReadAllBytes(sourcePath));
        var packet = packetDocument.RootElement;
        var proof = sourceDocument.RootElement;
        var row = proof.GetProperty("Cases")[spec.GetProperty("SourceCaseIndex").GetInt32()];
        var actor = row.GetProperty("Actor").GetInt32();
        var target = row.GetProperty("Target").GetInt32();
        var action = row.GetProperty("Action").GetInt32();
        var map = row.GetProperty("Map").GetInt32();
        var clockProjection = spec.GetProperty("ClockOnlyProjection").GetBoolean();
        var sourceProfile = spec.GetProperty("SourceProfileOnly").GetBoolean();
        if (!(action == 7 && actor == 61 && target == 38 && map == 22 ||
              action == 1 && actor is 57 or 80 or 59 && target == 56 && map == 24) ||
            row.GetProperty("Air").GetBoolean() || row.GetProperty("Flags").GetInt32() != 1 ||
            !proof.GetProperty("Passed").GetBoolean() || proof.GetProperty("OriginalCpuExecuted").GetBoolean() ||
            proof.GetProperty("NativeLibraryCalls").GetInt32() != 0 ||
            proof.GetProperty("NativeContextSha256").GetString() != packetSha ||
            proof.GetProperty("ReferenceSha256").GetString() != "F5226E5174E8EEE85FF4700A99BE8E35759F41419C97295C73DD33B3CD16010C" ||
            proof.GetProperty("SourceRecipe").GetString() != "ordinary-selected-phase2-after-header-1" ||
            !proof.GetProperty("EffectEntryAfterHeader").GetBoolean())
            throw new InvalidDataException("The modern qualification case differs from its explicit actual-body source scope.");
        foreach (var property in new[] { "NativeCheckpoint", "AfterCheckpoint" })
            if (ModernFileSha(packet.GetProperty(property).GetString()!) != packet.GetProperty(property + "Sha256").GetString())
                throw new InvalidDataException("The original public cast checkpoint changed.");
        var captured = PcSession.Restore(content, File.ReadAllText(packet.GetProperty("NativeCheckpoint").GetString()!));
        var originalClock4F = unchecked((ushort)captured.State.Ticks);
        var originalClock51 = captured.FrameCounter;
        var clock4F = row.GetProperty("SourceClock4F").GetInt32();
        var clock51 = row.GetProperty("SourceClock51").GetInt32();
        var expectedClock4F = (int)originalClock4F;
        var expectedClock51 = (int)originalClock51;
        if (clockProjection)
        {
            expectedClock4F = (originalClock4F + 1) & 65535;
            if (proof.TryGetProperty("TimingProjection", out var timing))
            {
                if (timing.GetProperty("OriginalClock4F").GetInt32() != originalClock4F ||
                    timing.GetProperty("ProjectionClock4F").GetInt32() != expectedClock4F ||
                    timing.GetProperty("HeldClock51").GetInt32() != originalClock51 ||
                    timing.GetProperty("NativePacketModified").GetBoolean() || timing.GetProperty("ExtraNativeClockTicks").GetInt32() != 0)
                    throw new InvalidDataException("The independently observed odd cue projection changed its source input.");
            }
            else
            {
                expectedClock51 = (originalClock51 + 1) & 65535;
                if (!proof.GetProperty("ClockOnlyProjection").GetBoolean() ||
                    proof.GetProperty("PresentationClockTicksAdded").GetInt32() != 1 ||
                    proof.GetProperty("HeaderClockTicksAdded").GetInt32() != 0)
                    throw new InvalidDataException("The public entry-clock projection lost its exact timing scope.");
            }
        }
        if (clock4F != expectedClock4F || clock51 != expectedClock51)
            throw new InvalidDataException("The source clock projection does not match the declared entry boundary.");
        var hits = row.GetProperty("Hits").GetInt32();
        var rank = row.GetProperty("Rank").GetInt32();
        var modifier = row.GetProperty("Modifier").GetInt32();
        if (!sourceProfile)
            foreach (var name in new[] { "Hits", "Rank", "Modifier", "RawDamage", "Latch", "Staged" })
                if (row.GetProperty(name).GetInt32() != packet.GetProperty("ActualLocalResult").GetProperty(name).GetInt32())
                    throw new InvalidDataException("The source case differs from the observed public result " + name);
        var palette = content.Data.BattleArtwork!.Motion!.Visuals!.PaletteStyles[actor];
        var context = action == 1 ? PcSyougekihaContext.Create(hits, rank, modifier, palette, clock4F & 1)
            : PcOrdinaryBarrageContext.Create(hits, rank, modifier, palette);
        var result = action == 1 ? PcSyougekihaContext.Result(hits, rank) : PcOrdinaryBarrageContext.Result(hits, rank);
        var scene = action == 1 ? PcSyougekihaContext.Scene : PcOrdinaryBarrageContext.Scene;
        var bank = content.Data.BattleArtwork.Skills!;
        var clip = bank.Find(actor, action, false, false, 1, result, context, scene, target)
            ?? throw new InvalidDataException("The actual class/result has no registered native skill clip.");
        if (bank.PaletteAnimations?.HasClip(clip) != true)
            throw new InvalidDataException("The actual class/result has no qualified indexed palette plan.");
        var trace = packet.GetProperty("ActualTrace");
        var players = JsonSerializer.Deserialize<DbzLotss.RemakeCore.Battle.BattleRecord[]>(trace.GetProperty("PlayerRecordsJson").GetString()!)!;
        var enemies = JsonSerializer.Deserialize<DbzLotss.RemakeCore.Battle.BattleRecord[]>(trace.GetProperty("EnemyRecordsJson").GetString()!)!;
        var actorRecord = players[trace.GetProperty("Actor").GetInt32()];
        var targetRecord = enemies[trace.GetProperty("Target").GetInt32()];
        var previousKaioken = captured.State.Party.Any(fighter => fighter.Kaioken is { PreviousActive: true });
        var playerPulse = PcActorPalettePulse.Kind(actorRecord.SlotFlags,
            DbzLotss.RemakeCore.Battle.Power.CardBattlePower.GetOriginalCardAttribute(actorRecord.CardId), previousKaioken);
        var enemyPulse = PcActorPalettePulse.Kind(targetRecord.SlotFlags,
            DbzLotss.RemakeCore.Battle.Power.CardBattlePower.GetOriginalCardAttribute(targetRecord.CardId), previousKaioken);
        if (proof.GetProperty("NormalizedContext").GetProperty("SourcePreviousKaioken").GetBoolean() != previousKaioken)
            throw new InvalidDataException("The source prior-boost context differs from the immutable native checkpoint.");
        if (action == 1 && (playerPulse | enemyPulse) != 0)
            throw new InvalidDataException("The retained Syougekiha class has no body-pulse qualification.");
        return new(spec.GetProperty("Name").GetString()!, packetPath, sourcePath, contentPath, manifestPath, inputsPath,
            packetSha, sourceSha, row.Clone(), actor, target, action, hits, rank, modifier,
            context, result, clip, clock4F, clock51, playerPulse, enemyPulse,
            row.GetProperty("BackgroundIndex").GetInt32(), clockProjection, sourceProfile);
    }

    private static object ModernNative(PcContent content, byte[] rom, ModernIndexedInput item)
    {
        var checks = 0;
        var bodies = 0;
        var offsets = 0;
        var paletteWords = 0;
        void Check(bool yes, string why) { checks++; if (!yes) throw new InvalidDataException(item.Name + ": " + why); }
        var art = content.Data.BattleArtwork!;
        var bank = art.Skills!;
        var clip = bank.Clips[item.Clip];
        var palettes = bank.PaletteAnimations!;
        var row = item.Row;
        var hashes = row.GetProperty("FrameHashes").Deserialize<string[]>()!;
        var motions = row.GetProperty("MotionFields").Deserialize<PcMotionFrame[]>()!;
        var sounds = row.GetProperty("Sounds").Deserialize<PcMotionCue[]>()!;
        var draws = row.GetProperty("DrawComponents").EnumerateArray().ToArray();
        var source = new OriginalEffectData(rom);
        Check(hashes.Length == clip.Motion.Frames.Length && motions.Length == hashes.Length && draws.Length == hashes.Length &&
              clip.Motion.Cues.SequenceEqual(sounds), "Exact finite source length and ordered cue clock.");
        var phases = palettes.Clips.Single(value => value.Clip == item.Clip).Phases.Select(value => value.Phase).Order().ToArray();
        Check(phases.SequenceEqual(PcSkillPaletteData.RequiredPhases(bank, item.Clip)) && phases.Contains(item.Clock4F & 7),
            "The source entry is in the exact registered cue-parity geometry domain.");
        var rawBase = Convert.FromBase64String(draws[0].GetProperty("Components").GetProperty("PaletteState").GetProperty("BasePalettes").GetString()!);
        Check(rawBase.Length == 64, "Both source body base palettes are retained.");
        byte[] columns = [255, 255];
        var visible = new int[2];
        for (var frame = 0; frame < hashes.Length; frame++)
        {
            var draw = draws[frame];
            var components = draw.GetProperty("Components");
            var view = palettes.Frame(item.Clip, item.Clock51 & 255, frame, item.Clock4F & 7);
            var motion = view.Motion;
            var visual = clip.Visuals.Frames[frame];
            var effective = view.Frame.Body is { } bodyVisibility
                ? visual with { LeftColumns = bodyVisibility.LeftColumns, RightColumns = bodyVisibility.RightColumns } : visual;
            var sourceLayers = item.Action == 1 ? motions[frame].Layers : draw.GetProperty("ActiveLayers").GetInt32();
            Check(motion == motions[frame] && motion.Layers == sourceLayers &&
                  draw.GetProperty("SourceClock4F").GetInt32() == ((item.Clock4F + frame) & 65535) &&
                  draw.GetProperty("SourceClock51").GetInt32() == ((item.Clock51 + frame) & 65535),
                "Source motion, active planes and both drawing clocks at " + frame);
            var state = components.GetProperty("PaletteState");
            var working = Convert.FromBase64String(state.GetProperty("WorkingPalettes").GetString()!);
            var cgram = Convert.FromBase64String(state.GetProperty("Cgram").GetString()!);
            Check(Convert.FromBase64String(state.GetProperty("BasePalettes").GetString()!).SequenceEqual(rawBase) &&
                  working.Length == 64 && cgram.Length == 512 && working.AsSpan().SequenceEqual(cgram.AsSpan(0x120, 64)) &&
                  (state.GetProperty("PlayerControl").GetInt32() & 127) == item.PlayerPulse &&
                  (state.GetProperty("EnemyControl").GetInt32() & 127) == item.EnemyPulse,
                "Source base, working and uploaded body palettes retain actual pulse roles.");
            for (var side = 0; side < 2; side++)
            for (var color = 0; color < 16; color++)
            {
                var at = side * 32 + color * 2;
                var baseColor = BinaryPrimitives.ReadUInt16LittleEndian(rawBase.AsSpan(at, 2));
                Check(baseColor < 0x8000 && BinaryPrimitives.ReadUInt16LittleEndian(working.AsSpan(at, 2)) ==
                      PcActorPalettePulse.Color(baseColor, side == 0 ? item.PlayerPulse : item.EnemyPulse, item.Clock4F & 7, frame),
                    "Independent source body word equals the qualified native RGB555 operation.");
                paletteWords++;
            }
            for (var side = 0; side < 2; side++)
            {
                var lane = side * 2;
                var identity = side == 0 ? item.Actor : item.Target;
                var span = components.GetProperty("ActorSpans").EnumerateArray().Single(value => value.GetProperty("Lane").GetInt32() == lane);
                var pose = span.GetProperty("Pose").GetInt32();
                var flags = span.GetProperty("Flags").GetInt32() ^ (span.GetProperty("MirrorState").GetInt32() == 25 ? 64 : 0);
                var hidden = span.GetProperty("Hidden").GetBoolean();
                Check(span.GetProperty("Identity").GetInt32() == identity &&
                      (side == 0 ? motion.LeftPose : motion.RightPose) == pose &&
                      (side == 0 ? motion.LeftFlags : motion.RightFlags) == flags &&
                      (hidden || span.GetProperty("DistanceIndex").GetInt32() == art.Poses!.Families[identity]),
                    "Exact source body identity, pose, mirror and family.");
                if (span.GetProperty("UploadedBytes").ValueKind != JsonValueKind.Null)
                {
                    var maskElement = span.GetProperty("Mask");
                    var mask = maskElement.ValueKind == JsonValueKind.Null ? 65535 : maskElement.GetInt32();
                    Check((mask & 255) == (mask >> 8), "The source body mask is exactly byte-repeated.");
                    columns[side] = (byte)mask;
                }
                Check((side == 0 ? effective.LeftColumns : effective.RightColumns) == (hidden ? 0 : columns[side]),
                    "The phase-specific body columns equal source visibility at " + frame + "/" + side);
                Check(art.Poses!.Offset(identity, pose, (flags & 64) != 0) == Offset(source, identity, pose, (flags & 64) != 0),
                    "Independent source pose offset.");
                offsets++;
                var expectedBody = components.GetProperty("BodyOnly").EnumerateArray().Single(value => value.GetProperty("Lane").GetInt32() == lane);
                var pixels = Body(content, motion, effective, identity, side);
                var pulse = side == 0 ? item.PlayerPulse : item.EnemyPulse;
                var bright = PcActorPalettePulse.IsBright(item.Clock4F & 7, frame);
                for (var at = 0; at < pixels.Length; at += 4)
                    if (pixels[at + 3] != 0) PcActorPalettePulse.CopyPixel(pixels.AsSpan(at, 4), pixels.AsSpan(at, 4), pulse, bright);
                Check(Sha(pixels) == expectedBody.GetProperty("Sha256").GetString(), "Isolated source body RGBA at " + frame + "/" + identity);
                bodies++;
                if (expectedBody.GetProperty("OpaquePixels").GetInt32() > 0) visible[side]++;
            }
            void Effects(PcEffectSprite[] sprites, string side)
            {
                var pixels = new byte[256 * 128 * 4];
                PcBattleRenderer.RenderEffects(content, sprites, pixels, null, view);
                Clip(pixels);
                Check(Sha(pixels) == components.GetProperty(side + "Effects").GetProperty("Sha256").GetString(), "Exact nonbody " + side + " effects.");
            }
            Effects(view.Frame.Front, "Front");
            Effects(view.Frame.Back, "Back");
            var background = new byte[256 * 128 * 4];
            var depth = new byte[256 * 128];
            PcBattleRenderer.RenderBackdrop(content, item.Arena, motion with { Layers = visual.TerrainMask }, background, depth, view.Frame.Background.Fill);
            for (var at = 0; at < depth.Length; at++) if (depth[at] == 0) background.AsSpan(at * 4, 4).Clear();
            if (view.Frame.Background.Image is { } overlay) PcBattleRenderer.RenderImpact(content, overlay, background, depth, view);
            Clip(background);
            Check(Sha(background) == components.GetProperty("BackgroundOnlySha256").GetString(), "Exact live venue and indexed dynamic background.");
            var pixelsFull = PcResolvedSkillRenderer.Render(content, clip, frame, item.Actor, item.Target, item.Arena,
                true, item.PlayerPulse, item.EnemyPulse, item.Clock4F & 7, view);
            Check(Sha(pixelsFull) == hashes[frame], "Complete native source RGBA at " + frame);
        }
        Check(visible.All(value => value > 0), "Both source bodies are visible in independently compared pictures.");
        Check(ModernFileSha(item.PacketPath) == item.PacketSha && ModernFileSha(item.SourcePath) == item.SourceSha,
            "Immutable actual packet and independent source report.");
        return new { Passed = true, Checks = checks, item.Actor, item.Target, item.Action, NativeClip = item.Clip,
            item.Context, item.Result, ContentSha256 = ModernFileSha(item.ContentPath), NativeContextSha256 = item.PacketSha,
            SourceProofSha256 = item.SourceSha, StrictNativeSourceFrames = hashes.Length, ActualSourceFrames = hashes.Length,
            IsolatedBodyRgbaComparisons = bodies, SourcePoseOffsetComparisons = offsets, RawPaletteColourComparisons = paletteWords,
            PlayerPalettePulse = item.PlayerPulse, EnemyPalettePulse = item.EnemyPulse,
            PalettePhase = item.Clock4F & 7, EffectPalettePhase = item.Clock51 & 255,
            SourceClock4F = item.Clock4F, SourceClock51 = item.Clock51, item.ClockOnlyProjection, item.SourceProfileOnly,
            RetainedAssistedComponent = true, PublicGameplayInputs = 0, OriginalCpuExecuted = false, CampaignComplete = false };
    }

    private static string ModernPin(JsonElement pin)
    {
        var path = pin.GetProperty("Path").GetString()!;
        if (!ModernFileSha(path).Equals(pin.GetProperty("Sha256").GetString(), StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("A modern qualification input changed " + path);
        return path;
    }

    private static string ModernFileSha(string path)
    {
        using var input = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(input));
    }
}
