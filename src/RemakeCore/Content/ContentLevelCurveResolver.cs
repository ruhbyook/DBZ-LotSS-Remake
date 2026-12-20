namespace DbzLotss.RemakeCore.Content;

public sealed record ContentLevelCurveResult(
    string CurveId,
    string CharacterRef,
    int Level,
    long Experience,
    StatBlock Stats,
    IReadOnlyList<string> ActionRefs,
    IReadOnlyList<string> CardRefs);

public static class ContentLevelCurveResolver
{
    public static ContentLevelCurveResult ResolveForCharacter(ContentPack pack, string characterRef, long experience)
    {
        ArgumentNullException.ThrowIfNull(pack);
        ArgumentException.ThrowIfNullOrWhiteSpace(characterRef);

        var curve = pack.LevelCurves.FirstOrDefault(candidate =>
            string.Equals(candidate.CharacterRef, characterRef, StringComparison.OrdinalIgnoreCase))
            ?? throw new KeyNotFoundException($"No level curve targets character '{characterRef}'.");

        return Resolve(curve, experience);
    }

    public static ContentLevelCurveResult Resolve(LevelCurveDefinition curve, long experience)
    {
        ArgumentNullException.ThrowIfNull(curve);
        if (experience < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(experience), "Experience cannot be negative.");
        }

        if (curve.Levels.Count == 0)
        {
            throw new InvalidOperationException($"Level curve '{curve.Id}' has no levels.");
        }

        var entry = curve.Levels
            .OrderBy(level => level.Experience)
            .ThenBy(level => level.Level)
            .LastOrDefault(level => level.Experience <= experience)
            ?? curve.Levels.OrderBy(level => level.Experience).First();

        return new ContentLevelCurveResult(
            curve.Id,
            curve.CharacterRef,
            entry.Level,
            entry.Experience,
            CloneStats(entry.Stats),
            entry.ActionRefs.ToArray(),
            entry.CardRefs.ToArray());
    }

    private static StatBlock CloneStats(StatBlock stats)
    {
        return new StatBlock
        {
            Hp = stats.Hp,
            Ki = stats.Ki,
            Attack = stats.Attack,
            Defense = stats.Defense,
            Speed = stats.Speed
        };
    }
}
