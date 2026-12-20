using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

// Direct composition of unused clips. This does not select a gameplay owner.
internal static class PcPsychoBeamComponentChecks
{
    private const string SourcePin = "7A08A14E1EB47630DD18A0DDDD4D79D8A7C7AC8CA77DBC97F8B4F5E2056A07AC";
    private const string PacketPin = "38E26599B3746DF61637E5BD92CD97E36D1DE678D2FB661AD447446C85303D7D";

    internal static object Run(PcContent content, string contentPath, string sourceProof, string appendReport)
    {
        var checks = 0;
        var frames = 0;
        var cases = new List<object>();
        void Check(bool condition, string message)
        {
            checks++;
            if (!condition) throw new InvalidDataException(message);
        }
        static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
        static string FileHash(string path)
        {
            using var stream = File.OpenRead(path);
            return Convert.ToHexString(SHA256.HashData(stream));
        }

        var sourceBytes = File.ReadAllBytes(sourceProof);
        var reportBytes = File.ReadAllBytes(appendReport);
        Check(Hash(sourceBytes) == SourcePin, "Exact independent Psycho miss/hit proof.");
        using var sourceDocument = JsonDocument.Parse(sourceBytes);
        using var reportDocument = JsonDocument.Parse(reportBytes);
        var source = sourceDocument.RootElement;
        var report = reportDocument.RootElement;
        Check(source.GetProperty("Format").GetString() == "lotss-selected-psycho-beam-source-1" &&
            source.GetProperty("Passed").GetBoolean() && source.GetProperty("SourceCases").GetInt32() == 2 &&
            source.GetProperty("DeterministicRepeats").GetInt32() == 2 &&
            source.GetProperty("NativeContextSha256").GetString() == PacketPin &&
            source.GetProperty("NativeLibraryCalls").GetInt32() == 0 &&
            !source.GetProperty("OriginalCpuExecuted").GetBoolean() &&
            source.GetProperty("EffectEntryAfterHeader").GetBoolean() &&
            source.GetProperty("OrdinaryTier5Unconditional").GetBoolean() &&
            !source.GetProperty("StatusAppliedInsideFilm").GetBoolean() &&
            !source.GetProperty("HeaderWaitExecuted").GetBoolean() &&
            source.GetProperty("HeaderClockTicksAdded").GetInt32() == 0 &&
            source.GetProperty("SourceFlow14C7").GetInt32() == 0x40 &&
            source.GetProperty("OriginalImmediateCalculationCountPerProfile").GetInt32() == 1,
            "Independent source retains the actual ordinary pre-status boundary.");
        var contentHash = FileHash(contentPath);
        Check(report.GetProperty("Format").GetString() == "lotss-psycho-beam-components-1" &&
            report.GetProperty("Passed").GetBoolean() &&
            report.GetProperty("ContentSha256").GetString() == contentHash &&
            report.GetProperty("SourceProofSha256").GetString() == SourcePin &&
            report.GetProperty("NativeContextSha256").GetString() == PacketPin &&
            FileHash(report.GetProperty("NativeContext").GetString()!) == PacketPin,
            "Append report binds this archive and the actual public packet.");
        foreach (var name in new[]
        {
            "OldAnimationPayloadPreserved", "ExistingOwnerTracksPreserved",
            "ExistingPalettePayloadPreserved", "ExistingMasksPreserved"
        }) Check(report.GetProperty(name).GetBoolean(), "Publisher retention check " + name);

        var skills = content.Data.BattleArtwork!.Skills!;
        var rows = source.GetProperty("Cases").EnumerateArray().ToArray();
        var bindings = report.GetProperty("Contexts").EnumerateArray().ToArray();
        Check(rows.Length == 2 && bindings.Length == 2 &&
            rows.Select(row => row.GetProperty("Hits").GetInt32()).Order().SequenceEqual(new[] { 0, 1 }) &&
            bindings.Select(row => row.GetProperty("Hits").GetInt32()).Order().SequenceEqual(new[] { 0, 1 }) &&
            bindings.Select(row => row.GetProperty("NativeClip").GetInt32()).Distinct().Count() == 2,
            "Exactly one assigned unused clip per independently observed result profile.");
        Check(report.GetProperty("NewClips").GetInt32() == 2 &&
            report.GetProperty("NewTracks").GetInt32() == 0 &&
            report.GetProperty("ActualTracksAdded").GetInt32() == 0 &&
            !report.GetProperty("RuntimeOwnerConnected").GetBoolean() &&
            skills.Tracks.Length == report.GetProperty("OldTracks").GetInt32() &&
            skills.Clips.Length == report.GetProperty("OldClips").GetInt32() + 2,
            "Composition stage preserves every existing selector and adds only unused clips.");
        Check(report.GetProperty("CompleteActorSpritesBaked").GetInt32() == 0 &&
            report.GetProperty("CompleteArenaImagesBaked").GetInt32() == 0,
            "Actual bodies and terrain remain native bindings.");

