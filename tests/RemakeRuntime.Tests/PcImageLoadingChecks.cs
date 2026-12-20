using System.Collections;
using System.Diagnostics;
using System.Reflection;
using System.Text.Json;
using System.Security.Cryptography;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeRuntime.Tests;

public static class PcImageLoadingChecks
{
    public static object Run(string archivePath, bool validateImagePixels = true)
    {
        var checks = 0;
        void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidDataException(message);
            checks++;
        }
        // Exercise escaped '+' bytes, other legal JSON escapes, padding,
        // invalid input, and the pooled buffer path on byte arrays of several sizes.
        var options = (JsonSerializerOptions)typeof(PcContent)
            .GetField("DocumentJsonOptions", BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null)!;
        foreach (var size in new[] { 15, 4096, 4097, 244736 })
        {
            var bytes = Enumerable.Repeat((byte)251, size).ToArray();
            var quoted = "\"" + Convert.ToBase64String(bytes).Replace("+", "\\u002B") + "\"";
            Check(bytes.SequenceEqual(JsonSerializer.Deserialize<byte[]>(quoted, options)!),
                "Packed artwork bytes changed after unescaping.");
            Check(bytes.SequenceEqual(JsonSerializer.Deserialize<byte[]>(quoted.Replace("/", "\\/"), options)!),
                "Alternative valid JSON escapes must still decode.");
        }
        try
        {
            JsonSerializer.Deserialize<byte[]>("\"\\u002B" + new string('A', 5000) + "%\"", options);
            throw new InvalidDataException("Malformed escaped base64 was accepted.");
        }
        catch (JsonException) { checks++; }

        // A plus may straddle a read-ahead boundary. Literal backslashes
        // and escaped text must round-trip, and the digest is of the raw file.
        var streamType = typeof(PcContent).GetNestedType("DocumentReadStream", BindingFlags.NonPublic)!;
        for (int split = 0; split <= 6; split++)
        {
            string[] values = [new string('A', 1024 * 1024 - 2 - split) + "+++", @"\u002B", @"\\+", "e+E+", "test + end"];
            var raw = JsonSerializer.SerializeToUtf8Bytes(values);
            using var input = new MemoryStream(raw);
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            using var filtered = (Stream)Activator.CreateInstance(streamType, input, hash, raw.Length)!;
            Check(JsonSerializer.Deserialize<string[]>(filtered, options)!.SequenceEqual(values),
                "Document changed escaped strings at a block boundary.");
            Check(hash.GetHashAndReset().SequenceEqual(SHA256.HashData(raw)), "Document identity changed.");
        }

