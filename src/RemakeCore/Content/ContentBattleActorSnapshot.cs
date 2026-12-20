using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Events;

namespace DbzLotss.RemakeCore.Content;

public sealed class ContentBattleActorSnapshot
{
    public ContentBattleActorSnapshot(
        BattleActorRef actor,
        string characterId,
        string cardId,
        BattleRecord record)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(characterId);
        ArgumentException.ThrowIfNullOrWhiteSpace(cardId);
        ArgumentNullException.ThrowIfNull(record);

        Actor = actor;
        CharacterId = characterId;
        CardId = cardId;
        CurrentHp = record.CurrentHp;
        MaxHp = record.MaxHp;
        CurrentKi = record.CurrentKi;
        MaxKi = record.MaxKi;
        Attack = record.Attack;
        Defense = record.Defense;
        Speed = record.Speed;
        BaseBattlePower = record.BaseBattlePower;
        EffectiveBattlePower = record.EffectiveBattlePower;
        RuntimeCardId = record.CardId;
        RuntimeActionId = record.ActionId;
        IsDefeated = record.CurrentHp <= 0;
        Statuses = new Dictionary<string, int>(record.Statuses, StringComparer.OrdinalIgnoreCase);
        Flags = record.Flags.ToArray();
    }

    public BattleActorRef Actor { get; }

    public string CharacterId { get; }

    public string CardId { get; }

    public int CurrentHp { get; }

    public int MaxHp { get; }

    public int CurrentKi { get; }

    public int MaxKi { get; }

    public int Attack { get; }

    public int Defense { get; }

    public int Speed { get; }

    public long BaseBattlePower { get; }

    public long EffectiveBattlePower { get; }

    public byte RuntimeCardId { get; }

    public byte RuntimeActionId { get; }

    public bool IsDefeated { get; }

    public IReadOnlyDictionary<string, int> Statuses { get; }

    public IReadOnlyList<string> Flags { get; }
}
