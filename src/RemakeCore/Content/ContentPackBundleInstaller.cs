using System.IO.Compression;

namespace DbzLotss.RemakeCore.Content;

public static class ContentPackBundleInstaller
{
    public static ContentPackBundleInstallResult InstallFromFile(
        string bundlePath,
        string installRoot,
        bool overwrite = false,
        bool checkAssets = true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(bundlePath);
        using var archive = ZipFile.OpenRead(bundlePath);
        return Install(archive, installRoot, overwrite, checkAssets);
    }

    public static ContentPackBundleInstallResult Install(
        Stream stream,
        string installRoot,
        bool overwrite = false,
        bool checkAssets = true)
    {
        ArgumentNullException.ThrowIfNull(stream);
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true);
        return Install(archive, installRoot, overwrite, checkAssets);
    }

    public static ContentPackBundleInstallResult Install(
        ZipArchive archive,
        string installRoot,
        bool overwrite = false,
        bool checkAssets = true)
    {
        ArgumentNullException.ThrowIfNull(archive);
        ArgumentException.ThrowIfNullOrWhiteSpace(installRoot);

        var entries = archive.Entries
            .Where(entry => !string.IsNullOrWhiteSpace(entry.Name))
            .Select(entry => new BundleEntry(entry, NormalizeSafeEntryName(entry.FullName)))
            .ToArray();
        var duplicateEntry = entries
            .GroupBy(entry => entry.EntryName, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault(group => group.Count() > 1);
        if (duplicateEntry is not null)
        {
            throw new InvalidDataException($"Bundle contains duplicate entry path: {duplicateEntry.Key}");
        }

        var bundle = ContentPackBundleReader.Load(archive);
        if (checkAssets && !bundle.HasAllAssets)
        {
            throw new InvalidDataException(
                "Bundle is missing required asset entries: " +
                string.Join(", ", bundle.MissingAssetEntryNames));
        }

        var dependencyIssues = ContentPackDependencyChecker.FindUnsatisfiedRequiredDependencies(bundle.Pack, installRoot);
        if (dependencyIssues.Count > 0)
        {
            throw new InvalidDataException(
                "Bundle has unsatisfied required dependencies: " +
                string.Join(", ", dependencyIssues.Select(DescribeDependencyIssue)));
        }

        var rootDirectory = NormalizeDirectory(installRoot);
        var installDirectory = Path.GetFullPath(Path.Combine(rootDirectory, bundle.Pack.Metadata.PackId));
        if (!IsInsideDirectory(installDirectory, rootDirectory))
        {
            throw new InvalidDataException($"Pack id '{bundle.Pack.Metadata.PackId}' resolved outside the install root.");
        }

        if (Directory.Exists(installDirectory))
        {
            if (!overwrite)
            {
                throw new IOException($"Install directory already exists: {installDirectory}");
            }

            Directory.Delete(installDirectory, recursive: true);
        }

        Directory.CreateDirectory(installDirectory);
        var installDirectoryRoot = NormalizeDirectory(installDirectory);
        var installed = new List<string>();

        foreach (var item in entries)
        {
            var destination = Path.GetFullPath(Path.Combine(installDirectory, item.EntryName));
            if (!IsInsideDirectory(destination, installDirectoryRoot))
            {
                throw new InvalidDataException($"Bundle entry '{item.EntryName}' resolved outside the install directory.");
            }

            Directory.CreateDirectory(Path.GetDirectoryName(destination) ?? installDirectory);
            item.Entry.ExtractToFile(destination, overwrite: true);
            installed.Add(item.EntryName);
        }

        return new ContentPackBundleInstallResult(
            bundle.Pack,
            installDirectory,
            installed.OrderBy(entry => entry, StringComparer.Ordinal).ToArray());
    }

    private static string NormalizeSafeEntryName(string entryName)
    {
        var normalized = entryName.Replace('\\', '/');
        if (string.IsNullOrWhiteSpace(normalized) ||
            normalized.StartsWith("/", StringComparison.Ordinal) ||
            normalized.Contains(':', StringComparison.Ordinal))
        {
            throw new InvalidDataException($"Unsafe bundle entry path: {entryName}");
        }

        var segments = normalized.Split('/');
        foreach (var segment in segments)
        {
            if (segment.Length == 0 ||
                string.Equals(segment, ".", StringComparison.Ordinal) ||
                string.Equals(segment, "..", StringComparison.Ordinal))
            {
                throw new InvalidDataException($"Unsafe bundle entry path: {entryName}");
            }
        }

        return string.Join('/', segments);
    }

    private static bool IsInsideDirectory(string path, string directory)
    {
        return path.StartsWith(NormalizeDirectory(directory), StringComparison.OrdinalIgnoreCase);
    }

    private static string NormalizeDirectory(string directory)
    {
        var fullPath = Path.GetFullPath(directory)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        return fullPath + Path.DirectorySeparatorChar;
    }

    private static string DescribeDependencyIssue(ContentPackDependencyIssue issue)
    {
        var dependency = issue.Dependency;
        if (issue.IsMissing)
        {
            return $"{dependency.PackId} {dependency.Version}";
        }

        return $"{dependency.PackId} {dependency.Version} (installed {issue.InstalledVersion})";
    }

    private sealed record BundleEntry(ZipArchiveEntry Entry, string EntryName);
}
