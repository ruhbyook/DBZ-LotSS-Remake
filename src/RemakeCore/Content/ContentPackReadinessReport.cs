namespace DbzLotss.RemakeCore.Content;

public sealed class ContentPackReadinessReport
{
    public ContentPackReadinessReport(
        ContentPack pack,
        int maxRounds,
        IReadOnlyList<ContentPackLintWarning> warnings,
        IReadOnlyList<ContentPackEncounterReadiness> encounters)
    {
        Pack = pack ?? throw new ArgumentNullException(nameof(pack));
        Warnings = warnings ?? throw new ArgumentNullException(nameof(warnings));
        Encounters = encounters ?? throw new ArgumentNullException(nameof(encounters));
        MaxRounds = maxRounds;
    }

    public ContentPack Pack { get; }

    public int MaxRounds { get; }

    public IReadOnlyList<ContentPackLintWarning> Warnings { get; }

    public IReadOnlyList<ContentPackEncounterReadiness> Encounters { get; }

    public bool HasWarnings => Warnings.Count > 0;

    public bool AllEncountersComplete => Encounters.All(encounter => encounter.IsComplete);

    public bool IsReady => !HasWarnings && AllEncountersComplete;
}
