namespace DbzLotss.RemakeCore.Content;

public static class ContentEncounterTableResolver
{
    public static EncounterDefinition Resolve(
        ContentPack pack,
        string tableId,
        int roll,
        ContentProgressionState? progression = null,
        int level = 0)
    {
        ArgumentNullException.ThrowIfNull(pack);
        ArgumentException.ThrowIfNullOrWhiteSpace(tableId);
        ContentPackLoader.Validate(pack);

        var table = pack.EncounterTables.FirstOrDefault(candidate =>
            string.Equals(candidate.Id, tableId, StringComparison.OrdinalIgnoreCase))
            ?? throw new KeyNotFoundException($"Unknown encounter table id '{tableId}'.");

        var entries = table.Entries
            .Where(entry => IsEntryAvailable(entry, progression, level))
            .ToArray();
        if (entries.Length == 0)
        {
            throw new InvalidOperationException($"Encounter table '{tableId}' has no available entries.");
        }

        var totalWeight = entries.Sum(entry => entry.Weight);
        var normalizedRoll = Math.Abs(roll % totalWeight);
        var cursor = 0;
        foreach (var entry in entries)
        {
            cursor += entry.Weight;
            if (normalizedRoll < cursor)
            {
                return pack.Encounters.First(encounter =>
                    string.Equals(encounter.Id, entry.EncounterRef, StringComparison.OrdinalIgnoreCase));
            }
        }

        return pack.Encounters.First(encounter =>
            string.Equals(encounter.Id, entries[^1].EncounterRef, StringComparison.OrdinalIgnoreCase));
    }

    private static bool IsEntryAvailable(
        EncounterTableEntryDefinition entry,
        ContentProgressionState? progression,
        int level)
    {
        if (!string.IsNullOrWhiteSpace(entry.RequirementFlag) &&
            progression?.HasFlag(entry.RequirementFlag) != true)
        {
            return false;
        }

        if (entry.MinLevel > 0 && level < entry.MinLevel)
        {
            return false;
        }

        return entry.MaxLevel <= 0 || level <= entry.MaxLevel;
    }
}
