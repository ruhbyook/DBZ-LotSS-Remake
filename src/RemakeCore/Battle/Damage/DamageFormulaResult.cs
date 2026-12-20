namespace DbzLotss.RemakeCore.Battle.Damage;

public sealed class DamageFormulaResult
{
    public DamageFormulaResult(
        long damage,
        int rank,
        long numerator,
        long denominator,
        int resolvedAttackScale,
        int defenseFactor)
    {
        Damage = damage;
        Rank = rank;
        Numerator = numerator;
        Denominator = denominator;
        ResolvedAttackScale = resolvedAttackScale;
        DefenseFactor = defenseFactor;
    }

    public long Damage { get; }

    public int Rank { get; }

    public long Numerator { get; }

    public long Denominator { get; }

    public int ResolvedAttackScale { get; }

    public int DefenseFactor { get; }
}
