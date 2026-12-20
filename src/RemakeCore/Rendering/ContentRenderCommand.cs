using DbzLotss.RemakeCore.Battle.Events;
using DbzLotss.RemakeCore.Content;

namespace DbzLotss.RemakeCore.Rendering;

public sealed class ContentRenderCommand
{
    public ContentRenderCommand(
        ContentRenderCommandKind kind,
        BattleActorRef? actor = null,
        BattleActorRef? target = null,
        string effectId = "",
        string operation = "",
        string stat = "",
        string statusId = "",
        string flagId = "",
        ResolvedContentAsset? asset = null,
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
        Asset = asset;
        Amount = amount;
        PreviousValue = previousValue;
        CurrentValue = currentValue;
        DurationTurns = durationTurns;
        WaitMs = waitMs;
    }

    public ContentRenderCommandKind Kind { get; }

    public BattleActorRef? Actor { get; }

    public BattleActorRef? Target { get; }

    public string EffectId { get; }

    public string Operation { get; }

    public string Stat { get; }

    public string StatusId { get; }

    public string FlagId { get; }

    public ResolvedContentAsset? Asset { get; }

    public int Amount { get; }

    public long PreviousValue { get; }

    public long CurrentValue { get; }

    public int DurationTurns { get; }

    public int WaitMs { get; }
}
