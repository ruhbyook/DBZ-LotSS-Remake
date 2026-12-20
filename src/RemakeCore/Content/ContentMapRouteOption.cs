namespace DbzLotss.RemakeCore.Content;

public sealed class ContentMapRouteOption
{
    public ContentMapRouteOption(
        MapRouteDefinition route,
        string fromNodeRef,
        string toNodeRef,
        bool isReverse)
    {
        Route = route ?? throw new ArgumentNullException(nameof(route));
        FromNodeRef = fromNodeRef ?? throw new ArgumentNullException(nameof(fromNodeRef));
        ToNodeRef = toNodeRef ?? throw new ArgumentNullException(nameof(toNodeRef));
        IsReverse = isReverse;
    }

    public MapRouteDefinition Route { get; }

    public string FromNodeRef { get; }

    public string ToNodeRef { get; }

    public bool IsReverse { get; }
}
