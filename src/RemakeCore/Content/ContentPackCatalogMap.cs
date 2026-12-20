namespace DbzLotss.RemakeCore.Content;

public sealed class ContentPackCatalogMap
{
    public ContentPackCatalogMap(
        string id,
        string name,
        string startNodeRef,
        int nodeCount,
        int routeCount,
        string backgroundSpriteRef,
        string musicSoundRef)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);

        Id = id;
        Name = name;
        StartNodeRef = startNodeRef;
        NodeCount = nodeCount;
        RouteCount = routeCount;
        BackgroundSpriteRef = backgroundSpriteRef;
        MusicSoundRef = musicSoundRef;
    }

    public string Id { get; }

    public string Name { get; }

    public string StartNodeRef { get; }

    public int NodeCount { get; }

    public int RouteCount { get; }

    public string BackgroundSpriteRef { get; }

    public string MusicSoundRef { get; }
}