        var allocatedBefore = GC.GetTotalAllocatedBytes(precise: true);
        var timer = Stopwatch.StartNew();
        using var content = new PcContent(archivePath, validateImagePixels: validateImagePixels, deferAnimations: !validateImagePixels);
        timer.Stop();
        var constructorAllocated = GC.GetTotalAllocatedBytes(precise: true) - allocatedBefore;
        using var process = Process.GetCurrentProcess();
        process.Refresh();
        var workingSetAtLoad = process.WorkingSet64;
        var cache = (IDictionary)typeof(PcContent).GetField("pixels", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(content)!;
        Check(cache.Count == 0, "Constructor validates all original images without retaining their RGBA arrays.");
        var identity = content.Identity;
        foreach (var image in content.Data.Images.Take(3))
        {
            var pixels = content.Pixels(image.Id);
            Check(pixels.Length == checked(image.Width * image.Height * 4) &&
                Convert.ToHexString(SHA256.HashData(pixels)).Equals(image.Sha256, StringComparison.OrdinalIgnoreCase),
                "First use returns the qualified original pixels.");
            Check(ReferenceEquals(pixels, content.Pixels(image.Id)), "Repeated use retains the same caller-visible byte array.");
            var first = pixels[0];
            try
            {
                pixels[0] ^= 1;
                Check(content.Pixels(image.Id)[0] == pixels[0], "The existing mutable byte-array cache contract is retained.");
            }
            finally { pixels[0] = first; }
        }
        Check(cache.Count == 3, "Only the three requested image arrays have been materialized.");
        var index = content.Data.Images.Count - 1;
        var original = content.Data.Images[index];
        try
        {
            content.Data.Images[index] = original with
            {
                Entry = "test-only-missing-entry.rgba", Sha256 = new string('0', 64), Priority = [255]
            };
            var retained = content.Pixels(original.Id);
            Check(Convert.ToHexString(SHA256.HashData(retained)).Equals(original.Sha256, StringComparison.OrdinalIgnoreCase),
                "An original id keeps its original eager-cache bytes after offline catalogue metadata edits.");
        }
        finally { content.Data.Images[index] = original; }
        var extra = original with { Id = original.Id + "/image-loading-check" };
        content.Data.Images.Add(extra);
        try
        {
            Check(content.Pixels(extra.Id).AsSpan().SequenceEqual(content.Pixels(original.Id)),
                "An appended id still follows the existing first-use image validation path.");
        }
        finally { content.Data.Images.RemoveAt(content.Data.Images.Count - 1); }
        Check(content.Identity == identity, "The qualified content identity is unchanged by pixel loading.");
        var skillHashes = new List<object>();
        if (content.Data.BattleArtwork?.Skills is { Clips.Length: > 0 } skills)
        {
            var loaded = typeof(PcSkillClip).GetProperty("IsMaterialized", BindingFlags.Instance | BindingFlags.NonPublic)!;
            if (!validateImagePixels)
                Check(skills.Clips.Any(clip => !(bool)loaded.GetValue(clip)!),
                    "Normal startup retains packed variants for first use while validating required scene metadata.");
            if (!validateImagePixels && skills.PaletteAnimations is { } paletteArt)
            {
                var before = paletteArt.Clips.Select(item => (bool)loaded.GetValue(skills.Clips[item.Clip])!).ToArray();
                PcSkillPaletteData.Validate(content.Data);
                Check(before.SequenceEqual(paletteArt.Clips.Select(item => (bool)loaded.GetValue(skills.Clips[item.Clip])!)),
                    "Palette validation preserves first-use base clips while checking their authenticated durations.");
            }
            foreach (var at in new[] { 0, skills.Clips.Length / 2, skills.Clips.Length - 1 }.Distinct())
            {
                var clip = skills.Clips[at];
                var hash = Convert.ToHexString(SHA256.HashData(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(clip)));
                Check(ReferenceEquals(clip.Motion, clip.Motion) && ReferenceEquals(clip.Effects, clip.Effects),
                    "Individual loaded clips retain stable caller-visible arrays and objects.");
                var originalFrame = clip.Motion.Frames[0];
                try
                {
                    clip.Motion.Frames[0] = originalFrame with { LeftX = originalFrame.LeftX + 1 };
                    Check(clip.Motion.Frames[0].LeftX == originalFrame.LeftX + 1,
                        "First-use clip loading preserves the existing mutable frame contract.");
                }
                finally { clip.Motion.Frames[0] = originalFrame; }
                skillHashes.Add(new { Clip = at, Sha256 = hash, Frames = clip.Motion.Frames.Length });
            }
        }
        return new
        {
            Passed = true, Checks = checks, content.Identity, SelectedSkillHashes = skillHashes,
            ImageCount = content.Data.Images.Count,
            OriginalRgbaBytes = content.Data.Images.Sum(image => (long)image.Width * image.Height * 4),
            CachedImageCount = cache.Count, ConstructorMilliseconds = timer.ElapsedMilliseconds,
            ConstructorAllocatedBytes = constructorAllocated, WorkingSetAtLoad = workingSetAtLoad,
            UpfrontImageValidation = validateImagePixels, ImageIntegrityCheckedOnUse = !validateImagePixels, MeasuredProcess = Environment.ProcessId,
            SourceOrRasterCatalogueReplayed = false
        };
    }

