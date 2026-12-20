using DbzLotss.RemakeCore.Battle.Damage;

namespace DbzLotss.RemakeCore.Battle.Turns;

public sealed class BattleTurnOptions
{
    public DamageFormulaEntry DamageFormulaEntry { get; set; } = DamageFormulaEntry.ShiftBy4;

    public DamageSideSkipMode SideSkipMode { get; set; }

    public int AttackScaleModifier { get; set; }

    public bool DoubleAttackScale { get; set; }

    public int DefenseRepeatCounter { get; set; }

    public bool ApplyActionPropertyFlags { get; set; }

    public int ScenarioId { get; set; }

    public int BodySwitchState { get; set; }
}
