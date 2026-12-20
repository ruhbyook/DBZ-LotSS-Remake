namespace DbzLotss.RemakeCore.Content;

public static class ContentPackDependencyChecker
{
    public static IReadOnlyList<ContentPackDependencyIssue> FindUnsatisfiedRequiredDependencies(
        ContentPack pack,
        string installRoot)
    {
        ArgumentNullException.ThrowIfNull(pack);
        ArgumentException.ThrowIfNullOrWhiteSpace(installRoot);

        var installedPackVersions = FindInstalledPackVersions(installRoot);
        return FindUnsatisfiedRequiredDependencies(pack, installedPackVersions);
    }

    public static IReadOnlyList<ContentPackDependencyIssue> FindUnsatisfiedRequiredDependencies(
        ContentPack pack,
        IEnumerable<InstalledContentPack> installedPacks)
    {
        ArgumentNullException.ThrowIfNull(installedPacks);

        var installedPackVersions = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var installedPack in installedPacks)
        {
            installedPackVersions[installedPack.Pack.Metadata.PackId] = installedPack.Pack.Metadata.Version;
        }

        return FindUnsatisfiedRequiredDependencies(pack, installedPackVersions);
    }

    public static IReadOnlyList<ContentPackDependencyIssue> FindUnsatisfiedRequiredDependencies(
        ContentPack pack,
        IReadOnlyDictionary<string, string> installedPackVersions)
    {
        ArgumentNullException.ThrowIfNull(pack);
        ArgumentNullException.ThrowIfNull(installedPackVersions);

        var issues = new List<ContentPackDependencyIssue>();
        foreach (var dependency in pack.Metadata.Dependencies)
        {
            if (dependency.Optional)
            {
                continue;
            }

            if (!installedPackVersions.TryGetValue(dependency.PackId, out var installedVersion))
            {
                issues.Add(new ContentPackDependencyIssue(dependency, installedVersion: null));
                continue;
            }

            if (!IsVersionSatisfied(dependency.Version, installedVersion))
            {
                issues.Add(new ContentPackDependencyIssue(dependency, installedVersion));
            }
        }

        return issues;
    }

    public static IReadOnlyList<ContentPackDependencyDefinition> FindMissingRequiredDependencies(
        ContentPack pack,
        string installRoot)
    {
        ArgumentNullException.ThrowIfNull(pack);
        ArgumentException.ThrowIfNullOrWhiteSpace(installRoot);

        var installedPackIds = FindInstalledPackIds(installRoot);
        return FindMissingRequiredDependencies(pack, installedPackIds);
    }

    public static IReadOnlyList<ContentPackDependencyDefinition> FindMissingRequiredDependencies(
        ContentPack pack,
        IEnumerable<string> installedPackIds)
    {
        ArgumentNullException.ThrowIfNull(pack);
        ArgumentNullException.ThrowIfNull(installedPackIds);

        var installed = installedPackIds.ToHashSet(StringComparer.OrdinalIgnoreCase);
        return pack.Metadata.Dependencies
            .Where(dependency => !dependency.Optional && !installed.Contains(dependency.PackId))
            .ToArray();
    }

    public static bool IsVersionSatisfied(string requiredVersion, string installedVersion)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(requiredVersion);
        ArgumentException.ThrowIfNullOrWhiteSpace(installedVersion);

        var requiredParts = requiredVersion.Split('.', StringSplitOptions.RemoveEmptyEntries);
        var installedParts = installedVersion.Split('.', StringSplitOptions.RemoveEmptyEntries);
        for (var index = 0; index < requiredParts.Length; index++)
        {
            var requiredPart = requiredParts[index];
            if (IsWildcard(requiredPart))
            {
                return true;
            }

            if (index >= installedParts.Length ||
                !string.Equals(requiredPart, installedParts[index], StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        return requiredParts.Length == installedParts.Length;
    }

    public static IReadOnlySet<string> FindInstalledPackIds(string installRoot)
    {
        return FindInstalledPackVersions(installRoot)
            .Keys
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    public static IReadOnlyDictionary<string, string> FindInstalledPackVersions(string installRoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(installRoot);

        if (!Directory.Exists(installRoot))
        {
            return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }

        var packVersions = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var directory in Directory.GetDirectories(installRoot))
        {
            var manifestPath = Path.Combine(directory, ContentPackBundleReader.ManifestEntryName);
            if (!File.Exists(manifestPath))
            {
                continue;
            }

            try
            {
                var pack = ContentPackLoader.LoadFromFile(manifestPath);
                packVersions[pack.Metadata.PackId] = pack.Metadata.Version;
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or ArgumentException)
            {
                // Broken installed packs are reported by ContentPackInstallScanner; they do not satisfy dependencies.
            }
        }

        return packVersions;
    }

    private static bool IsWildcard(string versionPart)
    {
        return string.Equals(versionPart, "x", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(versionPart, "*", StringComparison.Ordinal);
    }
}
