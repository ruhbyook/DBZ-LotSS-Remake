using System.Text.Json;
using DbzLotss.RemakeRuntime;

internal static partial class PcOrdinaryBarrageBindingChecks
{
    private static object ModernGeometry(PcContent content, ModernIndexedInput item)
    {
        var checks = 0;
        var frames = 0;
        var anchorFrames = 0;
        var conditionalFrames = 0;
        void Check(bool yes, string why) { checks++; if (!yes) throw new InvalidDataException(item.Name + ": " + why); }
        using var manifestDocument = JsonDocument.Parse(File.ReadAllBytes(item.ManifestPath));
        var manifest = manifestDocument.RootElement;
        Check(manifest.GetProperty("Passed").GetBoolean() && manifest.GetProperty("ContentSha256").GetString() == ModernFileSha(item.ContentPath),
            "The geometry receipt belongs to the loaded indexed archive.");
        var candidates = manifest.GetProperty("Comparisons").EnumerateArray().Where(candidate =>
            candidate.GetProperty("NativeContextSha256").GetString() == item.PacketSha &&
            candidate.GetProperty("NativeClip").GetInt32() == item.Clip).ToArray();
        var exact = candidates.Where(candidate =>
            candidate.GetProperty("Hits").GetInt32() == item.Hits && candidate.GetProperty("Rank").GetInt32() == item.Rank &&
            candidate.GetProperty("Modifier").GetInt32() == item.Modifier).ToArray();
        var comparison = (exact.Length == 0 ? candidates : exact).Single();
        Check(comparison.GetProperty("Actor").GetInt32() == item.Actor && comparison.GetProperty("Target").GetInt32() == item.Target &&
              comparison.GetProperty("Action").GetInt32() == item.Action,
            "The conditional geometry receipt retains this exact body, source and result profile.");
        var geometrySourcePath = comparison.GetProperty("SourceProof").GetString()!;
        var geometrySourceSha = ModernFileSha(geometrySourcePath);
        Check(geometrySourceSha == comparison.GetProperty("SourceProofSha256").GetString(),
            "The conditional geometry receipt retains its exact original basis source identity.");
        using var geometrySourceDocument = JsonDocument.Parse(File.ReadAllBytes(geometrySourcePath));
        var geometrySource = geometrySourceDocument.RootElement;
        Check(geometrySource.GetProperty("Passed").GetBoolean() &&
              geometrySource.GetProperty("NativeContextSha256").GetString() == item.PacketSha &&
              geometrySource.GetProperty("EffectEntryAfterHeader").GetBoolean(),
            "A clock-only projection reuses the qualified original body's basis receipt explicitly.");
        var geometryRow = geometrySource.GetProperty("Cases").EnumerateArray().Single(row =>
            row.GetProperty("Hits").GetInt32() == comparison.GetProperty("Hits").GetInt32() &&
            row.GetProperty("Rank").GetInt32() == comparison.GetProperty("Rank").GetInt32() &&
            row.GetProperty("Modifier").GetInt32() == comparison.GetProperty("Modifier").GetInt32());
        var bank = content.Data.BattleArtwork!.Skills!;
        var clip = bank.Clips[item.Clip];
        var paletteData = bank.PaletteAnimations!;
        var required = PcSkillPaletteData.RequiredPhases(bank, item.Clip);
        var phases = comparison.GetProperty("Phases").EnumerateArray().OrderBy(value => value.GetProperty("Phase").GetInt32()).ToArray();
        var actualHashes = geometryRow.GetProperty("FrameHashes").Deserialize<string[]>()!;
        var actualMotion = geometryRow.GetProperty("MotionFields").Deserialize<PcMotionFrame[]>()!;
        var actualPhase = comparison.GetProperty("ActualSourcePhase").GetInt32();
        var phase51 = geometryRow.GetProperty("SourceClock51").GetInt32() & 255;
        var cues = geometryRow.GetProperty("Sounds").Deserialize<PcMotionCue[]>()!;
        var cueWitnessSha = geometrySourceSha;
        var cueWitnessPhase = actualPhase;
        if (!clip.Motion.Cues.SequenceEqual(cues))
        {
            using var requestsDocument = JsonDocument.Parse(File.ReadAllBytes(item.InputsPath));
            var request = requestsDocument.RootElement.GetProperty("Inputs").EnumerateArray().Single(candidate =>
                candidate.GetProperty("NativeContextSha256").GetString() == item.PacketSha &&
                candidate.GetProperty("SourceProofSha256").GetString() == geometrySourceSha);
            var oddPath = request.GetProperty("OddSourceProof").GetString()!;
            cueWitnessSha = ModernFileSha(oddPath);
            Check(cueWitnessSha == request.GetProperty("OddSourceProofSha256").GetString() &&
                  cueWitnessSha == comparison.GetProperty("OddSourceProofSha256").GetString(),
                "The independently observed odd cue proof retains its request and conversion pins.");
            using var oddDocument = JsonDocument.Parse(File.ReadAllBytes(oddPath));
            Check(oddDocument.RootElement.GetProperty("Passed").GetBoolean() &&
                  oddDocument.RootElement.GetProperty("NativeContextSha256").GetString() == item.PacketSha,
                "The odd cue proof retains the actual body and source input.");
            var odd = oddDocument.RootElement.GetProperty("Cases").EnumerateArray().Single(candidate =>
                candidate.GetProperty("Hits").GetInt32() > 0 && Math.Min(3, candidate.GetProperty("Rank").GetInt32()) == Math.Min(3, item.Rank));
            cues = odd.GetProperty("Sounds").Deserialize<PcMotionCue[]>()!;
            cueWitnessPhase = odd.GetProperty("SourceClock4F").GetInt32() & 7;
            Check((cueWitnessPhase & 1) == 1 && (odd.GetProperty("SourceClock51").GetInt32() & 255) == phase51 &&
                  odd.GetProperty("Frames").GetInt32() == actualHashes.Length,
                "The odd cue witness has the exact geometry duration and held source0051 entry clock.");
        }
        Check(phases.Select(value => value.GetProperty("Phase").GetInt32()).SequenceEqual(required) &&
              clip.Motion.Frames.Length == actualHashes.Length && clip.Motion.Cues.SequenceEqual(cues),
            "Every supported cue parity has its exact finite source motion duration and sound clock.");
        foreach (var phase in phases)
        {
            var phase4F = phase.GetProperty("Phase").GetInt32();
            var anchor = phase4F == actualPhase;
            var hashes = phase.GetProperty("SourceFrameHashes").Deserialize<string[]>()!;
            var motion = phase.GetProperty("MotionFields").Deserialize<PcMotionFrame[]>()!;
            Check(phase.GetProperty("ActualSourceAnchor").GetBoolean() == anchor &&
                  phase.GetProperty("ClockOnlyProjection").GetBoolean() == !anchor &&
                  (phase.GetProperty("SourceClock4F").GetInt32() & 7) == phase4F &&
                  hashes.Length == actualHashes.Length && motion.Length == hashes.Length &&
                  phase.GetProperty("Evidence").GetProperty("CuesEqual").GetBoolean(),
                "Each geometry row retains its actual-source or declared conditional-clock scope.");
            if (anchor)
                Check(phase.GetProperty("SourceClock4F").GetInt32() == geometryRow.GetProperty("SourceClock4F").GetInt32() &&
                      hashes.SequenceEqual(actualHashes) && motion.SequenceEqual(actualMotion),
                    "The source entry phase is identical to the pinned independent source film.");
            for (var frame = 0; frame < hashes.Length; frame++)
            {
                var view = paletteData.Frame(item.Clip, phase51, frame, phase4F);
                Check(view.Motion == motion[frame], "Exact conditional geometry at " + phase4F + "/" + frame);
                var pixels = PcResolvedSkillRenderer.Render(content, clip, frame, item.Actor, item.Target, item.Arena,
                    true, item.PlayerPulse, item.EnemyPulse, phase4F, view);
                Check(Sha(pixels) == hashes[frame], "Complete conditional native RGBA at " + phase4F + "/" + frame);
                frames++;
                if (anchor) anchorFrames++; else conditionalFrames++;
            }
        }
        return new { Passed = true, Checks = checks, item.Actor, item.Target, item.Action, NativeClip = item.Clip,
            NativeContextSha256 = item.PacketSha, SourceProofSha256 = item.SourceSha,
            GeometryBasisSourceProof = geometrySourcePath, GeometryBasisSourceProofSha256 = geometrySourceSha,
            GeometryBasisHits = comparison.GetProperty("Hits").GetInt32(), GeometryBasisRank = comparison.GetProperty("Rank").GetInt32(),
            GeometryBasisModifier = comparison.GetProperty("Modifier").GetInt32(),
            CueWitnessSha256 = cueWitnessSha, CueWitnessSourcePhase = cueWitnessPhase,
            ConversionManifestSha256 = ModernFileSha(item.ManifestPath), ContentSha256 = ModernFileSha(item.ContentPath),
            Clock4FPhases = required.Length, RequiredClock4FPhases = required, SourceClock51Phase = phase51,
            NativeFrameComparisons = frames, IndependentActualSourceFrames = anchorFrames,
            ConditionalClockOnlyProjectionFrames = conditionalFrames, item.ClockOnlyProjection, item.SourceProfileOnly,
            AdditionalIndependentSourceFilms = 0, PublicGameplayInputs = 0, OriginalCpuExecuted = false, CampaignComplete = false };
    }

