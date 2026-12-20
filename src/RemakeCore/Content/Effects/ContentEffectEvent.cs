using DbzLotss.RemakeCore.Battle.Events;

namespace DbzLotss.RemakeCore.Content.Effects;

public sealed class ContentEffectEvent
{
    public ContentEffectEvent(
        ContentEffectEventKind kind,
        BattleActorRef? actor = null,
        BattleActorRef? target = null,
        string effectId = "",
        string operation = "",
        string stat = "",
        string statusId = "",
        string flagId = "",
        string spriteId = "",
        string soundId = "",
        int amount = 0,
        long previousValue = 0,
        long currentValue = 0,
        int durationTurns = 0,
        int waitMs = 0)
    {
        Kind = kind;
        Actor = actor;
        Target = target;
        EffectId = effectId;
        Operation = operation;
        Stat = stat;
        StatusId = statusId;
        FlagId = flagId;
        SpriteId = spriteId;
        SoundId = soundId;
        Amount = amount;
        PreviousValue = previousValue;
        CurrentValue = currentValue;
        DurationTurns = durationTurns;
        WaitMs = waitMs;
    }

    public ContentEffectEventKind Kind { get; }

    public BattleActorRef? Actor { get; }

    public BattleActorRef? Target { get; }

    public string EffectId { get; }

    public string Operation { get; }

    public string Stat { get; }

    public string StatusId { get; }

    public string FlagId { get; }

    public string SpriteId { get; }

    public string SoundId { get; }

    public int Amount { get; }

    public long PreviousValue { get; }

    public long CurrentValue { get; }

    public int DurationTurns { get; }

    public int WaitMs { get; }
}