        foreach (var row in rows)
        {
            var hits = row.GetProperty("Hits").GetInt32();
            var binding = bindings.Single(item => item.GetProperty("Hits").GetInt32() == hits);
            var length = hits == 0 ? 354 : 389;
            var modifier = hits == 0 ? 1 : 0;
            var clipIndex = binding.GetProperty("NativeClip").GetInt32();
            Check(clipIndex >= report.GetProperty("OldClips").GetInt32() && clipIndex < skills.Clips.Length &&
                !skills.Tracks.Any(track => track.Clip == clipIndex), "Use the appended clip ID without selector lookup.");
            foreach (var name in new[]
            {
                "Actor", "Target", "Action", "Map", "Flags", "BackgroundIndex", "Hits", "Rank", "Modifier",
                "RawDamage", "Latch", "Staged", "Flow14C7", "SourceClock4F", "SourceClock51", "Frames"
            }) Check(binding.GetProperty(name).GetInt32() == row.GetProperty(name).GetInt32(),
                "Published source contact field " + name);
            Check(row.GetProperty("Actor").GetInt32() == 56 && row.GetProperty("Target").GetInt32() == 59 &&
                row.GetProperty("Action").GetInt32() == 49 && row.GetProperty("Rank").GetInt32() == 2 &&
                row.GetProperty("Modifier").GetInt32() == modifier && row.GetProperty("Frames").GetInt32() == length &&
                row.GetProperty("SourceClock4F").GetInt32() == 22746 &&
                row.GetProperty("SourceClock51").GetInt32() == 750 &&
                row.GetProperty("Flow14C7").GetInt32() == 0x40 &&
                !row.GetProperty("Air").GetBoolean() && row.GetProperty("BackgroundIndex").GetInt32() == 0 &&
                row.GetProperty("ActualObservedProfile").GetBoolean() == (hits == 0) &&
                row.GetProperty("VisualResultProjection").GetBoolean() == (hits != 0) &&
                !row.GetProperty("StatusAppliedInsideFilm").GetBoolean() &&
                row.GetProperty("OriginalImmediateResultMatchesNativeTrace").GetBoolean() &&
                row.GetProperty("OriginalImmediateCalculationCount").GetInt32() == 1,
                "Miss is actual and hit is the declared result-only projection at unchanged source clocks.");
            var clip = skills.Clips[clipIndex];
            var motion = row.GetProperty("MotionFields").Deserialize<PcMotionFrame[]>()!;
            var cues = row.GetProperty("Sounds").Deserialize<PcMotionCue[]>()!;
            var hashes = row.GetProperty("FrameHashes").Deserialize<string[]>()!;
            var draws = row.GetProperty("DrawComponents").EnumerateArray().ToArray();
            Check(clip.Motion.Frames.Length == length && hashes.Length == length && draws.Length == length &&
                clip.Motion.Frames.SequenceEqual(motion) && clip.Motion.Cues.SequenceEqual(cues),
                "Native motion, frame count and ordered cues equal independent source.");
            Check(PcOrdinaryBarrageContext.BodyImages(content.Data, clip, 59, 56),
                "Every visible actual fighter pose has its native atlas image.");
            Check(PcBattleAudioPlayback.Key(clip.Motion) == binding.GetProperty("FiniteCueKey").GetString(),
                "Finite cue clock matches the converter report without loading PCM.");

            for (var frame = 0; frame < length; frame++)
            {
                var draw = draws[frame];
                var components = draw.GetProperty("Components");
                Check(draw.GetProperty("SourceClock4F").GetInt32() == ((22746 + frame) & 65535) &&
                    draw.GetProperty("SourceClock51").GetInt32() == ((750 + frame) & 65535),
                    "Each independent drawing frame retains both actual entry clocks.");
                Check((components.GetProperty("PlayerPulse").GetInt32() & 127) == 0 &&
                    (components.GetProperty("EnemyPulse").GetInt32() & 127) == 0 &&
                    !components.GetProperty("AuxiliaryLanePresent").GetBoolean(),
                    "This composition qualification has uncharged bodies and no auxiliary body lane.");
                // The renderer accepts low3 bits for the body-palette clock.
                // Source4F itself remains22746 in the pinned independent proof.
                var pixels = PcResolvedSkillRenderer.Render(content, clip, frame, 59, 56, 0,
                    true, 0, 0, 22746 & 7);
                var actualHash = Hash(pixels);
                Check(actualHash == hashes[frame],
                    $"Native Psycho composition differs at h{hits}/r2/m{modifier}, clip{clipIndex}, " +
                    $"frame{frame}, expected{hashes[frame]}, actual{actualHash}.");
                frames++;
            }
            cases.Add(new
            {
                Actor = 56, Target = 59, Action = 49, Hits = hits, Rank = 2, Modifier = modifier,
                NativeClip = clipIndex, Frames = length, StrictNativeSourceFrames = length,
                ActualObservedProfile = hits == 0, VisualResultProjection = hits != 0,
                SourceClock4F = 22746, SourceClock51 = 750, BodyPalettePhase = 22746 & 7,
                OrderedCues = cues.Length
            });
        }
        Check(frames == 743, "All354 actual-miss and389 projected-hit frames pass native composition.");
        return new
        {
            Passed = true, Checks = checks, StrictNativeSourceFrames = frames, ResolvedComponentCases = cases,
            ContentSha256 = contentHash, LoadedContentIdentity = content.Identity,
            SourceProofSha256 = SourcePin, NativeContextSha256 = PacketPin,
            AppendReportSha256 = Hash(reportBytes), RetainedPayloadsVerifiedByPublisher = true,
            PublicGameplayCases = 0, RuntimeOwnerConnected = false, IndexedClockQualification = false,
            FinitePcmQualification = false, CapturedClockCompositionOnly = true,
            SourceCpuExecuted = false, GameplayOrRngEdited = false, EarnedCampaignCheckpoint = false
        };
    }
}
