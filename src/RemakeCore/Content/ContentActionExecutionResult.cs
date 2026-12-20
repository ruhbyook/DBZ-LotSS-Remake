using DbzLotss.RemakeCore.Battle.Actions;
using DbzLotss.RemakeCore.Battle.Events;
using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeCore.Content;

public sealed class ContentActionExecutionResult
{
    public ContentActionExecutionResult(
        BattleActorRef source,
        BattleActorRef? target,
        ActionSelectionResult actionSelection,
        ContentEffectResult? effectResult,
        IReadOnlyList<ContentActionExecutionResult>? followUps = null)
    {
        Source = source;
        Target = target;
        ActionSelection = actionSelection;
        EffectResult = effectResult;
        FollowUps = followUps is null ? Array.Empty<ContentActionExecutionResult>() : followUps.ToArray();
    }

    public BattleActorRef Source { get; }

    public BattleActorRef? Target { get; }

    public ActionSelectionResult ActionSelection { get; }

    public ContentEffectResult? EffectResult { get; }

    public bool ExecutedAction => ActionSelection.ActionId != 0 && EffectResult is not null;

    public IReadOnlyList<ContentActionExecutionResult> FollowUps { get; }
}
