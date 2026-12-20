using DbzLotss.RemakeCore.Battle.Actions;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeCore.Battle.Events;

namespace DbzLotss.RemakeCore.Battle.Turns;

public sealed class BattleTurnResult
{
    public BattleTurnResult(
        BattleSide side,
        TurnPrioritySelection prioritySelection,
        StatusTurnResult status,
        ActionSelectionResult? actionSelection,
        DamageFormulaResult? damage,
        PostDamageResult? postDamage,
        IReadOnlyList<BattleTurnEvent>? events = null)
    {
        Side = side;
        PrioritySelection = prioritySelection;
        Status = status;
        ActionSelection = actionSelection;
        Damage = damage;
        PostDamage = postDamage;
        Events = events?.ToArray() ?? Array.Empty<BattleTurnEvent>();
    }

    public BattleSide Side { get; }

    public TurnPrioritySelection PrioritySelection { get; }

    public StatusTurnResult Status { get; }

    public ActionSelectionResult? ActionSelection { get; }

    public DamageFormulaResult? Damage { get; }

    public PostDamageResult? PostDamage { get; }

    public IReadOnlyList<BattleTurnEvent> Events { get; }
}
