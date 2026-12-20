using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Actions;
using DbzLotss.RemakeCore.Battle.Events;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeCore.Random;

namespace DbzLotss.RemakeCore.Content;

public static class ContentActionExecutor
{
    public static IReadOnlyList<ContentActionChoice> GetActionChoices(
        ContentPackRuntimeCatalog runtime,
        BattleState state,
        BattleActorRef source)
    {
        ArgumentNullException.ThrowIfNull(runtime);
        ArgumentNullException.ThrowIfNull(state);

        var sourceRecord = ResolveActor(state, source);
        var list = runtime.ActionSelectionCatalog.GetList(sourceRecord.CardId);
        var choices = new List<ContentActionChoice>();
        var displayList = ActionListDisplayIterator.Collect(list);
        foreach (var displayEntry in displayList.Entries)
        {
            var entry = displayEntry.Entry;
            if (entry.ActionId == 0)
            {
                continue;
            }

            var actionRef = runtime.ActionRefs.TryGetValue(entry.ActionId, out var refValue)
                ? refValue
                : throw new KeyNotFoundException($"Unknown runtime action id ${entry.ActionId:X2}.");
            var action = runtime.GetAction(entry.ActionId);
            choices.Add(new ContentActionChoice(
                displayEntry.EntryIndex,
                entry.ActionId,
                actionRef,
                action.Type,
                action.Target,
                entry.KiCost,
                entry.KiCost <= sourceRecord.CurrentKi,
                entry.Metadata,
                entry.Scale));
        }

        return choices;
    }

    public static ContentActionExecutionResult SelectAndExecute(
        ContentPackRuntimeCatalog runtime,
        BattleState state,
        BattleActorRef source,
        ContentActionExecutionOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(runtime);
        ArgumentNullException.ThrowIfNull(state);
        options ??= new ContentActionExecutionOptions();

        var sourceRecord = ResolveActor(state, source);
        var actionSelection = ActionSelector.SelectAutomaticAction(
            source.Side,
            sourceRecord,
            runtime.ActionSelectionCatalog,
            options.ActionResolver);

        if (actionSelection.ActionId == 0)
        {
            return new ContentActionExecutionResult(source, options.Target, actionSelection, null);
        }

        var target = options.Target ?? FindFirstLivingOpponent(state, source.Side);
        var executionCount = Math.Max(1, options.AttackCount);
        return ExecuteActionChain(
            runtime,
            state,
            source,
            target,
            actionSelection,
            options.Random,
            executionCount);
    }

