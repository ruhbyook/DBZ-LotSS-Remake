namespace DbzLotss.RemakeCore.Content;

public sealed class InstalledContentPack
{
    public InstalledContentPack(
        ContentPack pack,
        string directory,
        string manifestPath,
        IReadOnlyList<ResolvedContentAsset> missingAssets,
        IReadOnlyList<string>? documentPaths = null)
    {
        Pack = pack ?? throw new ArgumentNullException(nameof(pack));
        Directory = directory ?? throw new ArgumentNullException(nameof(directory));
        ManifestPath = manifestPath ?? throw new ArgumentNullException(nameof(manifestPath));
        MissingAssets = missingAssets ?? throw new ArgumentNullException(nameof(missingAssets));
        DocumentPaths = documentPaths ?? Array.Empty<string>();
    }

    public ContentPack Pack { get; }

    public string Directory { get; }

    public string ManifestPath { get; }

    public IReadOnlyList<ResolvedContentAsset> MissingAssets { get; }

    public IReadOnlyList<string> DocumentPaths { get; }

    public bool HasAllAssets => MissingAssets.Count == 0;

    public ContentPackRuntimeCatalog BuildRuntimeCatalog()
    {
        return ContentPackRuntimeBuilder.Build(Pack);
    }

    public ContentAssetResolver CreateAssetResolver()
    {
        return new ContentAssetResolver(BuildRuntimeCatalog(), Directory);
    }
}
