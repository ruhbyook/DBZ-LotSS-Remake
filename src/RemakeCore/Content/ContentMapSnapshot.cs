namespace DbzLotss.RemakeCore.Content;

public sealed class ContentMapSnapshot
{
    public ContentMapSnapshot(
        string mapId,
        string mapName,
        string currentNodeId,
        string currentNodeName,
        string currentNodeKind,
        string currentEncounterId,
        IReadOnlyList<ContentMapRouteOption> routes,
        IReadOnlySet<string> visitedNodeRefs,
        IReadOnlySet<string> flags)
    {
        MapId = mapId ?? throw new ArgumentNullException(nameof(mapId));
        MapName = mapName ?? throw new ArgumentNullException(nameof(mapName));
        CurrentNodeId = currentNodeId ?? throw new ArgumentNullException(nameof(currentNodeId));
        CurrentNodeName = currentNodeName ?? throw new ArgumentNullException(nameof(currentNodeName));
        CurrentNodeKind = currentNodeKind ?? throw new ArgumentNullException(nameof(currentNodeKind));
        CurrentEncounterId = currentEncounterId ?? throw new ArgumentNullException(nameof(currentEncounterId));
        Routes = routes ?? throw new ArgumentNullException(nameof(routes));
        VisitedNodeRefs = visitedNodeRefs ?? throw new ArgumentNullException(nameof(visitedNodeRefs));
        Flags = flags ?? throw new ArgumentNullException(nameof(flags));
    }

    public string MapId { get; }

    public string MapName { get; }

    public string CurrentNodeId { get; }

    public string CurrentNodeName { get; }

    public string CurrentNodeKind { get; }

    public string CurrentEncounterId { get; }

    public IReadOnlyList<ContentMapRouteOption> Routes { get; }

    public IReadOnlySet<string> VisitedNodeRefs { get; }

    public IReadOnlySet<string> Flags { get; }
}
