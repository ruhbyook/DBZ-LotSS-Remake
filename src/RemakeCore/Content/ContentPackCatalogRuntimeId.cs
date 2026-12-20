namespace DbzLotss.RemakeCore.Content;

public sealed class ContentPackCatalogRuntimeId
{
    public ContentPackCatalogRuntimeId(string id, byte runtimeId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);

        Id = id;
        RuntimeId = runtimeId;
    }

    public string Id { get; }

    public byte RuntimeId { get; }
}
