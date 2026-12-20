using DbzLotss.RemakeCore.Battle.Actions;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeCore.Battle.Events;
using DbzLotss.RemakeCore.Random;

namespace DbzLotss.RemakeCore.Battle.Turns;

public sealed class BattleTurnRunner
{
    private readonly ActionSelectionCatalog actionCatalog;
    private readonly IActionResolver actionResolver;
    private readonly IRandomSource random;

    public BattleTurnRunner(
        ActionSelectionCatalog actionCatalog,
        IRandomSource random,
        IActionResolver? actionResolver = null)
    {
        this.actionCatalog = actionCatalog;
        this.random = random;
        this.actionResolver = actionResolver ?? IdentityActionResolver.Instance;
    }

    public BattleTurnResult Run(BattleState state, BattleTurnOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        options ??= new BattleTurnOptions();
        var events = new List<BattleTurnEvent>();

        TurnPrioritySelector.MarkSpecialActionRecords(state.PlayerRecords, state.OpponentRecords);

        var selection = TurnPrioritySelector.Select(
            state.ActiveSide,
            state.PlayerRecords,
            state.OpponentRecords,
            random);

        if (!selection.FoundRecord || selection.Record is null)
        {
            events.Add(new BattleTurnEvent(
                BattleTurnEventKind.NoEligibleActor,
                candidateCount: selection.CandidateCount,
                acceptedCount: selection.AcceptedCount));

            return new BattleTurnResult(
                state.ActiveSide,
                selection,
                new StatusTurnResult(false, null, 0, 0),
                null,
                null,
                null,
                events);
        }

        state.ActiveSlot = selection.Record;
        var actor = new BattleActorRef(state.ActiveSide, selection.RecordIndex);
        events.Add(new BattleTurnEvent(
            BattleTurnEventKind.PrioritySelected,
            actor: actor,
            candidateCount: selection.CandidateCount,
            acceptedCount: selection.AcceptedCount,
            usedRandomTieBreak: selection.UsedRandomTieBreak));

        var status = TurnControl.ConsumeStatusTurn(selection.Record);
        if (status.SkippedAction)
        {
            events.Add(new BattleTurnEvent(
                BattleTurnEventKind.StatusSkipped,
                actor: actor,
                visualId: status.VisualId,
                previousStatusCounter: status.PreviousStatusCounter,
                currentStatusCounter: status.CurrentStatusCounter));

            return new BattleTurnResult(state.ActiveSide, selection, status, null, null, null, events);
        }

        var action = ActionSelector.SelectAutomaticAction(
            state.ActiveSide,
            selection.Record,
            actionCatalog,
            actionResolver);
        events.Add(new BattleTurnEvent(
            action.ActionId == 0 ? BattleTurnEventKind.ActionSuppressed : BattleTurnEventKind.ActionSelected,
            actor: actor,
            actionId: action.ActionId,
            selectedIndex: action.SelectedIndex,
            trials: action.Trials,
            usedFallback: action.UsedFallback));

        var targetSide = state.ActiveSide == BattleSide.Player ? BattleSide.Opponent : BattleSide.Player;
        var target = FindTarget(state, targetSide);
        if (target is null)
        {
            events.Add(new BattleTurnEvent(BattleTurnEventKind.NoTarget, actor: actor));
            return new BattleTurnResult(state.ActiveSide, selection, status, action, null, null, events);
        }

        var targetRef = new BattleActorRef(targetSide, target.Value.Index);
        events.Add(new BattleTurnEvent(BattleTurnEventKind.TargetSelected, actor: actor, target: targetRef));
        if (action.ActionId == 0)
        {
            return new BattleTurnResult(state.ActiveSide, selection, status, action, null, null, events);
        }

        var damage = DamageFormula.Calculate(new DamageFormulaInput
        {
            AttackerEffectiveBattlePower = selection.Record.EffectiveBattlePower,
            DefenderEffectiveBattlePower = target.Value.Record.EffectiveBattlePower,
            AttackCardValue = BattleModeFlags.ResolveAttackCardValue(selection.Record, state.BattleModeFlags),
            DefenseCardValue = target.Value.Record.CardDefense,
            DefenseRepeatCounter = options.DefenseRepeatCounter,
            AttackScale = BattleModeFlags.ResolveAttackScaleSource(selection.Record, state.BattleModeFlags),
            AttackScaleModifier = options.AttackScaleModifier != 0
                ? options.AttackScaleModifier
                : state.AttackScaleModifier,
            DoubleAttackScale = options.DoubleAttackScale || ShouldDoubleAttackScale(state, actor, selection.Record),
            DefenseScale = target.Value.Record.DefenseScale,
            TargetMaxHp = target.Value.Record.MaxHp,
            Entry = options.DamageFormulaEntry
        });
        var postDamageHitCount = 1;
        var postDamageRank = damage.Rank;
        if (options.ApplyActionPropertyFlags)
        {
            var propertyResult = ActionPropertyFlagConsumer.Apply(
                action.Metadata,
                postDamageHitCount,
                postDamageRank);
            postDamageHitCount = propertyResult.HitCount;
            postDamageRank = propertyResult.Rank;
        }

        events.Add(new BattleTurnEvent(
            BattleTurnEventKind.DamageCalculated,
            actor: actor,
            target: targetRef,
            damage: damage.Damage,
            damageRank: postDamageRank));

        var postDamage = PostDamageController.Apply(
            target.Value.Record,
            new PostDamageInput
            {
                HitCount = postDamageHitCount,
                Rank = postDamageRank,
                Damage = damage.Damage,
                TargetSide = targetSide,
                SideSkipMode = options.SideSkipMode,
                ScenarioId = options.ScenarioId,
                BodySwitchState = options.BodySwitchState
            });
        events.Add(new BattleTurnEvent(
            BattleTurnEventKind.PresentationSelected,
            actor: actor,
            target: targetRef,
            presentationId: postDamage.PresentationId));

        if (postDamage.PreviousHp != postDamage.CurrentHp)
        {
            events.Add(new BattleTurnEvent(
                BattleTurnEventKind.HpChanged,
                actor: actor,
                target: targetRef,
                damage: damage.Damage,
                previousHp: postDamage.PreviousHp,
                currentHp: postDamage.CurrentHp));
        }

        if (postDamage.Defeated)
        {
            events.Add(new BattleTurnEvent(
                BattleTurnEventKind.ActorDefeated,
                actor: actor,
                target: targetRef,
                presentationId: postDamage.PresentationId,
                currentHp: postDamage.CurrentHp));
        }

        return new BattleTurnResult(state.ActiveSide, selection, status, action, damage, postDamage, events);
    }

    private static TargetSelection? FindTarget(BattleState state, BattleSide side)
    {
        var records = side == BattleSide.Player ? state.PlayerRecords : state.OpponentRecords;
        for (var index = 0; index < records.Count; index++)
        {
            var record = records[index];
            if (BattleRecordFlags.IsLivingPresent(record))
            {
                return new TargetSelection(record, index);
            }
        }

        for (var index = 0; index < records.Count; index++)
        {
            var record = records[index];
            if (record.CurrentHp > 0)
            {
                return new TargetSelection(record, index);
            }
        }

        return null;
    }

    private static bool ShouldDoubleAttackScale(BattleState state, BattleActorRef actor, BattleRecord record)
    {
        return actor.Side == BattleSide.Player &&
            actor.Index == 0 &&
            record.CardAttack == 9 &&
            (state.Card9AttackScaleState & 0x40) != 0;
    }

    private readonly record struct TargetSelection(BattleRecord Record, int Index);
}