    public static IReadOnlyList<ContentTargetChoice> GetTargetChoices(
        ContentPackRuntimeCatalog runtime,
        BattleState state,
        BattleActorRef source,
        string actionRef)
    {
        ArgumentNullException.ThrowIfNull(runtime);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentException.ThrowIfNullOrWhiteSpace(actionRef);

        var choice = GetActionChoices(runtime, state, source)
            .FirstOrDefault(candidate => string.Equals(candidate.ActionRef, actionRef, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException($"Action '{actionRef}' is not available for actor {source.Side}[{source.Index}].");
        return GetTargetChoices(state, source, runtime.GetAction(choice.RuntimeActionId).Target);
    }

    public static ContentActionExecutionResult SelectAndExecuteChoice(
        ContentPackRuntimeCatalog runtime,
        BattleState state,
        BattleActorRef source,
        string actionRef,
        ContentActionExecutionOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(runtime);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentException.ThrowIfNullOrWhiteSpace(actionRef);
        options ??= new ContentActionExecutionOptions();

        var sourceRecord = ResolveActor(state, source);
        var choice = GetActionChoices(runtime, state, source)
            .FirstOrDefault(candidate => string.Equals(candidate.ActionRef, actionRef, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException($"Action '{actionRef}' is not available for actor {source.Side}[{source.Index}].");

        if (!choice.IsAffordable)
        {
            throw new InvalidOperationException(
                $"Action '{actionRef}' costs {choice.KiCost} KI, but actor {source.Side}[{source.Index}] has {sourceRecord.CurrentKi}.");
        }

        var targetChoices = GetTargetChoices(state, source, runtime.GetAction(choice.RuntimeActionId).Target);
        var target = ResolveManualTarget(options.Target, targetChoices, actionRef);
        var executionCount = Math.Max(1, options.AttackCount);

        sourceRecord.ActionCursor = (byte)((choice.Index + 1) %
            runtime.ActionSelectionCatalog.GetList(sourceRecord.CardId).Entries.Count);
        sourceRecord.ActionId = choice.RuntimeActionId;
        sourceRecord.ActionMetadata = choice.Metadata;
        sourceRecord.ActionScale = choice.Scale;

        var selection = new ActionSelectionResult(
            choice.RuntimeActionId,
            choice.Index,
            trials: 1,
            usedFallback: false,
            choice.Metadata,
            choice.Scale);
        return ExecuteActionChain(
            runtime,
            state,
            source,
            target,
            selection,
            options.Random,
            executionCount);
    }

    private static BattleActorRef? ResolveManualTarget(
        BattleActorRef? requestedTarget,
        IReadOnlyList<ContentTargetChoice> targetChoices,
        string actionRef)
    {
        if (requestedTarget is null)
        {
            return targetChoices.FirstOrDefault(choice => choice.IsDefault)?.Actor ??
                targetChoices.FirstOrDefault()?.Actor;
        }

        if (targetChoices.Any(choice => choice.Actor.Equals(requestedTarget.Value)))
        {
            return requestedTarget.Value;
        }

        throw new InvalidOperationException(
            $"Actor {requestedTarget.Value.Side}[{requestedTarget.Value.Index}] is not a valid target for action '{actionRef}'.");
    }

    private static BattleRecord ResolveActor(BattleState state, BattleActorRef actor)
    {
        var records = actor.Side == BattleSide.Player ? state.PlayerRecords : state.OpponentRecords;
        if (actor.Index < 0 || actor.Index >= records.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(actor), $"Actor {actor.Side}[{actor.Index}] is outside the battle state.");
        }

        return records[actor.Index];
    }

    private static BattleActorRef FindFirstLivingOpponent(BattleState state, BattleSide side)
    {
        var targetSide = side == BattleSide.Player ? BattleSide.Opponent : BattleSide.Player;
        var records = targetSide == BattleSide.Player ? state.PlayerRecords : state.OpponentRecords;

        for (var index = 0; index < records.Count; index++)
        {
            if (BattleRecordFlags.IsLivingPresent(records[index]))
            {
                return new BattleActorRef(targetSide, index);
            }
        }

        for (var index = 0; index < records.Count; index++)
        {
            if (records[index].CurrentHp > 0)
            {
                return new BattleActorRef(targetSide, index);
            }
        }

        throw new InvalidDataException($"No living {targetSide} target is available.");
    }

    private static IReadOnlyList<ContentTargetChoice> GetTargetChoices(
        BattleState state,
        BattleActorRef source,
        string selector)
    {
        var targetSide = source.Side == BattleSide.Player ? BattleSide.Opponent : BattleSide.Player;
        var normalized = string.IsNullOrWhiteSpace(selector)
            ? "opponent"
            : selector.Trim().ToLowerInvariant();
        return normalized switch
        {
            "self" or "source" => BuildTargetChoices(
                LivingActors(state, source.Side).Where(actor => actor.Equals(source)),
                source),
            "target" or "opponent" => BuildTargetChoices(LivingActors(state, targetSide)),
            "ally" or "all-allies" => BuildTargetChoices(LivingActors(state, source.Side), source),
            "all-opponents" => BuildTargetChoices(LivingActors(state, targetSide)),
            "all-combatants" => BuildTargetChoices(
                LivingActors(state, BattleSide.Player).Concat(LivingActors(state, BattleSide.Opponent)),
                source),
            "all-records" => BuildTargetChoices(
                AllActors(state, BattleSide.Player).Concat(AllActors(state, BattleSide.Opponent)),
                source),
            "field" => Array.Empty<ContentTargetChoice>(),
            _ => throw new InvalidDataException($"Unsupported action target selector '{selector}'.")
        };
    }

    private static IEnumerable<BattleActorRef> AllActors(BattleState state, BattleSide side)
    {
        var records = side == BattleSide.Player ? state.PlayerRecords : state.OpponentRecords;
        for (var index = 0; index < records.Count; index++)
        {
            yield return new BattleActorRef(side, index);
        }
    }

    private static IReadOnlyList<ContentTargetChoice> BuildTargetChoices(
        IEnumerable<BattleActorRef> actors,
        BattleActorRef? preferredDefault = null)
    {
        var list = actors.ToList();
        var defaultIndex = -1;
        if (preferredDefault is BattleActorRef preferred)
        {
            defaultIndex = list.FindIndex(actor => actor.Equals(preferred));
        }

        if (defaultIndex < 0 && list.Count > 0)
        {
            defaultIndex = 0;
        }

        return list
            .Select((actor, index) => new ContentTargetChoice(actor, isDefault: index == defaultIndex))
            .ToArray();
    }

    private static IEnumerable<BattleActorRef> LivingActors(BattleState state, BattleSide side)
    {
        var records = side == BattleSide.Player ? state.PlayerRecords : state.OpponentRecords;
        for (var index = 0; index < records.Count; index++)
        {
            if (records[index].CurrentHp > 0)
            {
                yield return new BattleActorRef(side, index);
            }
        }
    }

    private static ContentActionExecutionResult ExecuteActionChain(
        ContentPackRuntimeCatalog runtime,
        BattleState state,
        BattleActorRef source,
        BattleActorRef? target,
        ActionSelectionResult actionSelection,
        IRandomSource? random,
        int executionCount)
    {
        if (actionSelection.ActionId == 0)
        {
            return new ContentActionExecutionResult(source, target, actionSelection, null);
        }

        var result = ExecuteSingleAction(runtime, state, source, target, actionSelection, random);
        if (executionCount <= 1 || !result.ExecutedAction)
        {
            return result;
        }

        var followUps = new List<ContentActionExecutionResult>(executionCount - 1);
        var repeatedTarget = result.Target;
        var remaining = Math.Max(1, executionCount) - 1;
        for (var index = 0; index < remaining; index++)
        {
            followUps.Add(ExecuteSingleAction(runtime, state, source, repeatedTarget, actionSelection, random));
        }

        return new ContentActionExecutionResult(
            source,
            repeatedTarget,
            actionSelection,
            result.EffectResult,
            followUps);
    }

    private static ContentActionExecutionResult ExecuteSingleAction(
        ContentPackRuntimeCatalog runtime,
        BattleState state,
        BattleActorRef source,
        BattleActorRef? target,
        ActionSelectionResult actionSelection,
        IRandomSource? random)
    {
        var effectResult = ContentEffectExecutor.ExecuteAction(
            runtime,
            new ContentEffectContext(state, source, target, random),
            actionSelection.ActionId);

        return new ContentActionExecutionResult(source, target, actionSelection, effectResult);
    }
}
