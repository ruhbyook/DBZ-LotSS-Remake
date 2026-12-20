namespace DbzLotss.RemakeCore.Content;

public sealed class ContentMapSaveState
{
    public string PackId { get; set; } = "";

    public string MapId { get; set; } = "";

    public string CurrentNodeRef { get; set; } = "";

    public List<string> VisitedNodeRefs { get; set; } = new();

    public List<string> Flags { get; set; } = new();
}