    // Replays only clock offsets in source-recorded copy requests. The source
    // selector remains fixed by each retained request and its primary table.
    private static int ModernPaletteSource(DbzLotss.RemakeGame.OriginalEffectData original,
        JsonElement copy, int clock, int observedClock)
    {
        var handler = copy.GetProperty("Handler").GetInt32();
        var observedSource = copy.GetProperty("Source").GetInt32();
        var lookup = handler switch { 0xFCAA => 0, 0xFCB3 => 8, 0xFCBC => 16, 0xFCC5 => 24, 0xFCCE => 32, _ => -1 };
        int Offset(int value) => handler switch
        {
            0xFBAA or 0xFBB2 or 0xFC43 or 0xFC59 => (value & 4) << 1,
            0xFBFB or 0xFC09 or 0xFCB3 or 0xFCCE => (value & 6) << 2,
            0xFC11 or 0xFC1A or 0xFC24 or 0xFC36 or 0xFC76 => (value % 3) * 8,
            0xFC6F when observedSource != 0x40 => (value % 3) * 8,
            0xFCAA or 0xFCC5 => (value & 4) << 4,
            0xFCBC => ((value & 12) == 4 ? value & 12 : (value & 12) ^ 8) << 3,
            _ => 0
        };
        var baseAddress = observedSource - Offset(observedClock);
        bool IsGroup(int address) => Enumerable.Range(0, 4).Any(group => baseAddress == (0x100000 | address + group * 32));
        var allowed = lookup >= 0
            ? Enumerable.Range(0, 4).Any(selector => baseAddress == (0x100000 | original.ReadWord(0x05FCF1 + lookup + selector * 2)))
            : handler switch
            {
                0xFB8C => baseAddress == 0x108ACD,
                0xFB91 => baseAddress == 0x108ABD,
                0xFB9E or 0xFBAA or 0xFBB2 => baseAddress == 0x08EE00,
                0xFBA4 => baseAddress == 0x08EE08,
                0xFBBA => Enumerable.Range(0, 5).Any(selector => baseAddress == 0x05FBDE + selector * 4),
                0xFBF5 => baseAddress == 0x108A5D,
                0xFBFB => baseAddress is 0x1087DD or 0x1087FD,
                0xFC09 => baseAddress == 0x1087BD,
                0xFC11 or 0xFC1A or 0xFC24 or 0xFC36 or 0xFC76 => IsGroup(0x89FD),
                0xFC43 => IsGroup(0x88FD),
                0xFC59 => IsGroup(0x897D),
                0xFC6F => observedSource == 0x40 || IsGroup(0x89FD),
                0xFC8C or 0xFC91 => baseAddress is 0x108A7D or 0x108A9D,
                _ => false
            };
        if (!allowed) throw new InvalidDataException("An observed palette copy has no qualified primary source/clock formula.");
        // A mirrored WRAM copy can include invisible counter bytes. Its exact
        // actual upload is checked, while alternate hidden banks stay outside
        // the referenced-opaque-color comparison domain.
        return handler == 0xFC6F && observedSource == 0x40 ? -1 : baseAddress + Offset(clock);
    }
}
