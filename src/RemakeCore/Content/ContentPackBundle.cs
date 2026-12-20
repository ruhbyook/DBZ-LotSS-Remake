namespace DbzLotss.RemakeCore.Content;

public sealed class ContentPackBundle
{
    public ContentPackBundle(
        ContentPack pack,
        IReadOnlyList<string> entryNames,
        IReadOnlyList<string> requiredAssetEntryNames,
        IReadOnlyList<string> missingAssetEntryNames,
        IReadOnlyList<string>? documentEntryNames = null)
    {
        Pack = pack ?? throw new ArgumentNullException(nameof(pack));
        EntryNames = entryNames ?? throw new ArgumentNullException(nameof(entryNames));
        RequiredAssetEntryNames = requiredAssetEntryNames ?? throw new ArgumentNullException(nameof(requiredAssetEntryNames));
        MissingAssetEntryNames = missingAssetEntryNames ?? throw new ArgumentNullException(nameof(missingAssetEntryNames));
        DocumentEntryNames = documentEntryNames ?? Array.Empty<string>();
    }

    public ContentPack Pack { get; }

    public IReadOnlyList<string> EntryNames { get; }

    public IReadOnlyList<string> RequiredAssetEntryNames { get; }

    public IReadOnlyList<string> MissingAssetEntryNames { get; }

    public IReadOnlyList<string> DocumentEntryNames { get; }

    public bool HasAllAssets => MissingAssetEntryNames.Count == 0;
}
