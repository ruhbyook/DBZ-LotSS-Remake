namespace DbzLotss.RemakeCore.Content;

public sealed class ContentGameSessionOptions
{
    public string? MapRef { get; set; }

    public string? StartNodeRef { get; set; }

    public string? EncounterRef { get; set; }

    public bool StartBattleAtCurrentMapNode { get; set; }

    public ContentBattleSessionOptions? BattleOptions { get; set; }
}
