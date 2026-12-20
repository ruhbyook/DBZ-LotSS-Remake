using System.Buffers.Binary;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

internal static partial class PcOrdinaryBarrageBindingChecks
{
    internal static object RunPulse(PcContent content, byte[] rom, string chargedContext,
        string chargedSource, string normalNativeProof, string componentManifest)
    {
        const string contextSha = "D0BB3EC434A990E4EF38D13EA5963CB67BBD80FF19B257C028FC1313854E8B35";
        const string sourceSha = "1C1429EB859753F1176C3FCF74BA6848A6943ED3BA8615348C2860A3D89166EB";
        const string normalNativeSha = "B1497650366E00B2EAD3724A2DF0334153DB14F88747F99E47BC536F3047A4B7";
        const string componentSha = "783C1CD35ABFCA1FEE0E4F67A583F84AD66CAFCDA2F6FE382AEBB75845EF17AB";
        var checks = 0;
        void Check(bool condition, string message)
        {
            checks++;
            if (!condition) throw new InvalidDataException(message);
        }

        byte[] Pinned(string path, string expected)
        {
            var bytes = File.ReadAllBytes(path);
            Check(Sha(bytes) == expected, "Charged palette input differs from its qualified pin: " + path);
            return bytes;
        }

        static bool Equal(JsonElement left, JsonElement right) =>
            JsonNode.DeepEquals(JsonNode.Parse(left.GetRawText()), JsonNode.Parse(right.GetRawText()));

        using var contextDocument = JsonDocument.Parse(Pinned(chargedContext, contextSha));
        using var sourceDocument = JsonDocument.Parse(Pinned(chargedSource, sourceSha));
        using var nativeDocument = JsonDocument.Parse(Pinned(normalNativeProof, normalNativeSha));
        using var componentDocument = JsonDocument.Parse(Pinned(componentManifest, componentSha));
        var input = contextDocument.RootElement;
        var proof = sourceDocument.RootElement;
        var retained = nativeDocument.RootElement;
        var export = componentDocument.RootElement;

        Check(input.GetProperty("Actor").GetInt32() == 61 && input.GetProperty("Action").GetInt32() == 7 &&
            input.GetProperty("SelectedEnemyIdentity").GetInt32() == 38 &&
            input.GetProperty("PlayerIndex").GetInt32() == 0 && input.GetProperty("SelectedEnemyIndex").GetInt32() == 1 &&
            input.GetProperty("Map").GetInt32() == 22 && input.GetProperty("MapFlags").GetInt32() == 1 &&
            input.GetProperty("Terrain").GetInt32() == 0 && input.GetProperty("BackgroundIndex").GetInt32() == 0 &&
            input.GetProperty("GroundStandingQualified").GetBoolean() && !input.GetProperty("Air").GetBoolean() &&
            input.GetProperty("SourceSelectionFinish").GetBoolean(),
            "Exact public held-item6 Piccolo61 raw7 against Lu38 on actual grounded Namek22");
        Check(input.GetProperty("PublicBpCard").GetProperty("Item").GetInt32() == 6 &&
            input.GetProperty("AssistedComponent").GetBoolean() &&
            !input.GetProperty("DirectStateEdited").GetBoolean() && !input.GetProperty("InventoryInjected").GetBoolean() &&
            !input.GetProperty("RandomStateEdited").GetBoolean() && input.GetProperty("ExtraClockTicks").GetInt32() == 0,
            "Actually held BP card retains its declared assisted ancestor without new inventory/stat/RNG/clock edits");
        var actual = input.GetProperty("ActualLocalResult");
        Check(actual.GetProperty("Hits").GetInt32() == 1 && actual.GetProperty("Rank").GetInt32() == 2 &&
            actual.GetProperty("Modifier").GetInt32() == 1 && actual.GetProperty("RawDamage").GetInt32() == 635 &&
            actual.GetProperty("Latch").GetInt32() == 144 && actual.GetProperty("Staged").GetInt32() == 0,
            "Actual charged event retains its own hit/rank/modifier/damage/latch values");

        var beforePath = input.GetProperty("NativeCheckpoint").GetString()!;
        var afterPath = input.GetProperty("AfterCheckpoint").GetString()!;
        var beforeBytes = Pinned(beforePath, input.GetProperty("NativeCheckpointSha256").GetString()!);
        var afterBytes = Pinned(afterPath, input.GetProperty("AfterCheckpointSha256").GetString()!);
        var item = input.GetProperty("PublicBpCard");
        var preItemPath = item.GetProperty("PreItemCheckpoint").GetString()!;
        Pinned(preItemPath, item.GetProperty("PreItemCheckpointSha256").GetString()!);
        using var beforeDocument = JsonDocument.Parse(beforeBytes);
        using var afterDocument = JsonDocument.Parse(afterBytes);
        var before = beforeDocument.RootElement;
        var after = afterDocument.RootElement;
        // The original palette service reads elapsed $004F, independently
        // of resettable $0051 retained by Native FrameCounterOffset.
        var frameCounter = unchecked((ushort)before.GetProperty("Ticks").GetInt64());
        var phase = frameCounter & 7;
        Check(frameCounter == 19636 && phase == 4 && input.GetProperty("FrameCounter").GetInt32() == frameCounter &&
            after.GetProperty("Ticks").GetInt64() == before.GetProperty("Ticks").GetInt64(),
            "Palette clock is exact saved source $004F at BeginPresentation, without extra clock ticks");
        var eventIndex = input.GetProperty("ActualEventIndex").GetInt32();
        var events = after.GetProperty("Battle").GetProperty("Events");
        Check(eventIndex == 4 && events[eventIndex].GetProperty("Action").GetInt32() == 7 &&
            events[eventIndex].GetProperty("Damage").GetInt32() == 635 &&
            events[eventIndex + 1].GetProperty("Damage").GetInt32() == 618 &&
            after.GetProperty("Battle").GetProperty("Enemies")[1].GetProperty("Hp").GetInt32() == 58747,
            "Source palette proof stays attached to the actual charged635/follow-up618 public outcome");
        Check(content.Identity == input.GetProperty("ContentIdentity").GetString(),
            "Loaded native content is the unchanged qualified clip/atlas content used by the charged fixture");

        Check(proof.GetProperty("Passed").GetBoolean() && proof.GetProperty("NativeContextSha256").GetString() == contextSha &&
            proof.GetProperty("NativeCheckpointSha256").GetString() == Sha(beforeBytes) &&
            proof.GetProperty("ReferenceSha256").GetString() == Sha(rom) &&
            proof.GetProperty("NativeLibraryCalls").GetInt32() == 0 && !proof.GetProperty("OriginalCpuExecuted").GetBoolean() &&
            proof.GetProperty("SourceCases").GetInt32() == 1 && proof.GetProperty("DeterministicRepeats").GetInt32() == 1,
            "Charged independent source has exact input/cartridge pins and deterministic pure-translation evidence");
        Check(proof.GetProperty("NormalizedContext").GetProperty("FrameCounter").GetInt32() == frameCounter &&
            proof.GetProperty("RawDamage").GetInt32() == 635 && proof.GetProperty("Latch").GetInt32() == 144 &&
            proof.GetProperty("Staged").GetInt32() == 0,
            "Normalized independent setup retains actual palette clock and local result");

        var binding = export.GetProperty("Contexts").EnumerateArray().Single(row =>
            row.GetProperty("Actor").GetInt32() == 61 && row.GetProperty("Target").GetInt32() == 38 &&
            row.GetProperty("Action").GetInt32() == 7 && row.GetProperty("Hits").GetInt32() == 1 &&
            row.GetProperty("Rank").GetInt32() == 2 && row.GetProperty("Modifier").GetInt32() == 1);
        Check(export.GetProperty("Passed").GetBoolean() && export.GetProperty("ActualTracksAdded").GetInt32() == 0 &&
            export.GetProperty("CompleteActorSpritesBaked").GetInt32() == 0 &&
            export.GetProperty("CompleteArenaImagesBaked").GetInt32() == 0 &&
            export.GetProperty("OldAnimationPayloadPreserved").GetBoolean() &&
            export.GetProperty("ExistingOwnerTracksUnchanged").GetBoolean() &&
            binding.GetProperty("NativeClip").GetInt32() == 5460 && binding.GetProperty("SourceEqual").GetBoolean(),
            "Existing shared component clip5460 has no charged-body or venue bake");
        Check(retained.GetProperty("Passed").GetBoolean() && retained.GetProperty("StrictNativeSourceFrames").GetInt32() == 543 &&
            retained.GetProperty("IsolatedBodyRgbaComparisons").GetInt32() == 1086 &&
            retained.GetProperty("SourcePoseOffsetComparisons").GetInt32() == 1086 &&
            retained.GetProperty("SourceProofSha256").GetString() == "1ACAD42C9659210A268F7E343385F0866BF95C6609FD19F952C8DAE0C7CC30D5" &&
            retained.GetProperty("ResolvedComponentCases")[0].GetProperty("Clip").GetInt32() == 5460,
            "Pinned normal14472b full-native/body/offset acceptance for the same retained clip is inherited");

        var normalSourcePath = binding.GetProperty("SourceProof").GetString()!;
        using var normalSourceDocument = JsonDocument.Parse(Pinned(normalSourcePath,
            binding.GetProperty("SourceProofSha256").GetString()!));
        var normalProof = normalSourceDocument.RootElement;
        Check(normalProof.GetProperty("Passed").GetBoolean() &&
            normalProof.GetProperty("NativeContextSha256").GetString() == retained.GetProperty("NativeContextSha256").GetString() &&
            normalProof.GetProperty("NativeLibraryCalls").GetInt32() == 0 && !normalProof.GetProperty("OriginalCpuExecuted").GetBoolean(),
            "Normal component source retains the native-qualified actual context and pure reference provenance");
        var normal = normalProof.GetProperty("Cases").EnumerateArray().Single(row =>
            row.GetProperty("RawHits").GetInt32() == 1 && row.GetProperty("Rank").GetInt32() == 2 &&
            row.GetProperty("Modifier").GetInt32() == 1);
        var charged = proof.GetProperty("Cases")[0];
        Check(charged.GetProperty("Frames").GetInt32() == 543 && charged.GetProperty("RawHits").GetInt32() == 1 &&
            charged.GetProperty("Rank").GetInt32() == 2 && charged.GetProperty("Modifier").GetInt32() == 1 &&
            charged.GetProperty("RawDamage").GetInt32() == 635 && charged.GetProperty("Setup").GetProperty("PaletteClock4F").GetInt32() == frameCounter &&
            charged.GetProperty("Setup").GetProperty("PlayerPulse").GetInt32() == 0x83 &&
            charged.GetProperty("Setup").GetProperty("EnemyPulse").GetInt32() == 0x80,
            "Source movie uses the actual charged profile, kind3 and restore-once opponent");
        foreach (var field in new[] { "Frames", "MotionFields", "Sounds", "PlaneChanges", "PaletteEvents", "VramTransfers", "SourceCommandSites" })
            Check(Equal(charged.GetProperty(field), normal.GetProperty(field)),
                "Charged source retains normal component motion/cues/plane protocol: " + field);
        Check(Equal(binding.GetProperty("FrameHashes"), normal.GetProperty("FrameHashes")),
            "Normal binding still owns the exact independently qualified normal-source frame hashes");

        var art = content.Data.BattleArtwork!;
        var poses = art.Poses ?? throw new InvalidDataException("Missing native body pose bindings.");
        var clip = art.Skills!.Clips[5460];
        var motions = charged.GetProperty("MotionFields").Deserialize<PcMotionFrame[]>()!;
        var cues = charged.GetProperty("Sounds").Deserialize<PcMotionCue[]>()!;
        Check(clip.Motion.Frames.Length == 543 && clip.Motion.Frames.SequenceEqual(motions) && clip.Motion.Cues.SequenceEqual(cues),
            "Existing clip retains all543 source motion frames and finite sound commands");
        var original = new OriginalEffectData(rom);
        var actor = input.GetProperty("SelectedActorRecord");
        var target = input.GetProperty("SelectedTargetRecord");
        Check(PcActorPalettePulse.Kind(actor.GetProperty("SlotFlags").GetByte(), original.ReadByte(0x0D8200 + 61), false) == 3 &&
            PcActorPalettePulse.Kind(target.GetProperty("SlotFlags").GetByte(), original.ReadByte(0x0D8200 + 38), false) == 0,
            "Native source flag classification derives actual kind3/0 without changing identities or body art");

        var draws = charged.GetProperty("DrawComponents").EnumerateArray().ToArray();
        var normalDraws = normal.GetProperty("DrawComponents").EnumerateArray().ToArray();
        var plans = binding.GetProperty("Components").EnumerateArray().ToArray();
        var expectedFrames = charged.GetProperty("FrameHashes").EnumerateArray().Select(value => value.GetString()).ToArray();
        Check(draws.Length == 543 && normalDraws.Length == 543 && plans.Length == 543 && expectedFrames.Length == 543,
            "Full charged source, normal prefix and resolved component plan have the same complete clock");
        var basePalettes = Convert.FromBase64String(draws[0].GetProperty("Components").GetProperty("PaletteState").GetProperty("BasePalettes").GetString()!);
        Check(basePalettes.Length == 64, "Exactly two source body base palettes");
        var fullFrames = 0;
        var bodies = 0;
        var offsets = 0;
        var paletteColours = 0;
        var sourceOamFrames = 0;
        var visible = new int[2];
        var changedBodyFrames = 0;
        for (var frame = 0; frame < 543; frame++)
        {
            var draw = draws[frame];
            var priorDraw = normalDraws[frame];
            var components = draw.GetProperty("Components");
            var prior = priorDraw.GetProperty("Components");
            var palette = components.GetProperty("PaletteState");
            var motion = clip.Motion.Frames[frame];
            var visual = clip.Visuals.Frames[frame];
            var plan = plans[frame];
            foreach (var field in new[] { "Oam", "ActorSpans", "FrontEffects", "BackEffects", "BackgroundOnlySha256", "DynamicBackgroundOnlySha256", "PpuWrites", "Backdrop" })
                Check(Equal(components.GetProperty(field), prior.GetProperty(field)),
                    "Charged source changes only body palette in the retained component protocol: " + field + "/" + frame);
            foreach (var field in new[] { "PlayerState", "EnemyState", "Camera", "Scroll", "PlaneStateSha256" })
                Check(Equal(draw.GetProperty(field), priorDraw.GetProperty(field)),
                    "Exact normal body geometry/camera/plane prefix remains unchanged: " + field + "/" + frame);
            sourceOamFrames++;

            var rawBase = Convert.FromBase64String(palette.GetProperty("BasePalettes").GetString()!);
            var working = Convert.FromBase64String(palette.GetProperty("WorkingPalettes").GetString()!);
            var cgram = Convert.FromBase64String(palette.GetProperty("Cgram").GetString()!);
            Check(rawBase.AsSpan().SequenceEqual(basePalettes) && working.Length == 64 && cgram.Length == 512 &&
                palette.GetProperty("Clock4F").GetInt32() == ((frameCounter + frame) & 65535) &&
                palette.GetProperty("PlayerControl").GetInt32() == 0x83 && palette.GetProperty("EnemyControl").GetInt32() == 0 &&
                components.GetProperty("PlayerPulse").GetInt32() == 0x83 && components.GetProperty("EnemyPulse").GetInt32() == 0,
                "Exact per-frame raw base/working/CGRAM clock and persistent controls");
            Check(working.AsSpan().SequenceEqual(cgram.AsSpan(0x120, 64)) && Sha(cgram) == draw.GetProperty("PaletteSha256").GetString(),
                "Source body working rows reach actual uploaded CGRAM0120/0140 and complete palette hash");
            for (var side = 0; side < 2; side++)
            {
                var lane = side * 2;
                var identity = side == 0 ? 61 : 38;
                var kind = (byte)(side == 0 ? 3 : 0);
                var name = side == 0 ? "Player" : "Enemy";
                var bodyPlan = plan.GetProperty(side == 0 ? "Left" : "Right");
                Check(Sha(rawBase.AsSpan(side * 32, 32).ToArray()) == prior.GetProperty(name + "Cgram").GetString() &&
                    bodyPlan.GetProperty("PaletteSha256").GetString() == prior.GetProperty(name + "Cgram").GetString() &&
                    Sha(working.AsSpan(side * 32, 32).ToArray()) == components.GetProperty(name + "WorkingPalette").GetString() &&
                    components.GetProperty(name + "WorkingPalette").GetString() == components.GetProperty(name + "Cgram").GetString(),
                    "Retained atlas base palette and raw source uploaded body palette are independently bound");
                for (var colour = 0; colour < 16; colour++)
                {
                    var at = side * 32 + colour * 2;
                    var baseColour = BinaryPrimitives.ReadUInt16LittleEndian(rawBase.AsSpan(at, 2));
                    var expectedColour = PcActorPalettePulse.Color(baseColour, kind, phase, frame);
                    Check(baseColour < 0x8000 && BinaryPrimitives.ReadUInt16LittleEndian(working.AsSpan(at, 2)) == expectedColour &&
                        BinaryPrimitives.ReadUInt16LittleEndian(cgram.AsSpan(0x120 + at, 2)) == expectedColour,
                        "All source palette words equal native RGB555 pulse at " + frame + "/" + side + "/" + colour);
                    paletteColours++;
                }

                var span = components.GetProperty("ActorSpans").EnumerateArray().Single(value => value.GetProperty("Lane").GetInt32() == lane);
                var pose = span.GetProperty("Pose").GetInt32();
                var flags = span.GetProperty("Flags").GetInt32() ^ (span.GetProperty("MirrorState").GetInt32() == 25 ? 64 : 0);
                Check(span.GetProperty("Identity").GetInt32() == identity &&
                    poses.Families[identity] == original.ReadByte(0x1ECB09 + identity * 4) &&
                    span.GetProperty("DistanceIndex").GetInt32() == poses.Families[identity] &&
                    (side == 0 ? motion.LeftPose : motion.RightPose) == pose &&
                    (side == 0 ? motion.LeftFlags : motion.RightFlags) == flags,
                    "Actual actor identity/family/pose/mirror are retained by the common binder");
                Check(poses.Offset(identity, pose, (flags & 64) != 0) == Offset(original, identity, pose, (flags & 64) != 0),
                    "Source family-distance pose offset remains independent of palette pulse");
                offsets++;
                var body = Body(content, motion, visual, identity, side);
                var normalBody = prior.GetProperty("BodyOnly").EnumerateArray().Single(value => value.GetProperty("Lane").GetInt32() == lane);
                Check(Sha(body) == normalBody.GetProperty("Sha256").GetString(),
                    "Existing body atlas, fade and offset still match the retained normal source before tinting");
                var bright = PcActorPalettePulse.IsBright(phase, frame);
                for (var at = 0; at < body.Length; at += 4)
                    if (body[at + 3] != 0)
                        PcActorPalettePulse.CopyPixel(body.AsSpan(at, 4), body.AsSpan(at, 4), kind, bright);
                var expectedBody = components.GetProperty("BodyOnly").EnumerateArray().Single(value => value.GetProperty("Lane").GetInt32() == lane);
                Check(Sha(body) == expectedBody.GetProperty("Sha256").GetString(),
                    "Native pulse on isolated atlas body equals independent source at " + frame + "/" + side);
                bodies++;
                if (expectedBody.GetProperty("OpaquePixels").GetInt32() != 0) visible[side]++;
                if (side == 0 && expectedBody.GetProperty("Sha256").GetString() != normalBody.GetProperty("Sha256").GetString())
                    changedBodyFrames++;
            }

            var rendered = PcResolvedSkillRenderer.Render(content, clip, frame, 61, 38, 0, true, 3, 0, phase);
            Check(Sha(rendered) == expectedFrames[frame], "All543 charged source frames equal the actual native shared renderer: " + frame);
            fullFrames++;
        }

        Check(visible.All(count => count > 0) && changedBodyFrames > 0,
            "Both bodies are actually visible and charged source pixels require the new palette projection");
        Check(Sha(File.ReadAllBytes(chargedContext)) == contextSha && Sha(File.ReadAllBytes(chargedSource)) == sourceSha &&
            Sha(File.ReadAllBytes(normalNativeProof)) == normalNativeSha && Sha(File.ReadAllBytes(componentManifest)) == componentSha &&
            Sha(File.ReadAllBytes(beforePath)) == Sha(beforeBytes) && Sha(File.ReadAllBytes(afterPath)) == Sha(afterBytes),
            "All retained context/source/native/component/checkpoint inputs remain read-only");
        return new
        {
            Passed = true,
            Checks = checks,
            ContentIdentity = content.Identity,
            SourceProofSha256 = sourceSha,
            NativeContextSha256 = contextSha,
            NativeCheckpointSha256 = Sha(beforeBytes),
            AfterCheckpointSha256 = Sha(afterBytes),
            RetainedNormalNativeProofSha256 = normalNativeSha,
            ComponentManifestSha256 = componentSha,
            NativeClip = 5460,
            FrameCounter = frameCounter,
            PalettePhase = phase,
            PlayerPalettePulse = 3,
            EnemyPalettePulse = 0,
            ActualRawDamage = 635,
            StrictNativeSourceFrames = fullFrames,
            IsolatedBodyRgbaComparisons = bodies,
            SourcePoseOffsetComparisons = offsets,
            RawPaletteColourComparisons = paletteColours,
            UnchangedSourceOamFrames = sourceOamFrames,
            BodyVisibleFrames = visible,
            ChangedBodyFrames = changedBodyFrames,
            OldNormalFullFramesRenderedAgain = 0,
            NewClips = 0,
            NewImages = 0,
            NewAudio = 0,
            PublicGameplayInputs = 0,
            PerPairOrVenueFilmAdded = false,
            GameplayOrRngEdited = false,
            RetainedAssistedComponent = true,
            OriginalCpuExecuted = false,
            CampaignComplete = false
        };
    }
}
