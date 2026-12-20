using System.IO.Compression;

namespace DbzLotss.RemakeCore.Content;

public static class ContentPackBundleReader
{
    public const string ManifestEntryName = "content-pack.json";
    public static readonly IReadOnlyList<string> OptionalDocumentEntryNames =
        new[] { "README.md", "LICENSE", "LICENSE.md", "LICENSE.txt", "NOTICE", "NOTICE.md" };

    public static ContentPackBundle LoadFromFile(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        using var archive = ZipFile.OpenRead(path);
        return Load(archive);
    }

    public static ContentPackBundle Load(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true);
        return Load(archive);
    }

    public static ContentPackBundle Load(ZipArchive archive)
    {
        ArgumentNullException.ThrowIfNull(archive);

        var manifest = archive.Entries.FirstOrDefault(entry =>
            string.Equals(NormalizeEntryName(entry.FullName), ManifestEntryName, StringComparison.Ordinal))
            ?? throw new InvalidDataException($"Bundle is missing required entry '{ManifestEntryName}'.");

        using var manifestStream = manifest.Open();
        var pack = ContentPackLoader.Load(manifestStream);

        var entryNames = archive.Entries
            .Where(entry => !string.IsNullOrWhiteSpace(entry.Name))
            .Select(entry => NormalizeEntryName(entry.FullName))
            .Distinct(StringComparer.Ordinal)
            .OrderBy(entry => entry, StringComparer.Ordinal)
            .ToArray();

        var entrySet = new HashSet<string>(entryNames, StringComparer.Ordinal);
        var requiredAssetEntryNames = pack.Sprites
            .Select(sprite => NormalizeEntryName(sprite.Path))
            .Concat(pack.Sounds.Select(sound => NormalizeEntryName(sound.Path)))
            .Distinct(StringComparer.Ordinal)
            .OrderBy(entry => entry, StringComparer.Ordinal)
            .ToArray();
        var missingAssetEntryNames = requiredAssetEntryNames
            .Where(entry => !entrySet.Contains(entry))
            .ToArray();
        var documentEntryNames = entryNames
            .Where(IsOptionalDocumentEntryName)
            .ToArray();

        return new ContentPackBundle(
            pack,
            entryNames,
            requiredAssetEntryNames,
            missingAssetEntryNames,
            documentEntryNames);
    }

    private static string NormalizeEntryName(string entryName)
    {
        return entryName
            .Replace('\\', '/')
            .TrimStart('/');
    }

    private static bool IsOptionalDocumentEntryName(string entryName)
    {
        return OptionalDocumentEntryNames.Contains(entryName, StringComparer.OrdinalIgnoreCase);
    }
}
