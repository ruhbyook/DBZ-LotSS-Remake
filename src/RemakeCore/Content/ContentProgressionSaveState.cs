namespace DbzLotss.RemakeCore.Content;

public sealed class ContentProgressionSaveState
{
    public string PackId { get; set; } = "";

    public long Experience { get; set; }

    public long Currency { get; set; }

    public List<string> Flags { get; set; } = new();

    public List<string> CompletedEncounterRefs { get; set; } = new();

    public Dictionary<string, StatBlock> CharacterStatBonuses { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public Dictionary<string, long> CharacterExperience { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}
