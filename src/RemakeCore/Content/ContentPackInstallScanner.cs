namespace DbzLotss.RemakeCore.Content;

public static class ContentPackInstallScanner
{
    public static ContentPackInstallCatalog Scan(string installRoot, bool checkAssets = true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(installRoot);

        if (!Directory.Exists(installRoot))
        {
            return new ContentPackInstallCatalog(
                Array.Empty<InstalledContentPack>(),
                Array.Empty<ContentPackInstallIssue>());
        }

        var packs = new List<InstalledContentPack>();
        var issues = new List<ContentPackInstallIssue>();

        foreach (var directory in Directory.GetDirectories(installRoot).OrderBy(path => path, StringComparer.OrdinalIgnoreCase))
        {
            var manifestPath = Path.Combine(directory, ContentPackBundleReader.ManifestEntryName);
            if (!File.Exists(manifestPath))
            {
                issues.Add(new ContentPackInstallIssue(
                    directory,
                    manifestPath,
                    $"Missing {ContentPackBundleReader.ManifestEntryName}."));
                continue;
            }

            try
            {
                var pack = ContentPackLoader.LoadFromFile(manifestPath);
                var missingAssets = checkAssets
                    ? FindMissingAssets(pack, manifestPath)
                    : Array.Empty<ResolvedContentAsset>();
                var documents = FindDocumentPaths(directory);
                packs.Add(new InstalledContentPack(pack, directory, manifestPath, missingAssets, documents));
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or ArgumentException)
            {
                issues.Add(new ContentPackInstallIssue(directory, manifestPath, ex.Message));
            }
        }

        AddDependencyIssues(packs, issues);
        return new ContentPackInstallCatalog(packs, issues);
    }

    private static void AddDependencyIssues(
        IReadOnlyList<InstalledContentPack> packs,
        List<ContentPackInstallIssue> issues)
    {
        foreach (var installed in packs)
        {
            foreach (var issue in ContentPackDependencyChecker.FindUnsatisfiedRequiredDependencies(
                         installed.Pack,
                         packs))
            {
                issues.Add(CreateDependencyIssue(installed, issue));
            }
        }
    }

    private static ContentPackInstallIssue CreateDependencyIssue(
        InstalledContentPack installed,
        ContentPackDependencyIssue issue)
    {
        var dependency = issue.Dependency;
        var message = issue.IsMissing
            ? $"Missing required dependency '{dependency.PackId}' version '{dependency.Version}' for pack '{installed.Pack.Metadata.PackId}'."
            : $"Installed dependency '{dependency.PackId}' version '{issue.InstalledVersion}' does not satisfy required version '{dependency.Version}' for pack '{installed.Pack.Metadata.PackId}'.";
        return new ContentPackInstallIssue(installed.Directory, installed.ManifestPath, message);
    }

    private static ResolvedContentAsset[] FindMissingAssets(ContentPack pack, string manifestPath)
    {
        var runtime = ContentPackRuntimeBuilder.Build(pack);
        var resolver = ContentAssetResolver.FromPackPath(runtime, manifestPath);
        return resolver.FindMissingAssets(pack).ToArray();
    }

    private static string[] FindDocumentPaths(string directory)
    {
        return ContentPackBundleReader.OptionalDocumentEntryNames
            .Where(entryName => File.Exists(Path.Combine(directory, entryName)))
            .OrderBy(entryName => entryName, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }
}
