using System.Text.Json.Serialization;

namespace DbzLotss.RemakeCore.Battle;

public sealed class BattleRecordSnapshot
{
    public byte SlotFlags { get; set; }

    public byte CardId { get; set; }

    public byte Level { get; set; }

    public byte QueuedCardId { get; set; }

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

    public byte ActionId { get; set; }

    public byte ActionCursor { get; set; }

    public byte CardAttack { get; set; }

    public byte CardDefense { get; set; }

    public byte Mode { get; set; }

    public byte Control { get; set; }

    public byte StatusCounter { get; set; }

    public byte OriginalStatusGate { get; set; }

    public byte FavoriteCardStyle { get; set; }

    public byte OriginalRosterIndex { get; set; }

    public byte ActionMetadata { get; set; }

    public byte ActionScale { get; set; }

    public byte CardLinkedActionScale { get; set; }

    public byte CurrentEffectId { get; set; }

    [JsonObjectCreationHandling(JsonObjectCreationHandling.Populate)]
    public Dictionary<string, int> Statuses { get; } = new(StringComparer.OrdinalIgnoreCase);

    [JsonObjectCreationHandling(JsonObjectCreationHandling.Populate)]
    public HashSet<string> Flags { get; } = new(StringComparer.OrdinalIgnoreCase);

    public static BattleRecordSnapshot FromRecord(BattleRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);

        var snapshot = new BattleRecordSnapshot
        {
            SlotFlags = record.SlotFlags,
            CardId = record.CardId,
            Level = record.Level,
            QueuedCardId = record.QueuedCardId,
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
            ActionId = record.ActionId,
            ActionCursor = record.ActionCursor,
            CardAttack = record.CardAttack,
            CardDefense = record.CardDefense,
            Mode = record.Mode,
            Control = record.Control,
            StatusCounter = record.StatusCounter,
            OriginalStatusGate = record.OriginalStatusGate,
            FavoriteCardStyle = record.FavoriteCardStyle,
            OriginalRosterIndex = record.OriginalRosterIndex,
            ActionMetadata = record.ActionMetadata,
            ActionScale = record.ActionScale,
            CardLinkedActionScale = record.CardLinkedActionScale,
            CurrentEffectId = record.CurrentEffectId
        };

        foreach (var (statusId, duration) in record.Statuses)
        {
            snapshot.Statuses[statusId] = duration;
        }

        foreach (var flag in record.Flags)
        {
            snapshot.Flags.Add(flag);
        }

        return snapshot;
    }

    public BattleRecord ToRecord()
    {
        var record = new BattleRecord();
        ApplyTo(record);
        return record;
    }

    public void ApplyTo(BattleRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);

        record.SlotFlags = SlotFlags;
        record.CardId = CardId;
        record.Level = Level;
        record.QueuedCardId = QueuedCardId;
        record.ActorPoseState = ActorPoseState;
        record.PreviousCardId = PreviousCardId;
        record.CurrentHp = CurrentHp;
        record.CurrentKi = CurrentKi;
        record.MaxKi = MaxKi;
        record.Attack = Attack;
        record.Defense = Defense;
        record.Speed = Speed;
        record.BaseBattlePower = BaseBattlePower;
        record.EffectiveBattlePower = EffectiveBattlePower;
        record.MaxHp = MaxHp;
        record.DefenseScale = DefenseScale;
        record.PriorityValue = PriorityValue;
        record.ActionId = ActionId;
        record.ActionCursor = ActionCursor;
        record.CardAttack = CardAttack;
        record.CardDefense = CardDefense;
        record.Mode = Mode;
        record.Control = Control;
        record.StatusCounter = StatusCounter;
        record.OriginalStatusGate = OriginalStatusGate;
        record.FavoriteCardStyle = FavoriteCardStyle;
        record.OriginalRosterIndex = OriginalRosterIndex;
        record.ActionMetadata = ActionMetadata;
        record.ActionScale = ActionScale;
        record.CardLinkedActionScale = CardLinkedActionScale;
        record.CurrentEffectId = CurrentEffectId;

        record.Statuses.Clear();
        foreach (var (statusId, duration) in Statuses)
        {
            record.Statuses[statusId] = duration;
        }

        record.Flags.Clear();
        foreach (var flag in Flags)
        {
            record.Flags.Add(flag);
        }
    }
}
