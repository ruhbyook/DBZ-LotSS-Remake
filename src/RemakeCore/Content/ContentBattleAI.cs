using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Events;
using DbzLotss.RemakeCore.Random;

namespace DbzLotss.RemakeCore.Content;

public sealed class ContentBattleDecision
{
    public ContentBattleDecision(string actionRef, BattleActorRef? target, int ruleIndex)
    {
        ActionRef = actionRef;
        Target = target;
        RuleIndex = ruleIndex;
    }

    public string ActionRef { get; }

    public BattleActorRef? Target { get; }

    public int RuleIndex { get; }
}

public static class ContentBattleAI
{
    public static BehaviorDefinition? GetBehaviorFor(
        ContentPack pack,
        string characterRef)
    {
        ArgumentNullException.ThrowIfNull(pack);
        if (string.IsNullOrWhiteSpace(characterRef))
        {
            return null;
        }

        var character = pack.Characters.FirstOrDefault(
            candidate => string.Equals(candidate.Id, characterRef, StringComparison.OrdinalIgnoreCase));
        if (character is null || string.IsNullOrWhiteSpace(character.BehaviorRef))
        {
            return null;
        }

        return pack.Behaviors.FirstOrDefault(
            candidate => string.Equals(candidate.Id, character.BehaviorRef, StringComparison.OrdinalIgnoreCase));
    }

    public static ContentBattleDecision? Decide(
        ContentBattleSession session,
        BattleActorRef source,
        IRandomSource? random = null)
    {
        ArgumentNullException.ThrowIfNull(session);
        var characterRef = ResolveCharacterRef(session, source);
        var behavior = GetBehaviorFor(session.Pack, characterRef);
        if (behavior is null || behavior.Rules.Count == 0)
        {
            return null;
        }

        var sourceRecord = ResolveActor(session.State, source);
        var maxHp = sourceRecord.MaxHp > 0 ? sourceRecord.MaxHp : 1;
        var hpPercent = sourceRecord.CurrentHp * 100 / maxHp;
        var choices = session.GetActionChoices(source);

        for (var index = 0; index < behavior.Rules.Count; index++)
        {
            var rule = behavior.Rules[index];
            if (!EvaluateCondition(rule, session, sourceRecord, hpPercent, random))
            {
                continue;
            }

            var choice = SelectChoice(rule, choices, session.Runtime);
            if (choice is null)
            {
                if (string.Equals(rule.Action, "cursorFallback", StringComparison.OrdinalIgnoreCase))
                {
                    return null;
                }

                continue;
            }

            var target = ResolveTarget(rule, session, source, choice.ActionRef);
            return new ContentBattleDecision(choice.ActionRef, target, index);
        }

        return null;
    }

    private static bool EvaluateCondition(
        BehaviorRule rule,
        ContentBattleSession session,
        BattleRecord sourceRecord,
        int hpPercent,
        IRandomSource? random)
    {
        switch (rule.Condition.ToLowerInvariant())
        {
            case "always":
                return true;
            case "selfhpbelowpercent":
                return hpPercent < rule.Threshold;
            case "selfkiatleast":
                return sourceRecord.CurrentKi >= rule.Amount;
            case "chance":
                if (random is null)
                {
                    return rule.Amount >= 100;
                }

                var roll = random.NextByte() % 100;
                return roll < rule.Amount;
            case "flagset":
                return session.State.GlobalFlags.Contains(rule.FlagId);
            case "flagclear":
                return !session.State.GlobalFlags.Contains(rule.FlagId);
            default:
                return false;
        }
    }

    private static ContentActionChoice? SelectChoice(
        BehaviorRule rule,
        IReadOnlyList<ContentActionChoice> choices,
        ContentPackRuntimeCatalog runtime)
    {
        var affordable = choices.Where(choice => choice.IsAffordable).ToList();
        if (affordable.Count == 0)
        {
            return null;
        }

        switch (rule.Action.ToLowerInvariant())
        {
            case "useaction":
                return affordable.FirstOrDefault(
                    choice => string.Equals(choice.ActionRef, rule.ActionRef, StringComparison.OrdinalIgnoreCase));
            case "prefertag":
                return affordable.FirstOrDefault(choice =>
                {
                    var action = runtime.GetAction(choice.RuntimeActionId);
                    return action.Tags.Any(
                        tag => string.Equals(tag, rule.Tag, StringComparison.OrdinalIgnoreCase));
                });
            case "highestkicost":
                return affordable.OrderByDescending(choice => choice.KiCost).ThenBy(choice => choice.Index).First();
            case "lowestkicost":
                return affordable.OrderBy(choice => choice.KiCost).ThenBy(choice => choice.Index).First();
            case "cursorfallback":
                return null;
            default:
                return null;
        }
    }

    private static BattleActorRef? ResolveTarget(
        BehaviorRule rule,
        ContentBattleSession session,
        BattleActorRef source,
        string actionRef)
    {
        var selector = string.IsNullOrWhiteSpace(rule.TargetSelector)
            ? "default"
            : rule.TargetSelector.ToLowerInvariant();

        if (selector == "default")
        {
            return null;
        }

        if (selector == "self")
        {
            return source;
        }

        var targetChoices = session.GetTargetChoices(source, actionRef);
        if (targetChoices.Count == 0)
        {
            return null;
        }

        switch (selector)
        {
            case "firstalive":
                return targetChoices[0].Actor;
            case "lowesthpenemy":
                return PickEnemyByHp(targetChoices, session, source.Side, ascending: true);
            case "highesthpenemy":
                return PickEnemyByHp(targetChoices, session, source.Side, ascending: false);
            default:
                return null;
        }
    }

    private static BattleActorRef? PickEnemyByHp(
        IReadOnlyList<ContentTargetChoice> targetChoices,
        ContentBattleSession session,
        BattleSide sourceSide,
        bool ascending)
    {
        BattleActorRef? best = null;
        var bestHp = ascending ? int.MaxValue : int.MinValue;
        foreach (var choice in targetChoices)
        {
            if (choice.Actor.Side == sourceSide)
            {
                continue;
            }

            var record = ResolveActor(session.State, choice.Actor);
            if (record.CurrentHp <= 0)
            {
                continue;
            }

            if ((ascending && record.CurrentHp < bestHp) || (!ascending && record.CurrentHp > bestHp))
            {
                bestHp = record.CurrentHp;
                best = choice.Actor;
            }
        }

        return best;
    }

    private static string ResolveCharacterRef(ContentBattleSession session, BattleActorRef actor)
    {
        var refs = actor.Side == BattleSide.Player ? session.PlayerCharacterRefs : session.OpponentCharacterRefs;
        if (actor.Index < 0 || actor.Index >= refs.Count)
        {
            throw new ArgumentOutOfRangeException(
                nameof(actor),
                $"Actor {actor.Side}[{actor.Index}] is outside the battle session.");
        }

        return refs[actor.Index];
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
}
