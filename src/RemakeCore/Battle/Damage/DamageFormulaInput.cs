namespace DbzLotss.RemakeCore.Battle.Damage;

public sealed class DamageFormulaInput
{
    public long AttackerEffectiveBattlePower { get; set; }

    public long DefenderEffectiveBattlePower { get; set; }

    public byte AttackCardValue { get; set; }

    public byte DefenseCardValue { get; set; }

    public int DefenseRepeatCounter { get; set; }

    public int AttackScale { get; set; }

    public int AttackScaleModifier { get; set; }

    public bool DoubleAttackScale { get; set; }

    public int DefenseScale { get; set; }

    public int TargetMaxHp { get; set; }

    public DamageFormulaEntry Entry { get; set; } = DamageFormulaEntry.ShiftBy4;
}
