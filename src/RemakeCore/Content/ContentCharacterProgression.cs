namespace DbzLotss.RemakeCore.Content;

/// <summary>
/// Resolves a character's current authored level/stat snapshot from their accumulated
/// per-character experience plus any pack-applied stat bonuses, without touching battle state.
/// Hosts call this when they need to know how a character should look outside of an active battle
/// (status screens, save inspector summaries, level-up notifications between encounters).
/// </summary>
public sealed record ContentCharacterProgressionSnapshot(
    string CharacterRef,
    long Experience,
    int Level,
    long LevelExperience,
    StatBlock BaseStats,
    StatBlock BonusStats,
    StatBlock TotalStats,
    IReadOnlyList<string> ActionRefs,
    IReadOnlyList<string> CardRefs);

public static class ContentCharacterProgression
{
    public static ContentCharacterProgressionSnapshot Resolve(
        ContentPack pack,
        ContentProgressionState progression,
        string characterRef)
    {
        ArgumentNullException.ThrowIfNull(pack);
        ArgumentNullException.ThrowIfNull(progression);
        ArgumentException.ThrowIfNullOrWhiteSpace(characterRef);

        if (!string.IsNullOrWhiteSpace(progression.PackId) &&
            !string.Equals(progression.PackId, pack.Metadata.PackId, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"Progression state is for pack '{progression.PackId}', not '{pack.Metadata.PackId}'.");
        }

        var experience = progression.GetCharacterExperience(characterRef);
        var curveResult = ContentLevelCurveResolver.ResolveForCharacter(pack, characterRef, experience);
        var bonus = progression.GetCharacterStatBonus(characterRef);
        var total = AddStats(curveResult.Stats, bonus);

        return new ContentCharacterProgressionSnapshot(
            characterRef,
            experience,
            curveResult.Level,
            curveResult.Experience,
            curveResult.Stats,
            bonus,
            total,
            curveResult.ActionRefs,
            curveResult.CardRefs);
    }

    /// <summary>
    /// Returns null when the pack has no level curve targeting <paramref name="characterRef"/>,
    /// so callers (e.g. battle seeders) can fall back to the bare character definition stats.
    /// </summary>
    public static ContentCharacterProgressionSnapshot? TryResolve(
        ContentPack pack,
        ContentProgressionState progression,
        string characterRef)
    {
        ArgumentNullException.ThrowIfNull(pack);
        ArgumentNullException.ThrowIfNull(progression);
        ArgumentException.ThrowIfNullOrWhiteSpace(characterRef);

        var hasCurve = pack.LevelCurves.Any(candidate =>
            string.Equals(candidate.CharacterRef, characterRef, StringComparison.OrdinalIgnoreCase));
        return hasCurve ? Resolve(pack, progression, characterRef) : null;
    }

    private static StatBlock AddStats(StatBlock left, StatBlock right)
    {
        return new StatBlock
        {
            Hp = left.Hp + right.Hp,
            Ki = left.Ki + right.Ki,
            Attack = left.Attack + right.Attack,
            Defense = left.Defense + right.Defense,
            Speed = left.Speed + right.Speed
        };
    }
}
