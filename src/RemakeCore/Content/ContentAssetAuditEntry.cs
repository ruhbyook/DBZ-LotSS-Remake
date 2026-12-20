namespace DbzLotss.RemakeCore.Content;

public sealed class ContentAssetAuditEntry
{
    public ContentAssetAuditEntry(ResolvedContentAsset asset, bool exists)
    {
        Asset = asset ?? throw new ArgumentNullException(nameof(asset));
        Exists = exists;
    }

    public ResolvedContentAsset Asset { get; }

    public bool Exists { get; }
}
