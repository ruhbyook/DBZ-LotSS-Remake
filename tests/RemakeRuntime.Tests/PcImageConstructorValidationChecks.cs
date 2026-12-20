using System.IO.Compression;
using System.Security.Cryptography;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeRuntime.Tests;

public static class PcImageConstructorValidationChecks
{
    private static string Sha(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream));
    }

    private static byte[] ReadEntry(ZipArchive archive, string name)
    {
        var entry = archive.GetEntry(name) ?? throw new InvalidDataException("Missing test entry " + name);
        using var input = entry.Open();
        using var output = new MemoryStream();
        input.CopyTo(output);
        return output.ToArray();
    }

    public static object Run(string sourceArchive, string freshDirectory)
    {
        var checks = 0;
        var constructorRefusals = 0;
        void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidDataException(message);
            checks++;
        }
        var source = Path.GetFullPath(sourceArchive);
        var output = Path.GetFullPath(freshDirectory);
        if (Directory.Exists(output) || File.Exists(output))
            throw new IOException("Choose a fresh developer-only corruption output directory.");
        var sourceHash = Sha(source);
        PcImage selected;
        string firstAffectedId;
        string originalIdentity;
        using (var valid = new PcContent(source, intermediateFormat: 25))
        {
            Check(valid.Data.Images.Count > 0, "The retained format25 predecessor has an image catalogue.");
            selected = valid.Data.Images[^1];
            firstAffectedId = valid.Data.Images.First(image => image.Entry == selected.Entry).Id;
            originalIdentity = valid.Identity;
        }
        byte[] originalGame;
        byte[] originalPixels;
        string[] originalEntries;
        using (var archive = ZipFile.OpenRead(source))
        {
            originalGame = ReadEntry(archive, "game.json");
            originalPixels = ReadEntry(archive, selected.Entry);
            originalEntries = archive.Entries.Select(entry => entry.FullName).Order(StringComparer.Ordinal).ToArray();
        }
        Check(originalPixels.Length == checked(selected.Width * selected.Height * 4) && originalPixels.Length > 0 &&
            Convert.ToHexString(SHA256.HashData(originalPixels)).Equals(selected.Sha256, StringComparison.OrdinalIgnoreCase),
            "The last catalogue image has its qualified original dimensions and payload.");
        Directory.CreateDirectory(output);
        var missingPath = Path.Combine(output, "missing-image.pcdata");
        var changedPath = Path.Combine(output, "changed-image.pcdata");
        File.Copy(source, missingPath);
        File.Copy(source, changedPath);
        using (var archive = ZipFile.Open(missingPath, ZipArchiveMode.Update))
        {
            var image = archive.GetEntry(selected.Entry) ?? throw new InvalidDataException("Missing source test image.");
            image.Delete();
        }
        var changedAt = originalPixels.Length / 2;
        var changedPixels = originalPixels.ToArray();
        changedPixels[changedAt] ^= 1;
        using (var archive = ZipFile.Open(changedPath, ZipArchiveMode.Update))
        {
            var image = archive.GetEntry(selected.Entry) ?? throw new InvalidDataException("Missing source test image.");
            image.Delete();
            var replacement = archive.CreateEntry(selected.Entry, CompressionLevel.Optimal);
            using var stream = replacement.Open();
            stream.Write(changedPixels);
        }
        using (var archive = ZipFile.OpenRead(missingPath))
        {
            Check(ReadEntry(archive, "game.json").AsSpan().SequenceEqual(originalGame),
                "The missing-image copy preserves every original game.json byte.");
            Check(archive.GetEntry(selected.Entry) is null && archive.Entries.Select(entry => entry.FullName)
                    .Order(StringComparer.Ordinal).SequenceEqual(originalEntries.Where(name => name != selected.Entry)),
                "The first copy omits exactly one image entry with unchanged catalogue metadata.");
        }
        using (var archive = ZipFile.OpenRead(changedPath))
        {
            var actual = ReadEntry(archive, selected.Entry);
            Check(ReadEntry(archive, "game.json").AsSpan().SequenceEqual(originalGame) &&
                archive.Entries.Select(entry => entry.FullName).Order(StringComparer.Ordinal).SequenceEqual(originalEntries),
                "The changed-image copy preserves game.json and every entry name.");
            Check(actual.Length == originalPixels.Length && actual[changedAt] == (byte)(originalPixels[changedAt] ^ 1) &&
                actual.AsSpan(0, changedAt).SequenceEqual(originalPixels.AsSpan(0, changedAt)) &&
                actual.AsSpan(changedAt + 1).SequenceEqual(originalPixels.AsSpan(changedAt + 1)),
                "The valid ZIP contains exactly one changed payload byte with the original image length.");
        }
        void RejectConstructor(string path, string expectedMessage)
        {
            try
            {
                using var accepted = new PcContent(path, intermediateFormat: 25);
                throw new InvalidOperationException("Corrupt content constructor returned before any Pixels call.");
            }
            catch (InvalidDataException error)
            {
                Check(error.Message == expectedMessage,
                    "The constructor rejects the specific missing/checksum image condition before returning.");
                constructorRefusals++;
            }
            // Constructor failure must close its own archive before the caller
            // can retry. An exclusive read verifies that normal cleanup path.
            using var exclusive = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None);
            Check(exclusive.Length > 0, "Rejected constructor released its archive handle.");
        }
        RejectConstructor(missingPath, "Missing PC content: " + selected.Entry);
        RejectConstructor(changedPath, "PC image checksum or dimensions differ: " + firstAffectedId);
        try
        {
            using var missing = new PcContent(missingPath, intermediateFormat: 25, validateImagePixels: false);
            throw new InvalidOperationException("Startup accepted an absent image entry.");
        }
        catch (InvalidDataException error)
        {
            Check(error.Message == "Missing PC content: " + selected.Entry,
                "First-use mode still checks every image entry during construction.");
        }
        using (var changed = new PcContent(changedPath, intermediateFormat: 25, validateImagePixels: false))
        {
            Check(changed.Identity == originalIdentity, "First-use mode preserves the exact saved content identity.");
            var imageIndex = changed.Data.Images.FindIndex(image => image.Id == selected.Id);
            var originalImage = changed.Data.Images[imageIndex];
            changed.Data.Images[imageIndex] = originalImage with { Sha256 = new string('0', 64), Entry = "missing.rgba" };
            try
            {
                _ = changed.Pixels(selected.Id);
                throw new InvalidOperationException("Startup returned unchecked image pixels.");
            }
            catch (InvalidDataException error)
            {
                Check(error.Message == "PC image checksum or dimensions differ: " + selected.Id,
                    "First access verifies original immutable metadata before caching or returning pixels.");
            }
            finally { changed.Data.Images[imageIndex] = originalImage; }
            try
            {
                _ = changed.Pixels(selected.Id);
                throw new InvalidOperationException("A rejected image was cached.");
            }
            catch (InvalidDataException error)
            {
                Check(error.Message == "PC image checksum or dimensions differ: " + selected.Id,
                    "Retry rejects the same damaged pixels and retains a consistent empty cache.");
            }
        }
        Check(Sha(source) == sourceHash, "The original qualified format25 archive remains unchanged.");
        return new
        {
            Passed = true, Checks = checks, ConstructorRefusals = constructorRefusals,
            SourceArchive = source, SourceSha256 = sourceHash, OriginalContentIdentity = originalIdentity,
            IntermediateFormat = 25, SelectedImage = selected.Id, SelectedEntry = selected.Entry,
            FirstAffectedImage = firstAffectedId, PayloadBytes = originalPixels.Length, ChangedByte = changedAt,
            MissingImageCopy = missingPath, ChangedImageCopy = changedPath,
            OriginalGameJsonPreserved = true, ExplicitPixelsApiCalls = 2,
            SameLengthPayloadMutation = true, ConstructorUpfrontValidation = true, FirstUseValidationAndRetry = true,
            SourceInputPreserved = true, RasterOrFilmCatalogueExecuted = false
        };
    }
}
