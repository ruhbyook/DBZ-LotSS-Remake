using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

// Component-only acceptance of the two independently qualified actual contacts.
// Public gameplay ownership, saved futures and other clock phases are separate.
internal static class PcGroupedExplosionComponentChecks
{
    private const string SourcePin = "1FDDEEA09578038A1DD49644E11A3DF8E3A0471144BD7B50687842AE0C8BEB00";
    private const string ContextPin = "264AE537AF43A7ED5C5BFEB314E1142CB465363CBB3DBB17CDD2EA678F213DDA";

    internal static object Run(PcContent content, string contentPath,
        string sourceProof, string publicationManifest)
    {
        var checks = 0;
        var frames = 0;
        var rows = new List<object>();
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
        var manifestBytes = File.ReadAllBytes(publicationManifest);
        Check(Hash(sourceBytes) == SourcePin, "Exact retained two-contact independent source proof.");
        using var sourceDocument = JsonDocument.Parse(sourceBytes);
        using var publicationDocument = JsonDocument.Parse(manifestBytes);
        var source = sourceDocument.RootElement;
        var publication = publicationDocument.RootElement;
        Check(source.GetProperty("Format").GetString() == "lotss-grouped-explosion-source-1" &&
            source.GetProperty("Passed").GetBoolean() &&
            source.GetProperty("SourceCases").GetInt32() == 2 &&
            source.GetProperty("DeterministicRepeats").GetInt32() == 2 &&
            source.GetProperty("NativeLibraryCalls").GetInt32() == 0 &&
            !source.GetProperty("OriginalCpuExecuted").GetBoolean() &&
            source.GetProperty("NativeContextSha256").GetString() == ContextPin,
            "Actual Nappa28 source calculation and deterministic movie qualification.");
        Check(publication.GetProperty("Passed").GetBoolean() &&
            publication.GetProperty("SourceProofSha256").GetString() == SourcePin &&
            publication.GetProperty("NativeContextSha256").GetString() == ContextPin,
            "Publication binds the exact independent source and actual public contact packet.");
        var contentHash = FileHash(contentPath);
        Check(publication.GetProperty("ContentSha256").GetString() == contentHash,
            "Publication owns the supplied native archive.");
        // The publisher already byte-compares old clip/track/image metadata and
        // old payload entries. Consume that result without rescanning PNGs.
        foreach (var property in new[]
        {
            "OldAnimationPayloadPreserved", "ExistingOwnerTracksPreserved",
            "ExistingPalettePayloadPreserved", "ExistingMasksPreserved"
        })
            Check(publication.GetProperty(property).GetBoolean(), "Publisher prefix retention failed: " + property);
        var contexts = publication.GetProperty("Contexts").EnumerateArray().ToArray();
        var cases = source.GetProperty("Cases").EnumerateArray().ToArray();
        Check(contexts.Length == 2 && cases.Length == 2 &&
            contexts.Select(row => row.GetProperty("GroupOrdinal").GetInt32()).Order().SequenceEqual(new[] { 0, 1 }),
            "Exactly one binding for each actual first/rest contact.");
        var skills = content.Data.BattleArtwork!.Skills!;
        for (var ordinal = 0; ordinal < 2; ordinal++)
        {
            var target = ordinal == 0 ? 9 : 1;
            var expectedCount = ordinal == 0 ? 461 : 125;
            var binding = contexts.Single(row => row.GetProperty("GroupOrdinal").GetInt32() == ordinal);
            var actual = cases.Single(row => row.GetProperty("GroupOrdinal").GetInt32() == ordinal);
            var nativeClip = binding.GetProperty("NativeClip").GetInt32();
            Check(binding.GetProperty("Actor").GetInt32() == 14 &&
                binding.GetProperty("Target").GetInt32() == target &&
                binding.GetProperty("Action").GetInt32() == 28 &&
                binding.GetProperty("Enemy").GetBoolean() &&
                binding.GetProperty("GroupCount").GetInt32() == 2 &&
                binding.GetProperty("PlayerIndex").GetInt32() == ordinal &&
                binding.GetProperty("EnemyIndex").GetInt32() == 0 &&
                binding.GetProperty("Formation").GetInt32() == 0 &&
                binding.GetProperty("SourceClock4F").GetInt32() == 0 &&
                binding.GetProperty("SourceClock51").GetInt32() == 0,
                "Binding preserves the actual body roles, physical slots and captured clocks.");
            foreach (var name in new[] { "RawHits", "Rank", "Modifier", "RawDamage", "Latch", "Staged", "Flow14C7" })
                Check(binding.GetProperty(name).GetInt32() == actual.GetProperty(name).GetInt32(),
                    "Binding changed actual source contact field " + name);
            Check(actual.GetProperty("Target").GetInt32() == target &&
                actual.GetProperty("BackgroundIndex").GetInt32() == 7 &&
                actual.GetProperty("Frames").GetInt32() == expectedCount &&
                actual.GetProperty("OriginalImmediateResultMatchesNativeTrace").GetBoolean() &&
                actual.GetProperty("OriginalImmediateCalculationCount").GetInt32() == 1,
                "The actual target, arena and once-calculated source result remain qualified.");
            Check(nativeClip >= publication.GetProperty("OldClips").GetInt32() && nativeClip < skills.Clips.Length,
                "The assigned component clip is appended after the retained clip prefix.");
            var clip = skills.Clips[nativeClip];
            var motion = JsonSerializer.Deserialize<PcMotionFrame[]>(actual.GetProperty("MotionFields").GetRawText())!;
            var cues = JsonSerializer.Deserialize<PcMotionCue[]>(actual.GetProperty("Sounds").GetRawText())!;
            var hashes = actual.GetProperty("FrameHashes").EnumerateArray().Select(row => row.GetString()).ToArray();
            var components = actual.GetProperty("DrawComponents").EnumerateArray().ToArray();
            Check(clip.Motion.Frames.Length == expectedCount && hashes.Length == expectedCount &&
                components.Length == expectedCount && binding.GetProperty("Frames").GetInt32() == expectedCount &&
                clip.Motion.Frames.SequenceEqual(motion) && clip.Motion.Cues.SequenceEqual(cues),
                "Assigned component motion, finite duration and ordered cues equal the original source.");
            for (var frame = 0; frame < expectedCount; frame++)
            {
                var sourceComponents = components[frame].GetProperty("Components");
                Check((sourceComponents.GetProperty("PlayerPulse").GetInt32() & 127) == 0 &&
                    (sourceComponents.GetProperty("EnemyPulse").GetInt32() & 127) == 0,
                    "This actual component proof has uncharged source body palettes.");
                var pixels = PcResolvedSkillRenderer.Render(content, clip, frame, target, 14, 7);
                var hash = Hash(pixels);
                Check(hash == hashes[frame],
                    $"Native grouped component raster differs: ordinal{ordinal}, target{target}, clip{nativeClip}, " +
                    $"frame{frame}, expected{hashes[frame]}, actual{hash}.");
                frames++;
            }
            rows.Add(new
            {
                GroupOrdinal = ordinal, GroupCount = 2, Actor = 14, Target = target,
                PlayerIndex = ordinal, EnemyIndex = 0, NativeClip = nativeClip,
                Frames = expectedCount, StrictNativeSourceFrames = expectedCount,
                OrderedCues = cues.Length, SourceClock4F = 0, SourceClock51 = 0
            });
        }
        Check(frames == 586, "Every actual first/rest source picture is rendered by the native component binder.");
        return new
        {
            Passed = true, Checks = checks, StrictNativeSourceFrames = frames,
            SourceProofSha256 = SourcePin, NativeContextSha256 = ContextPin,
            ContentSha256 = contentHash, LoadedContentIdentity = content.Identity,
            PublicationManifestSha256 = Hash(manifestBytes), ResolvedComponentCases = rows,
            RetainedPayloadsVerifiedByPublisher = true, OldCatalogueFramesRenderedAgain = 0,
            PublicGameplayCases = 0, RuntimeOwnerConnected = false,
            CapturedClockComponentOnly = true, AllEntryClockPhasesQualified = false,
            SourceCpuExecuted = false, GameplayOrRngEdited = false, EarnedCampaignCheckpoint = false
        };
    }
}
