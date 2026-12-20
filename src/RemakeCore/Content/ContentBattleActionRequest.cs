using DbzLotss.RemakeCore.Battle.Events;

namespace DbzLotss.RemakeCore.Content;

public sealed class ContentBattleActionRequest
{
    public ContentBattleActionRequest(
        BattleActorRef source,
        string? actionRef = null,
        BattleActorRef? target = null)
    {
        Source = source;
        ActionRef = string.IsNullOrWhiteSpace(actionRef) ? null : actionRef;
        Target = target;
    }

    public BattleActorRef Source { get; }

    public string? ActionRef { get; }

    public BattleActorRef? Target { get; }
}
