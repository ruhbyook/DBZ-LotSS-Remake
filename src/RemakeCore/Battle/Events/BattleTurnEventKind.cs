namespace DbzLotss.RemakeCore.Battle.Events;

public enum BattleTurnEventKind
{
    PrioritySelected,
    NoEligibleActor,
    StatusSkipped,
    ActionSelected,
    ActionSuppressed,
    TargetSelected,
    NoTarget,
    DamageCalculated,
    PresentationSelected,
    HpChanged,
    ActorDefeated
}
