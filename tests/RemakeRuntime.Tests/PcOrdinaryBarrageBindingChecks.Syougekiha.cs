using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

internal static partial class PcOrdinaryBarrageBindingChecks
{
    internal static object RunSyougekiha(PcContent content, byte[] rom, string nativeContext,
        string sourceProof, string componentManifest)
        => VerifySyougekihaBodies(content, rom, nativeContext, sourceProof, componentManifest,
            "7757B7113E625BB5E33A9F6BFD529F9B1E897312595C77BC836339676FAE2A9C", 57, 0, 1, 260);

    internal static object RunSyougekihaVegeta(PcContent content, byte[] rom, string nativeContext,
        string sourceProof, string componentManifest)
        => VerifySyougekihaBodies(content, rom, nativeContext, sourceProof, componentManifest,
            "3BA7BDFB345140949DCBFFAB79424E801CA41D84CB8531AE6C2F2FAB3580389F", 80, 2, 2, 286);

    private static object VerifySyougekihaBodies(PcContent content, byte[] rom, string nativeContext,
        string sourceProof, string componentManifest, string contextSha, int actorIdentity,
        int selectedPlayerIndex, int actualRank, int actualFrameCount)
    {

        const string suffix = ".syougekiha-components.json";
        var checks = 0;
        var frames = 0;
        var bodies = 0;
        var offsets = 0;
        var rows = new List<object>();
        var actualClip = -1;
        var actualFrames = 0;

        void Check(bool condition, string message)
        {
            checks++;
            if (!condition) throw new InvalidDataException(message);
        }

        byte[] Read(string path, string expected)
        {
            var bytes = File.ReadAllBytes(path);
            Check(Sha(bytes) == expected, "Pinned Syougekiha input " + path);
            return bytes;
        }

        Check(Sha(rom) == "F5226E5174E8EEE85FF4700A99BE8E35759F41419C97295C73DD33B3CD16010C", "Read-only reference cartridge pin.");
        var contextBytes = Read(nativeContext, contextSha);
        var proofBytes = File.ReadAllBytes(sourceProof);
        var proofSha = Sha(proofBytes);
        var manifestBytes = File.ReadAllBytes(componentManifest);
        using var contextDocument = JsonDocument.Parse(contextBytes);
        using var proofDocument = JsonDocument.Parse(proofBytes);
        using var manifestDocument = JsonDocument.Parse(manifestBytes);
        var input = contextDocument.RootElement;
        var proof = proofDocument.RootElement;
        var export = manifestDocument.RootElement;
        Check(componentManifest.EndsWith(suffix, StringComparison.Ordinal), "Use the original component sidecar.");
        var archivePath = componentManifest[..^suffix.Length];
        string archiveSha;
        using (var stream = File.OpenRead(archivePath)) archiveSha = Convert.ToHexString(SHA256.HashData(stream));
        using (var archive = ZipFile.OpenRead(archivePath))
        using (var stream = archive.GetEntry("game.json")!.Open())
            Check(Convert.ToHexString(SHA256.HashData(stream)) == content.Identity, "Loaded native content is the exact unused component archive.");
        Check(export.GetProperty("Passed").GetBoolean() && export.GetProperty("ContentSha256").GetString() == archiveSha &&
              export.GetProperty("NativeContextSha256").GetString() == contextSha &&
              export.GetProperty("SourceProofSha256").GetString() == proofSha &&
              export.GetProperty("ActualTracksAdded").GetInt32() == 0 &&
              export.GetProperty("ExistingOwnerTracksUnchanged").GetBoolean() &&
              export.GetProperty("OldAnimationPayloadPreserved").GetBoolean() &&
              export.GetProperty("CompleteActorSpritesBaked").GetInt32() == 0 &&
              export.GetProperty("CompleteArenaImagesBaked").GetInt32() == 0,
            "Unused component conversion preserves existing owners and introduces no body or venue films.");
        Check(proof.GetProperty("Passed").GetBoolean() && proof.GetProperty("ReferenceSha256").GetString() == Sha(rom) &&
              proof.GetProperty("NativeContextSha256").GetString() == contextSha &&
              proof.GetProperty("NativeLibraryCalls").GetInt32() == 0 && !proof.GetProperty("OriginalCpuExecuted").GetBoolean(),
            "Independent source evidence has exact cartridge and actual native-input pins.");
        Check(input.GetProperty("Actor").GetInt32() == actorIdentity && input.GetProperty("SelectedEnemyIdentity").GetInt32() == 56 &&
              input.GetProperty("PlayerIndex").GetInt32() == selectedPlayerIndex &&
              input.GetProperty("Map").GetInt32() == 24 && input.GetProperty("MapFlags").GetInt32() == 1 &&
              input.GetProperty("Action").GetInt32() == 1 && !input.GetProperty("Air").GetBoolean() &&
              input.GetProperty("Terrain").GetInt32() == 0 && input.GetProperty("BackgroundIndex").GetInt32() == 0 &&
              input.GetProperty("SourceClock4F").GetInt32() == 22746 && input.GetProperty("SourceClock51").GetInt32() == 750,
            "Actual grounded caster/Frieza56 venue retains distinct elapsed4F and resettable51 clocks.");
        var beforePath = input.GetProperty("NativeCheckpoint").GetString()!;
        var afterPath = input.GetProperty("AfterCheckpoint").GetString()!;
        var before = Read(beforePath, input.GetProperty("NativeCheckpointSha256").GetString()!);
        var after = Read(afterPath, input.GetProperty("AfterCheckpointSha256").GetString()!);
        var source = new OriginalEffectData(rom);
        var art = content.Data.BattleArtwork!;
        var poses = art.Poses!;
        foreach (var id in new[] { actorIdentity, 56 })
            Check(poses.Families[id] == source.ReadByte(0x1ECB09 + id * 4) &&
                  art.LargeActors[id] == source.ReadByte(0x0D8200 + id), "Actual source body family and attributes.");

        foreach (var binding in export.GetProperty("Contexts").EnumerateArray())
        {
            var hits = binding.GetProperty("Hits").GetInt32();
            var rank = binding.GetProperty("Rank").GetInt32();
            var modifier = binding.GetProperty("Modifier").GetInt32();
            var index = binding.GetProperty("NativeClip").GetInt32();
            var row = proof.GetProperty("Cases").EnumerateArray().Single(candidate =>
                candidate.GetProperty("Hits").GetInt32() == hits && candidate.GetProperty("Rank").GetInt32() == rank &&
                candidate.GetProperty("Modifier").GetInt32() == modifier);
            Check(binding.GetProperty("Actor").GetInt32() == actorIdentity && binding.GetProperty("Target").GetInt32() == 56 &&
                  binding.GetProperty("Action").GetInt32() == 1 && binding.GetProperty("Map").GetInt32() == 24 &&
                  binding.GetProperty("SourceProofSha256").GetString() == proofSha && binding.GetProperty("SourceEqual").GetBoolean(),
                "Every native clip binds its exact source profile and actual identities.");
            var clip = art.Skills!.Clips[index];
            var expected = row.GetProperty("FrameHashes").Deserialize<string[]>()!;
            var motions = row.GetProperty("MotionFields").Deserialize<PcMotionFrame[]>()!;
            var cues = row.GetProperty("Sounds").Deserialize<PcMotionCue[]>()!;
            var draws = row.GetProperty("DrawComponents").EnumerateArray().ToArray();
            var plans = binding.GetProperty("Components").EnumerateArray().ToArray();
            Check(clip.Motion.Frames.SequenceEqual(motions) && clip.Motion.Cues.SequenceEqual(cues) &&
                  clip.Motion.Frames.Length == expected.Length && draws.Length == expected.Length && plans.Length == expected.Length &&
                  binding.GetProperty("FrameHashes").Deserialize<string[]>()!.SequenceEqual(expected) &&
                  binding.GetProperty("DrawGeometryPaletteHashes").Deserialize<string[]>()!.SequenceEqual(row.GetProperty("DrawGeometryPaletteHashes").Deserialize<string[]>()!),
                "All source motion, finite cues, complete draw hashes and independent full frames are retained.");
            var firstBackground = row.GetProperty("PaletteEvents").EnumerateArray()
                .Where(value => value.GetProperty("BackgroundUpdated").GetBoolean())
                .Select(value => value.GetProperty("AfterFrame").GetInt32() + 1).DefaultIfEmpty(int.MaxValue).Min();
            byte[] columns = [255, 255];
            bool[] guarded = [false, false];
            var visible = new int[2];
            for (var frame = 0; frame < expected.Length; frame++)
            {
                var components = draws[frame].GetProperty("Components");
                var plan = plans[frame];
                var motion = clip.Motion.Frames[frame];
                var visual = clip.Visuals.Frames[frame];
                foreach (var name in new[] { "FrontEnd", "ActorEnd", "BackEnd", "FinalEnd" })
                    Check(components.GetProperty(name).GetInt32() == plan.GetProperty(name).GetInt32(), "Exact body/nonbody OAM partition.");
                var color = components.GetProperty("Backdrop").GetInt32();
                static byte Expand(int value) => (byte)((value & 31) << 3 | (value & 31) >> 2);
                var backdrop = new PcBattleBackdrop(Expand(color), Expand(color >> 5), Expand(color >> 10));
                Check(visual.Fills.Length == 1 && (visual.Fills[0] ?? art.Motion!.Backdrops[0]) == backdrop &&
                      (frame < firstBackground ? visual.Fills[0] is null : visual.Fills[0] is not null),
                    "Actual venue backdrop persists until the exact source palette update.");
                Check(components.GetProperty("PlayerPulse").GetInt32() == plan.GetProperty("PulseLeft").GetInt32() &&
                      components.GetProperty("EnemyPulse").GetInt32() == plan.GetProperty("PulseRight").GetInt32(), "Exact source body palette controls.");
                for (var side = 0; side < 2; side++)
                {
                    var lane = side * 2;
                    var id = side == 0 ? actorIdentity : 56;
                    var body = components.GetProperty("ActorSpans").EnumerateArray().Single(value => value.GetProperty("Lane").GetInt32() == lane);
                    var projected = plan.GetProperty(side == 0 ? "Left" : "Right");
                    var hidden = body.GetProperty("Hidden").GetBoolean();
                    var pose = body.GetProperty("Pose").GetInt32();
                    var flags = body.GetProperty("Flags").GetInt32() ^ (body.GetProperty("MirrorState").GetInt32() == 25 ? 64 : 0);
                    var family = body.GetProperty("DistanceIndex").GetInt32();
                    Check(projected.GetProperty("Identity").GetInt32() == body.GetProperty("Identity").GetInt32() &&
                          projected.GetProperty("Pose").GetInt32() == pose && projected.GetProperty("Flags").GetInt32() == flags &&
                          projected.GetProperty("Family").GetInt32() == family && projected.GetProperty("Hidden").GetBoolean() == hidden &&
                          (hidden || family == poses.Families[id]), "Exact actual body family, pose, mirror and visibility.");
                    Check(projected.GetProperty("PaletteSha256").GetString() == components.GetProperty(side == 0 ? "PlayerCgram" : "EnemyCgram").GetString(),
                        "Native actual body binds the independently observed source CGRAM row.");
                    var upload = body.GetProperty("UploadedBytes");
                    var fadeMask = body.GetProperty("Mask");
                    if (upload.ValueKind != JsonValueKind.Null)
                    {
                        var mask = fadeMask.ValueKind == JsonValueKind.Null ? 65535 : fadeMask.GetInt32();
                        Check((mask & 255) == (mask >> 8), "Native body columns preserve the source symmetric tile mask.");
                        columns[side] = (byte)mask;
                        guarded[side] = fadeMask.ValueKind != JsonValueKind.Null && body.GetProperty("Fade").GetInt32() < 128;
                    }
                    Check((side == 0 ? visual.LeftColumns : visual.RightColumns) == (hidden ? 0 : columns[side]) &&
                          (side == 0 ? visual.LeftGuarded : visual.RightGuarded) == (!hidden && guarded[side]), "Exact source body fade and guard projection.");
                    Check(poses.Offset(id, pose, (flags & 64) != 0) == Offset(source, id, pose, (flags & 64) != 0),
                        "Independent source family-distance and mirrored pose offset.");
                    offsets++;
                    var isolated = components.GetProperty("BodyOnly").EnumerateArray().Single(value => value.GetProperty("Lane").GetInt32() == lane);
                    Check(Sha(Body(content, motion, visual, id, side)) == isolated.GetProperty("Sha256").GetString(),
                        "Native isolated actor atlas, palette, offset and columns equal source at " + frame + "/" + side);
                    bodies++;
                    if (isolated.GetProperty("OpaquePixels").GetInt32() != 0) visible[side]++;
                }
                void Effects(PcEffectSprite[] sprites, string side)
                {
                    var pixels = new byte[256 * 128 * 4];
                    PcBattleRenderer.RenderEffects(content, sprites, pixels);
                    Clip(pixels);
                    Check(Sha(pixels) == components.GetProperty(side + "Effects").GetProperty("Sha256").GetString(),
                        "Source-only nonbody effect layer " + side);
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
                Check(Sha(background) == components.GetProperty("BackgroundOnlySha256").GetString(), "Exact live venue and source dynamic background composition.");
                var dynamic = visual.Overlays[0] is { } image ? content.Pixels(image).ToArray() : new byte[256 * 128 * 4];
                Clip(dynamic);
                Check(Sha(dynamic) == components.GetProperty("DynamicBackgroundOnlySha256").GetString(), "Independent dynamic background subset.");
                Check(Sha(PcResolvedSkillRenderer.Render(content, clip, frame, actorIdentity, 56, 0, true)) == expected[frame],
                    "Strict native full source frame " + hits + "/" + rank + "/" + modifier + "/" + frame);
                frames++;
            }
            Check(visible.All(count => count > 0), "Both actual source bodies are visible in this profile.");
            if (hits == 2 && rank == actualRank && modifier == 0)
            {
                actualClip = index;
                actualFrames = expected.Length;
            }
            rows.Add(new { Actor = actorIdentity, Target = 56, Action = 1, Map = 24, Hits = hits, Rank = rank, Modifier = modifier,
                NativeClip = index, Frames = expected.Length, BodyVisibleFrames = visible });
        }
        Check(actualClip >= 0 && actualFrames == actualFrameCount, "The immutable actual observed profile is explicitly qualified.");
        Check(Sha(File.ReadAllBytes(nativeContext)) == contextSha && Sha(File.ReadAllBytes(sourceProof)) == proofSha &&
              Sha(File.ReadAllBytes(componentManifest)) == Sha(manifestBytes) && Sha(File.ReadAllBytes(beforePath)) == Sha(before) &&
              Sha(File.ReadAllBytes(afterPath)) == Sha(after), "All source, component and checkpoint inputs remain unchanged.");
        return new { Passed = true, Checks = checks, ContentIdentity = content.Identity, ContentSha256 = archiveSha,
            NativeContextSha256 = contextSha, SourceProofSha256 = proofSha, ComponentManifestSha256 = Sha(manifestBytes),
            NativeClip = actualClip, ActualSourceFrames = actualFrames, StrictNativeSourceFrames = frames,
            IsolatedBodyRgbaComparisons = bodies, SourcePoseOffsetComparisons = offsets, ResolvedComponentCases = rows,
            SourceClock4F = 22746, SourceClock51 = 750, ActualTracksAdded = 0, PublicGameplayInputs = 0,
            CompleteActorSpritesBaked = 0, CompleteArenaImagesBaked = 0, RuntimeOwnerConnected = false,
            OriginalCpuExecuted = false, CampaignComplete = false };
    }
}
