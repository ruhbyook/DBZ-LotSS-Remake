using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

// The independent source probe changes only the selected recipient identity.
// This test exercises the normal shared lookup and the existing native atlases.
internal static class PcGroupedExplosionBodyChecks
{
    private const string NativeContextPin = "264AE537AF43A7ED5C5BFEB314E1142CB465363CBB3DBB17CDD2EA678F213DDA";
    private const string ActualSourcePin = "1FDDEEA09578038A1DD49644E11A3DF8E3A0471144BD7B50687842AE0C8BEB00";
    private const string ClockSourcePin = "FE3637A44D84227C4B7593AE05C0FA9BA063F9A6FB85109BFEC56F35F32FEA4C";
    private const string ProjectionManifestPin = "F553323BA8DC5306434C80BA65F4A4AD074DA97BC78AD3275E13E08518EB301F";

    internal static object Run(PcContent content, string sourceProof)
    {
        var checks = 0;
        var pictures = 0;
        var rows = new List<object>();
        void Check(bool condition, string reason)
        {
            checks++;
            if (!condition) throw new InvalidDataException(reason);
        }

        var bytes = File.ReadAllBytes(sourceProof);
        var proofHash = Hash(bytes);
        using var document = JsonDocument.Parse(bytes);
        var proof = document.RootElement;
        Check(proof.GetProperty("Format").GetString() == "lotss-grouped-explosion-body-source-1" &&
            proof.GetProperty("Passed").GetBoolean() &&
            proof.GetProperty("ScopeBodyIdentityOnly").GetBoolean() &&
            !proof.GetProperty("NativePacketModified").GetBoolean() &&
            !proof.GetProperty("ActualNativeCastClaimed").GetBoolean() &&
            !proof.GetProperty("ActualProfilesRenderedAgain").GetBoolean(),
            "Expected the declared two-recipient independent source projection.");
        Check(proof.GetProperty("NativeContextSha256").GetString() == NativeContextPin &&
            proof.GetProperty("RetainedActualProof").GetProperty("Sha256").GetString() == ActualSourcePin &&
            proof.GetProperty("RetainedClockProof").GetProperty("Sha256").GetString() == ClockSourcePin &&
            proof.GetProperty("BodyProjectionManifestSha256").GetString() == ProjectionManifestPin &&
            proof.GetProperty("SourceCases").GetInt32() == 2 &&
            proof.GetProperty("DeterministicRepeats").GetInt32() == 2 &&
            proof.GetProperty("RequestedProjectedCases").GetInt32() == 2 &&
            proof.GetProperty("NativeLibraryCalls").GetInt32() == 0 &&
            !proof.GetProperty("OriginalCpuExecuted").GetBoolean() &&
            proof.GetProperty("Failures").GetArrayLength() == 0,
            "The source projection must retain its actual input, original calculation and deterministic repeats.");

        var cases = proof.GetProperty("Cases").EnumerateArray().ToArray();
        var comparisons = proof.GetProperty("ReuseComparisons").EnumerateArray().ToArray();
        Check(cases.Length == 2 && comparisons.Length == 2 &&
            cases.Select(row => row.GetProperty("GroupOrdinal").GetInt32()).Order().SequenceEqual(new[] { 0, 1 }) &&
            comparisons.All(row => row.GetProperty("Passed").GetBoolean()),
            "Both projected recipients must preserve the retained nonbody/caster source components.");