    // Exercise both the previous compact pack and the current on-demand
    // renderer. Source hashes alone would miss misplaced or reversed parts.
    public static object CompareAnimations(string previous, string current)
    {
        using var baseline = new PcContent(previous, validateImagePixels: false, deferAnimations: true);
        using var candidate = new PcContent(current, validateImagePixels: false, deferAnimations: true);
        if (baseline.Identity != candidate.Identity) throw new InvalidDataException("Save identity changed.");

        var actors = new Dictionary<int, List<int>>();
        int checkedPoses = 0;
        foreach (var image in baseline.Data.Images)
        {
            bool fighter = image.Id.StartsWith("actors/", StringComparison.Ordinal);
            if (!fighter && !image.Id.StartsWith("field/player/", StringComparison.Ordinal) &&
                !image.Id.StartsWith("field/npc/", StringComparison.Ordinal)) continue;
            var other = candidate.Image(image.Id);
            if (image.Width != other.Width || image.Height != other.Height ||
                image.OriginX != other.OriginX || image.OriginY != other.OriginY ||
                !image.Priority.AsSpan().SequenceEqual(other.Priority) ||
                !image.Columns.AsSpan().SequenceEqual(other.Columns) ||
                !baseline.Pixels(image.Id).AsSpan().SequenceEqual(candidate.Pixels(image.Id)))
                throw new InvalidDataException("Character pixels or masks changed: " + image.Id);
            checkedPoses++;
            if (!fighter) continue;
            var fields = image.Id.Split('/');
            int pose = int.Parse(fields[2]);
            if (!actors.ContainsKey(pose)) actors.Add(pose, []);
            actors[pose].Add(int.Parse(fields[1]));
        }

        var original = baseline.Data.BattleArtwork!.Skills!.Clips;
        var packed = candidate.Data.BattleArtwork!.Skills!.Clips;
        if (packed.Length != original.Length) throw new InvalidDataException("Attack count changed.");
        using var digest = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        int frames = 0, visible = 0;
        int Actor(int pose, byte columns, int seed)
        {
            if (columns == 0) return 0;
            var ids = actors[pose];
            return ids[seed % ids.Count];
        }
        foreach (int i in Enumerable.Range(0, 40).Select(n => n * (packed.Length - 1) / 39))
        {
            var a = original[i];
            var b = packed[i];
            int length = a.Motion.Frames.Length;
            if (!a.Motion.Frames.SequenceEqual(b.Motion.Frames) || !a.Motion.Cues.SequenceEqual(b.Motion.Cues))
                throw new InvalidDataException("Motion or sound clock changed: " + i);
            foreach (int f in new[] { 0, 1, length / 4, length / 2, length * 3 / 4, length - 1 }.Distinct().Where(f => f < length))
            {
                var motion = a.Motion.Frames[f];
                var art = a.Visuals.Frames[f];
                var left = Actor(motion.LeftPose, art.LeftColumns, i);
                var right = Actor(motion.RightPose, art.RightColumns, i + 1);
                var expected = PcResolvedSkillRenderer.Render(baseline, a, f, left, right, 0);
                var actual = PcResolvedSkillRenderer.Render(candidate, b, f, left, right, 0);
                if (!expected.AsSpan().SequenceEqual(actual))
                    throw new InvalidDataException($"Changed battle pixels at clip {i}, frame {f}.");
                digest.AppendData(actual);
                frames++;
                if ((art.LeftColumns | art.RightColumns) != 0) visible++;
            }
        }
        if (visible == 0 || checkedPoses == 0) throw new InvalidDataException("No actor samples.");
        return new { Passed = true, checkedPoses, frames, visible, RenderSha256 = Convert.ToHexString(digest.GetHashAndReset()) };
    }
}
