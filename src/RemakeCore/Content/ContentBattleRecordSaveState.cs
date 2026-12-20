using DbzLotss.RemakeCore.Battle;

namespace DbzLotss.RemakeCore.Content;

public sealed class ContentBattleRecordSaveState
{
    public byte SlotFlags { get; set; }

    public string CardRef { get; set; } = "";

    public byte Level { get; set; }

    public string QueuedCardRef { get; set; } = "";

    public byte ActorPoseState { get; set; }

    public byte PreviousCardId { get; set; }

    public int CurrentHp { get; set; }

    public int CurrentKi { get; set; }

    public int MaxKi { get; set; }

    public int Attack { get; set; }

    public int Defense { get; set; }

    public int Speed { get; set; }

    public long BaseBattlePower { get; set; }

    public long EffectiveBattlePower { get; set; }

    public int MaxHp { get; set; }

    public int DefenseScale { get; set; }

    public byte PriorityValue { get; set; }

    public string ActionRef { get; set; } = "";

    public byte ActionCursor { get; set; }

    public byte CardAttack { get; set; }

    public byte CardDefense { get; set; }

    public byte Mode { get; set; }

    public byte Control { get; set; }

    public byte StatusCounter { get; set; }

    public byte OriginalStatusGate { get; set; }

    public byte FavoriteCardStyle { get; set; }

    public byte ActionMetadata { get; set; }

    public byte ActionScale { get; set; }

    public byte CardLinkedActionScale { get; set; }

    public byte CurrentEffectId { get; set; }

    public Dictionary<string, int> Statuses { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public List<string> Flags { get; set; } = new();

    public static ContentBattleRecordSaveState FromRecord(
        ContentPackRuntimeCatalog runtime,
        BattleRecord record)
    {
        ArgumentNullException.ThrowIfNull(runtime);
        ArgumentNullException.ThrowIfNull(record);

        var cardRef = runtime.CardRefs.TryGetValue(record.CardId, out var resolvedCardRef)
            ? resolvedCardRef
            : throw new InvalidDataException($"Unknown runtime card id ${record.CardId:X2}.");
        var actionRef = record.ActionId == 0
            ? ""
            : runtime.ActionRefs.TryGetValue(record.ActionId, out var resolvedActionRef)
                ? resolvedActionRef
                : throw new InvalidDataException($"Unknown runtime action id ${record.ActionId:X2}.");
        var queuedCardRef = record.QueuedCardId == 0
            ? ""
            : runtime.CardRefs.TryGetValue(record.QueuedCardId, out var resolvedQueuedCardRef)
                ? resolvedQueuedCardRef
                : throw new InvalidDataException($"Unknown runtime queued card id ${record.QueuedCardId:X2}.");

        return new ContentBattleRecordSaveState
        {
            SlotFlags = record.SlotFlags,
            CardRef = cardRef,
            Level = record.Level,
            QueuedCardRef = queuedCardRef,
            ActorPoseState = record.ActorPoseState,
            PreviousCardId = record.PreviousCardId,
            CurrentHp = record.CurrentHp,
            CurrentKi = record.CurrentKi,
            MaxKi = record.MaxKi,
            Attack = record.Attack,
            Defense = record.Defense,
            Speed = record.Speed,
            BaseBattlePower = record.BaseBattlePower,
            EffectiveBattlePower = record.EffectiveBattlePower,
            MaxHp = record.MaxHp,
            DefenseScale = record.DefenseScale,
            PriorityValue = record.PriorityValue,
            ActionRef = actionRef,
            ActionCursor = record.ActionCursor,
            CardAttack = record.CardAttack,
            CardDefense = record.CardDefense,
            Mode = record.Mode,
            Control = record.Control,
            StatusCounter = record.StatusCounter,
            OriginalStatusGate = record.OriginalStatusGate,
            FavoriteCardStyle = record.FavoriteCardStyle,
            ActionMetadata = record.ActionMetadata,
            ActionScale = record.ActionScale,
            CardLinkedActionScale = record.CardLinkedActionScale,
            CurrentEffectId = record.CurrentEffectId,
            Statuses = new Dictionary<string, int>(record.Statuses, StringComparer.OrdinalIgnoreCase),
            Flags = record.Flags.OrderBy(flag => flag, StringComparer.OrdinalIgnoreCase).ToList()
        };
    }

    public BattleRecord ToRecord(ContentPackRuntimeCatalog runtime)
    {
        ArgumentNullException.ThrowIfNull(runtime);
        ArgumentException.ThrowIfNullOrWhiteSpace(CardRef);
        ValidateNonNegative(CurrentHp, nameof(CurrentHp));
        ValidateNonNegative(CurrentKi, nameof(CurrentKi));
        ValidateNonNegative(MaxKi, nameof(MaxKi));
        ValidateNonNegative(Attack, nameof(Attack));
        ValidateNonNegative(Defense, nameof(Defense));
        ValidateNonNegative(Speed, nameof(Speed));
        ValidateNonNegative(BaseBattlePower, nameof(BaseBattlePower));
        ValidateNonNegative(EffectiveBattlePower, nameof(EffectiveBattlePower));
        ValidateNonNegative(MaxHp, nameof(MaxHp));
        ValidateNonNegative(DefenseScale, nameof(DefenseScale));

        var record = new BattleRecord
        {
            SlotFlags = SlotFlags,
            CardId = runtime.GetCardId(CardRef),
            Level = Level,
            QueuedCardId = string.IsNullOrWhiteSpace(QueuedCardRef) ? (byte)0 : runtime.GetCardId(QueuedCardRef),
            ActorPoseState = ActorPoseState,
            PreviousCardId = PreviousCardId,
            CurrentHp = CurrentHp,
            CurrentKi = CurrentKi,
            MaxKi = MaxKi,
            Attack = Attack,
            Defense = Defense,
            Speed = Speed,
            BaseBattlePower = BaseBattlePower,
            EffectiveBattlePower = EffectiveBattlePower,
            MaxHp = MaxHp,
            DefenseScale = DefenseScale,
            PriorityValue = PriorityValue,
            ActionId = string.IsNullOrWhiteSpace(ActionRef) ? (byte)0 : runtime.GetActionId(ActionRef),
            ActionCursor = ActionCursor,
            CardAttack = CardAttack,
            CardDefense = CardDefense,
            Mode = Mode,
            Control = Control,
            StatusCounter = StatusCounter,
            OriginalStatusGate = OriginalStatusGate,
            FavoriteCardStyle = FavoriteCardStyle,
            ActionMetadata = ActionMetadata,
            ActionScale = ActionScale,
            CardLinkedActionScale = CardLinkedActionScale,
            CurrentEffectId = CurrentEffectId
        };

        foreach (var (statusId, duration) in Statuses ?? new Dictionary<string, int>())
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(statusId);
            ValidateNonNegative(duration, $"status '{statusId}'");
            record.Statuses[statusId] = duration;
        }

        foreach (var flag in Flags ?? new List<string>())
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(flag);
            record.Flags.Add(flag);
        }

        return record;
    }

    private static void ValidateNonNegative(long value, string field)
    {
        if (value < 0)
        {
            throw new InvalidDataException($"Battle record {field} cannot be negative.");
        }
    }
}
