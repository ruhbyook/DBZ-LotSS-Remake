using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

internal static class PcPsychoBeamIndexedChecks
{
    private const string ActualSourcePin = "7A08A14E1EB47630DD18A0DDDD4D79D8A7C7AC8CA77DBC97F8B4F5E2056A07AC";
    private const string ClockSourcePin = "52D526E0DF9B3B16EC5D0684DB30084520F475EC1C60673E4C4805B9C1B89F7B";
    private const string NativeContextPin = "38E26599B3746DF61637E5BD92CD97E36D1DE678D2FB661AD447446C85303D7D";

    internal static object Run(PcContent content, string contentPath, string actualSource,
        string clockSource, string publicationManifest)
    {
        var checks = 0;
        var pictures = 0;
        void Check(bool condition, string reason)
        {
            checks++;
            if (!condition) throw new InvalidDataException(reason);
        }
        var actualBytes = File.ReadAllBytes(actualSource);
        var clockBytes = File.ReadAllBytes(clockSource);
        Check(Hash(actualBytes) == ActualSourcePin && Hash(clockBytes) == ClockSourcePin,
            "The independently qualified source receipts changed.");
        using var actualDocument = JsonDocument.Parse(actualBytes);
        using var clockDocument = JsonDocument.Parse(clockBytes);
        using var publicationDocument = JsonDocument.Parse(File.ReadAllBytes(publicationManifest));
        var actual = actualDocument.RootElement;
        var clocks = clockDocument.RootElement;
        var publication = publicationDocument.RootElement;
        Check(actual.GetProperty("Passed").GetBoolean() && actual.GetProperty("SourceCases").GetInt32() == 2 &&
            actual.GetProperty("NativeContextSha256").GetString() == NativeContextPin &&
            clocks.GetProperty("Passed").GetBoolean() && clocks.GetProperty("ScopeClockOnly").GetBoolean() &&
            clocks.GetProperty("SourceCases").GetInt32() == 10 &&
            clocks.GetProperty("NativeContextSha256").GetString() == NativeContextPin,
            "The indexed check requires the actual miss and declared hit profile and declared clock projections.");
        Check(publication.GetProperty("Passed").GetBoolean() &&
            publication.GetProperty("ContentSha256").GetString() == FileHash(contentPath),
            "The publication does not own the supplied native content.");
        var bindings = publication.GetProperty("Contexts").EnumerateArray().ToArray();
        Check(bindings.Length == 2, "The two outcome component bindings changed.");
        var skills = content.Data.BattleArtwork!.Skills!;
        var palettes = skills.PaletteAnimations ?? throw new InvalidDataException("Missing indexed Psycho data.");
        var rows = new List<object>();
        foreach (var source in actual.GetProperty("Cases").EnumerateArray()
            .Concat(clocks.GetProperty("Cases").EnumerateArray()))
        {
            var hits = source.GetProperty("Hits").GetInt32();
            var binding = bindings.Single(row => row.GetProperty("Hits").GetInt32() == hits);
            var index = binding.GetProperty("NativeClip").GetInt32();
            var target = source.GetProperty("Target").GetInt32();
            var arena = source.GetProperty("BackgroundIndex").GetInt32();
            var clock4F = source.GetProperty("SourceClock4F").GetInt32();
            var clock51 = source.GetProperty("SourceClock51").GetInt32();
            Check(source.GetProperty("Actor").GetInt32() == 56 && source.GetProperty("Action").GetInt32() == 49 &&
                hits is 0 or 1 && source.GetProperty("Rank").GetInt32() == 2 &&
                source.GetProperty("Modifier").GetInt32() == (hits == 0 ? 1 : 0) &&
                target == 59 && arena == 0 && palettes.HasClip(index),
                "An indexed source case changed its qualified body or component.");
            var clip = skills.Clips[index];
            Check(PcOrdinaryBarrageContext.BodyImages(content.Data, clip, 59, 56), "Actual native body atlas poses remain available.");
            var expected = source.GetProperty("FrameHashes").EnumerateArray().Select(value => value.GetString()!).ToArray();
            var motion = source.GetProperty("MotionFields").Deserialize<PcMotionFrame[]>()!;
            var cues = source.GetProperty("Sounds").Deserialize<PcMotionCue[]>()!;
            Check(clip.Motion.Frames.Length == expected.Length && motion.Length == expected.Length &&
                clip.Motion.Cues.SequenceEqual(cues), "The indexed component changed the finite picture or cue clock.");
            for (var frame = 0; frame < expected.Length; frame++)
            {
                var view = palettes.Frame(index, clock51 & 255, frame, clock4F & 7);
                Check(view.Motion == motion[frame], $"Indexed source motion differs at profile{hits}/clock{clock4F}/{clock51}/frame{frame}.");
                var pixels = PcResolvedSkillRenderer.Render(content, clip, frame, target, 56, arena,
                    true, 0, 0, clock4F & 7, view);
                Check(Hash(pixels) == expected[frame], $"Indexed source pixels differ at profile{hits}/clock{clock4F}/{clock51}/frame{frame}.");
                pictures++;
            }
            rows.Add(new { Hits = hits, NativeClip = index, Target = target,
                SourceClock4F = clock4F, SourceClock51 = clock51, Frames = expected.Length,
                ActualObservedProfile = source.GetProperty("ActualObservedProfile").GetBoolean(),
                VisualResultProjection = source.GetProperty("VisualResultProjection").GetBoolean(),
                ScopeClockOnly = source.TryGetProperty("ScopeClockOnly", out var projected) && projected.GetBoolean(),
                FullNativeSourcePicturesEqual = true, NativeMotionEqual = true, CuesEqual = true });
        }
        Check(pictures == 4458 && rows.Count == 12, "The indexed native comparison omitted a source case.");
        return new { Passed = true, Checks = checks, StrictNativeSourceFrames = pictures,
            ActualAndResultProjectionFrames = 743, ClockOnlyFrames = 3715, Cases = rows,
            ActualSourceSha256 = ActualSourcePin, ClockSourceSha256 = ClockSourcePin,
            ContentSha256 = FileHash(contentPath), NoOldPictureCatalogueReplayed = true,
            ActualPlayerFilesTouched = false, GameWindowOpened = false, AudioDeviceOpened = false,
            OriginalCpuExecuted = false, FullCampaignAccepted = false };
    }

    private static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
    private static string FileHash(string path)
    {
        using var input = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(input));
    }
}
