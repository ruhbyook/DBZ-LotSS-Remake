using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

internal static class PcGroupedExplosionIndexedChecks
{
    private const string ActualSourcePin = "1FDDEEA09578038A1DD49644E11A3DF8E3A0471144BD7B50687842AE0C8BEB00";
    private const string ClockSourcePin = "FE3637A44D84227C4B7593AE05C0FA9BA063F9A6FB85109BFEC56F35F32FEA4C";
    private const string NativeContextPin = "264AE537AF43A7ED5C5BFEB314E1142CB465363CBB3DBB17CDD2EA678F213DDA";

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
            "The indexed check requires both actual contacts and declared clock projections.");
        Check(publication.GetProperty("Passed").GetBoolean() &&
            publication.GetProperty("ContentSha256").GetString() == FileHash(contentPath),
            "The publication does not own the supplied native content.");
        var bindings = publication.GetProperty("Contexts").EnumerateArray().ToArray();
        Check(bindings.Length == 2, "The actual two-contact component bindings changed.");
        var skills = content.Data.BattleArtwork!.Skills!;
        var palettes = skills.PaletteAnimations ?? throw new InvalidDataException("Missing indexed explosion data.");
        var rows = new List<object>();
        foreach (var source in actual.GetProperty("Cases").EnumerateArray()
            .Concat(clocks.GetProperty("Cases").EnumerateArray()))
        {
            var ordinal = source.GetProperty("GroupOrdinal").GetInt32();
            var binding = bindings.Single(row => row.GetProperty("GroupOrdinal").GetInt32() == ordinal);
            var index = binding.GetProperty("NativeClip").GetInt32();
            var target = source.GetProperty("Target").GetInt32();
            var arena = source.GetProperty("BackgroundIndex").GetInt32();
            var clock4F = source.GetProperty("SourceClock4F").GetInt32();
            var clock51 = source.GetProperty("SourceClock51").GetInt32();
            Check(source.GetProperty("Actor").GetInt32() == 14 && source.GetProperty("Action").GetInt32() == 28 &&
                source.GetProperty("RawHits").GetInt32() == 3 && source.GetProperty("Rank").GetInt32() == 2 &&
                target == (ordinal == 0 ? 9 : 1) && arena == 7 && palettes.HasClip(index),
                "An indexed source case changed its qualified body or component.");
            var clip = skills.Clips[index];
            var expected = source.GetProperty("FrameHashes").EnumerateArray().Select(value => value.GetString()!).ToArray();
            var motion = source.GetProperty("MotionFields").Deserialize<PcMotionFrame[]>()!;
            var cues = source.GetProperty("Sounds").Deserialize<PcMotionCue[]>()!;
            Check(clip.Motion.Frames.Length == expected.Length && motion.Length == expected.Length &&
                clip.Motion.Cues.SequenceEqual(cues), "The indexed component changed the finite picture or cue clock.");
            for (var frame = 0; frame < expected.Length; frame++)
            {
                var view = palettes.Frame(index, clock51 & 255, frame, clock4F & 7);
                Check(view.Motion == motion[frame], $"Indexed source motion differs at contact{ordinal}/clock{clock4F}/{clock51}/frame{frame}.");
                var pixels = PcResolvedSkillRenderer.Render(content, clip, frame, target, 14, arena,
                    true, 0, 0, clock4F & 7, view);
                Check(Hash(pixels) == expected[frame], $"Indexed source pixels differ at contact{ordinal}/clock{clock4F}/{clock51}/frame{frame}.");
                pictures++;
            }
            rows.Add(new { GroupOrdinal = ordinal, NativeClip = index, Target = target,
                SourceClock4F = clock4F, SourceClock51 = clock51, Frames = expected.Length,
                ScopeClockOnly = source.TryGetProperty("ScopeClockOnly", out var projected) && projected.GetBoolean(),
                FullNativeSourcePicturesEqual = true, NativeMotionEqual = true, CuesEqual = true });
        }
        Check(pictures == 3516 && rows.Count == 12, "The indexed native comparison omitted a source case.");
        return new { Passed = true, Checks = checks, StrictNativeSourceFrames = pictures,
            ActualContactFrames = 586, ClockOnlyFrames = 2930, Cases = rows,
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
