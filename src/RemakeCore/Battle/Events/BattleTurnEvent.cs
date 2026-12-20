namespace DbzLotss.RemakeCore.Battle.Events;

public sealed class BattleTurnEvent
{
    public BattleTurnEvent(
        BattleTurnEventKind kind,
        BattleActorRef? actor = null,
        BattleActorRef? target = null,
        byte? actionId = null,
        int? selectedIndex = null,
        int? trials = null,
        bool usedFallback = false,
        byte? visualId = null,
        byte? previousStatusCounter = null,
        byte? currentStatusCounter = null,
        byte? presentationId = null,
        long? damage = null,
        int? damageRank = null,
        int? previousHp = null,
        int? currentHp = null,
        int? candidateCount = null,
        int? acceptedCount = null,
        bool usedRandomTieBreak = false)
    {
        Kind = kind;
        Actor = actor;
        Target = target;
        ActionId = actionId;
        SelectedIndex = selectedIndex;
        Trials = trials;
        UsedFallback = usedFallback;
        VisualId = visualId;
        PreviousStatusCounter = previousStatusCounter;
        CurrentStatusCounter = currentStatusCounter;
        PresentationId = presentationId;
        Damage = damage;
        DamageRank = damageRank;
        PreviousHp = previousHp;
        CurrentHp = currentHp;
        CandidateCount = candidateCount;
        AcceptedCount = acceptedCount;
        UsedRandomTieBreak = usedRandomTieBreak;
    }

    public BattleTurnEventKind Kind { get; }

    public BattleActorRef? Actor { get; }

    public BattleActorRef? Target { get; }

    public byte? ActionId { get; }

    public int? SelectedIndex { get; }

    public int? Trials { get; }

    public bool UsedFallback { get; }

    public byte? VisualId { get; }

    public byte? PreviousStatusCounter { get; }

    public byte? CurrentStatusCounter { get; }

    public byte? PresentationId { get; }

    public long? Damage { get; }

    public int? DamageRank { get; }

    public int? PreviousHp { get; }

    public int? CurrentHp { get; }

    public int? CandidateCount { get; }

    public int? AcceptedCount { get; }

    public bool UsedRandomTieBreak { get; }
}
