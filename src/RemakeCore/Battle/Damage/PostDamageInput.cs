namespace DbzLotss.RemakeCore.Battle.Damage;

public sealed class PostDamageInput
{
    public int HitCount { get; set; }

    public int Rank { get; set; }

    public long Damage { get; set; }

    public BattleSide TargetSide { get; set; }

    public DamageSideSkipMode SideSkipMode { get; set; }

    public int ScenarioId { get; set; }

    public int BodySwitchState { get; set; }
}
