namespace DbzLotss.RemakeCore.Content;

public static class ContentAssetAuditor
{
    public static ContentAssetAuditReport Audit(ContentPack pack, ContentAssetResolver resolver)
    {
        ArgumentNullException.ThrowIfNull(pack);
        ArgumentNullException.ThrowIfNull(resolver);

        var assets = resolver
            .ResolveAll(pack)
            .Select(asset => new ContentAssetAuditEntry(asset, File.Exists(asset.FullPath)))
            .ToArray();
        return new ContentAssetAuditReport(assets);
    }
}