        var skills = content.Data.BattleArtwork?.Skills
            ?? throw new InvalidDataException("Missing native skill bank.");
        var palettes = skills.PaletteAnimations
            ?? throw new InvalidDataException("Missing native indexed explosion components.");
        for (var ordinal = 0; ordinal < 2; ordinal++)
        {
            var source = cases.Single(row => row.GetProperty("GroupOrdinal").GetInt32() == ordinal);
            var target = ordinal == 0 ? 0 : 10;
            var retainedTarget = ordinal == 0 ? 9 : 1;
            var expectedFrames = ordinal == 0 ? 461 : 125;
            var comparison = comparisons.Single(row => row.GetProperty("GroupOrdinal").GetInt32() == ordinal);
            var projection = source.GetProperty("BodyProjection");
            Check(source.GetProperty("Actor").GetInt32() == 14 &&
                source.GetProperty("Action").GetInt32() == 28 &&
                source.GetProperty("Target").GetInt32() == target &&
                source.GetProperty("RawHits").GetInt32() == 3 &&
                source.GetProperty("Rank").GetInt32() == 2 &&
                source.GetProperty("Modifier").GetInt32() == 0 &&
                source.GetProperty("RawDamage").GetInt32() == 21 &&
                source.GetProperty("GroupCount").GetInt32() == 2 &&
                source.GetProperty("PlayerIndex").GetInt32() == ordinal &&
                source.GetProperty("EnemyIndex").GetInt32() == 0 &&
                source.GetProperty("Map").GetInt32() == 5 &&
                source.GetProperty("Flags").GetInt32() == 0 &&
                !source.GetProperty("Air").GetBoolean() &&
                source.GetProperty("Encounter").GetInt32() == 20 &&
                source.GetProperty("BackgroundIndex").GetInt32() == 7 &&
                source.GetProperty("SourceClock4F").GetInt32() == 0 &&
                source.GetProperty("SourceClock51").GetInt32() == 0 &&
                source.GetProperty("OriginalImmediateCalculationCount").GetInt32() == 1 &&
                source.GetProperty("OriginalImmediateResultMatchesNativeTrace").GetBoolean(),
                "Projected body roles, once-calculated H3/R2 result or captured zero clocks changed.");
            Check(source.GetProperty("ScopeBodyIdentityOnly").GetBoolean() &&
                projection.GetProperty("OriginalRecipient").GetInt32() == retainedTarget &&
                projection.GetProperty("ProjectedRecipient").GetInt32() == target &&
                projection.GetProperty("NumericWorkingRecordFieldsUnchanged").GetBoolean() &&
                !projection.GetProperty("NativePacketModified").GetBoolean() &&
                !projection.GetProperty("ActualNativeCastClaimed").GetBoolean() &&
                comparison.GetProperty("OriginalRecipient").GetInt32() == retainedTarget &&
                comparison.GetProperty("ProjectedRecipient").GetInt32() == target,
                "The projected source identity must remain explicit.");

            var context = PcGroupedExplosionContext.Create(3, 2, 0, ordinal, 2,
                source.GetProperty("PlayerIndex").GetInt32());
            var shared = PcGroupedExplosionContext.SharedLookup(14, target, true, false, 0, 28, 3, context);
            Check(shared.HasValue && shared.Value.Recipient == retainedTarget &&
                PcGroupedExplosionContext.Bodies(content.Data, 14, target),
                "The actual projected recipient must use the source-defined normal body class.");
            var selected = skills.Find(14, 28, true, false, 0, 3, context,
                PcGroupedExplosionContext.Scene, target);
            var retained = skills.Find(14, 28, true, false, 0, 3,
                shared!.Value.Context, PcGroupedExplosionContext.Scene, retainedTarget);
            Check(selected.HasValue && selected == retained && palettes.HasClip(selected.Value),
                "Actual-recipient lookup must resolve the existing first/rest indexed clip.");
            var index = selected!.Value;
            var clip = skills.Clips[index];
            Check(PcOrdinaryBarrageContext.BodyImages(content.Data, clip, target, 14),
                "The selected clip must bind existing actual-recipient and Nappa body images.");

            var hashes = source.GetProperty("FrameHashes").EnumerateArray()
                .Select(value => value.GetString()!).ToArray();
            var sourceHashes = source.GetProperty("SourceFrameHashes").EnumerateArray()
                .Select(value => value.GetString()!).ToArray();
            var motion = source.GetProperty("MotionFields").Deserialize<PcMotionFrame[]>()!;
            var cues = source.GetProperty("Sounds").Deserialize<PcMotionCue[]>()!;
            var draws = source.GetProperty("DrawComponents").EnumerateArray().ToArray();
            Check(source.GetProperty("Frames").GetInt32() == expectedFrames &&
                hashes.Length == expectedFrames && sourceHashes.SequenceEqual(hashes) &&
                motion.Length == expectedFrames && draws.Length == expectedFrames &&
                source.GetProperty("DrawGeometryPaletteHashes").GetArrayLength() == expectedFrames &&
                clip.Motion.Frames.Length == expectedFrames && clip.Motion.Cues.SequenceEqual(cues),
                "The existing indexed clip must preserve source duration, geometry coverage and ordered cues.");

            for (var frame = 0; frame < expectedFrames; frame++)
            {
                var components = draws[frame].GetProperty("Components");
                Check((components.GetProperty("PlayerPulse").GetInt32() & 127) == 0 &&
                    (components.GetProperty("EnemyPulse").GetInt32() & 127) == 0,
                    "The projected source bodies must retain the admitted uncharged palettes.");
                var view = palettes.Frame(index, 0, frame, 0);
                Check(view.Motion == motion[frame],
                    $"Shared source motion differs at ordinal{ordinal}/target{target}/frame{frame}.");
                var pixels = PcResolvedSkillRenderer.Render(content, clip, frame, target, 14, 7,
                    true, 0, 0, 0, view);
                var actualHash = Hash(pixels);
                Check(actualHash == hashes[frame],
                    $"Shared native body raster differs at ordinal{ordinal}/target{target}/clip{index}/frame{frame}: " +
                    $"expected{hashes[frame]}, actual{actualHash}.");
                pictures++;
            }
            rows.Add(new
            {
                GroupOrdinal = ordinal, GroupCount = 2, Actor = 14, Target = target,
                PhysicalTarget = ordinal, NativeClip = index, RetainedRecipient = retainedTarget,
                Frames = expectedFrames, StrictNativeSourceFrames = expectedFrames,
                SourceClock4F = 0, SourceClock51 = 0, SharedLookupUsed = true,
                FullNativeSourcePicturesEqual = true, NativeMotionEqual = true, CuesEqual = true,
                ActualNativeCastClaimed = false
            });
        }
        Check(pictures == 586 && rows.Count == 2, "The two recipient source witnesses must cover every native picture.");
        return new
        {
            Passed = true, Checks = checks, StrictNativeSourceFrames = pictures,
            SourceProofSha256 = proofHash, NativeContextSha256 = NativeContextPin,
            RetainedActualSourceSha256 = ActualSourcePin, RetainedClockSourceSha256 = ClockSourcePin,
            LoadedContentIdentity = content.Identity, Cases = rows,
            SourceOnlyIdentityProjections = 2, NativeBodyIdentityBindings = 2,
            OldCatalogueFramesRenderedAgain = 0, AdditionalEntryClockPhasesRendered = 0,
            WholeFrameAliasClaimed = false, PublicGameplayCases = 0,
            GameplayOrRngEdited = false, EarnedCampaignCheckpoint = false,
            ActualPlayerFilesTouched = false, GameWindowOpened = false, AudioDeviceOpened = false,
            OriginalCpuExecuted = false, FullCampaignAccepted = false
        };
    }

    private static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
}
