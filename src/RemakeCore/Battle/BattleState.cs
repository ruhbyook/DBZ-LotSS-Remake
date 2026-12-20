using DbzLotss.RemakeCore.Battle.Actions;

namespace DbzLotss.RemakeCore.Battle;

public sealed class BattleState
{
    public List<BattleRecord> PlayerRecords { get; } = new();

    public List<BattleRecord> OpponentRecords { get; } = new();

    public BattleSide ActiveSide { get; set; }

    public BattleRecord? ActiveSlot { get; set; }

    public int ScenarioId { get; set; }

    public int BattleFlowFlags { get; set; }

    public int BattleModeFlags { get; set; }

    public int AttackScaleModifier { get; set; }

    public int Card9AttackScaleState { get; set; }

    public int BodySwitchState { get; set; }

    public byte FirstSideKoMarker { get; set; }

    public byte SecondSideKoMarker { get; set; }

    public int DefeatedPartyBits { get; set; }

    public ActionResolverState SelectorState { get; } = new();

    public BattleSide? BodySwitchSourceSide { get; set; }

    public int BodySwitchSourceIndex { get; set; } = -1;

    public BattleSide? BodySwitchTargetSide { get; set; }

    public int BodySwitchTargetIndex { get; set; } = -1;

    public BattleRecordSnapshot? BodySwitchSourceSnapshot { get; set; }

    public BattleRecordSnapshot? BodySwitchTargetSnapshot { get; set; }

    /// <summary>
    /// Encounter-scoped event tokens used by special battle routes. The original Body Switch
    /// removal guard is token $18 in this list.
    /// </summary>
    public HashSet<string> EventTokens { get; } = new(StringComparer.Ordinal);

    /// <summary>
    /// Encounter-scoped boolean flags that live outside any single battle record.
    /// Mirrors the original ROM&apos;s presentation/Kienzan flag bytes such as $1527 and $1528,
    /// which are global to the encounter rather than attached to a specific slot.
    /// </summary>
    public HashSet<string> GlobalFlags { get; } = new(StringComparer.Ordinal);

    /// <summary>
    /// Encounter-scoped integer counters that live outside any single battle record.
    /// Mirrors the original ROM&apos;s presentation counters such as $14E8.
    /// </summary>
    public Dictionary<string, int> GlobalCounters { get; } = new(StringComparer.Ordinal);
}
