namespace DbzLotss.RemakeCore.Content;

public sealed class ContentAssetAuditReport
{
    public ContentAssetAuditReport(IReadOnlyList<ContentAssetAuditEntry> assets)
    {
        ArgumentNullException.ThrowIfNull(assets);
        Assets = assets.ToArray();
        MissingAssets = Assets.Where(entry => !entry.Exists).ToArray();
    }

    public IReadOnlyList<ContentAssetAuditEntry> Assets { get; }

    public IReadOnlyList<ContentAssetAuditEntry> MissingAssets { get; }

    public bool AllAssetsPresent => MissingAssets.Count == 0;
}
