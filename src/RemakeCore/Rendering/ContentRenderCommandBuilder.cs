using DbzLotss.RemakeCore.Content;
using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeCore.Rendering;

public static class ContentRenderCommandBuilder
{
    public static IReadOnlyList<ContentRenderCommand> FromActionResult(
        ContentActionExecutionResult result,
        ContentAssetResolver? assets = null)
    {
        ArgumentNullException.ThrowIfNull(result);
        var commands = new List<ContentRenderCommand>();
        AddFromActionResult(result, commands, assets);
        return commands;
    }

    public static IReadOnlyList<ContentRenderCommand> FromRoundResult(
        ContentBattleRoundResult result,
        ContentAssetResolver? assets = null)
    {
        ArgumentNullException.ThrowIfNull(result);

        var commands = new List<ContentRenderCommand>();
        foreach (var action in result.Actions)
        {
            commands.AddRange(FromActionResult(action, assets));
        }

        return commands;
    }

    public static IReadOnlyList<ContentRenderCommand> FromLoopResult(
        ContentBattleLoopResult result,
        ContentAssetResolver? assets = null)
    {
        ArgumentNullException.ThrowIfNull(result);

        var commands = new List<ContentRenderCommand>();
        foreach (var round in result.Rounds)
        {
            commands.AddRange(FromRoundResult(round, assets));
        }

        return commands;
    }

    public static ContentRenderCommand FromEffectEvent(
        ContentEffectEvent effectEvent,
        ContentAssetResolver? assets = null)
    {
        ArgumentNullException.ThrowIfNull(effectEvent);

        return new ContentRenderCommand(
            MapKind(effectEvent.Kind),
            actor: effectEvent.Actor,
            target: effectEvent.Target,
            effectId: effectEvent.EffectId,
            operation: effectEvent.Operation,
            stat: effectEvent.Stat,
            statusId: effectEvent.StatusId,
            flagId: effectEvent.FlagId,
            asset: assets?.ResolveEvent(effectEvent),
            amount: effectEvent.Amount,
            previousValue: effectEvent.PreviousValue,
            currentValue: effectEvent.CurrentValue,
            durationTurns: effectEvent.DurationTurns,
            waitMs: effectEvent.WaitMs);
    }

    private static ContentRenderCommandKind MapKind(ContentEffectEventKind kind)
    {
        return kind switch
        {
            ContentEffectEventKind.EffectTriggered => ContentRenderCommandKind.EffectStarted,
            ContentEffectEventKind.OperationSkipped => ContentRenderCommandKind.OperationSkipped,
            ContentEffectEventKind.HpChanged => ContentRenderCommandKind.HpChanged,
            ContentEffectEventKind.KiChanged => ContentRenderCommandKind.KiChanged,
            ContentEffectEventKind.StatChanged => ContentRenderCommandKind.StatChanged,
            ContentEffectEventKind.StatusApplied => ContentRenderCommandKind.StatusApplied,
            ContentEffectEventKind.StatusCleared => ContentRenderCommandKind.StatusCleared,
            ContentEffectEventKind.FlagSet => ContentRenderCommandKind.FlagSet,
            ContentEffectEventKind.FlagCleared => ContentRenderCommandKind.FlagCleared,
            ContentEffectEventKind.SpriteRequested => ContentRenderCommandKind.SpriteRequested,
            ContentEffectEventKind.SoundRequested => ContentRenderCommandKind.SoundRequested,
            ContentEffectEventKind.WaitRequested => ContentRenderCommandKind.WaitRequested,
            _ => throw new InvalidDataException($"Unsupported content effect event kind '{kind}'.")
        };
    }

    private static void AddFromActionResult(
        ContentActionExecutionResult result,
        List<ContentRenderCommand> commands,
        ContentAssetResolver? assets)
    {
        if (result.EffectResult is not null)
        {
            foreach (var effectEvent in result.EffectResult.Events)
            {
                commands.Add(FromEffectEvent(effectEvent, assets));
            }
        }

        if (result.FollowUps.Count == 0)
        {
            return;
        }

        foreach (var followUp in result.FollowUps)
        {
            AddFromActionResult(followUp, commands, assets);
        }
    }
}
