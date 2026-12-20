using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Actions;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeCore.Battle.Power;

namespace DbzLotss.RemakeGame;

public enum ExchangePhase { Prepared, ImpactApplied, Complete }

public sealed record OriginalExchangeContext
{
    public byte RandomLatch { get; init; }
    public byte ModeFlags { get; init; }
    public byte FlowFlags { get; init; }
    public byte StagedMode { get; init; }
    public byte RepeatCounter { get; init; } = 1;
    public byte AttackScaleModifier { get; init; }
    public bool ActorIsSlot1400 { get; init; } = true;
    public byte Card9ScaleState { get; init; }
    public byte SideSkipState { get; init; }
    public int ScenarioId { get; init; }
    public byte ScenarioStage { get; init; }
    public int BodySwitchState { get; init; }
    public bool EnergyBeamDebuffAlreadyApplied { get; init; }
    internal OriginalBodySwitchExchangeState? BodySwitch { get; init; }
    internal DbzLotss.RemakeCore.Random.OriginalRandomState? RandomState { get; init; }
    internal bool NativeReselected { get; init; }
}

/// <summary>A selected-action exchange. Scheduling, follow-up selection, and rendering remain caller-owned.</summary>
public sealed partial class OriginalBattleExchange
{
    private readonly BattleRecord actor;
    private readonly BattleRecord target;
    private readonly ActionListEntry action;
    private readonly OriginalExchangeContext context;
    private readonly byte statusBit;
    private readonly byte statusAmount;
    private readonly OriginalGameData data;
    private readonly int completionKiCost;
    private readonly BattleRecord? completionActor;
    private bool followUpConsidered;
    private BattleResultState? animationResult;
    internal bool BodySwitchBound { get; private set; }

    private OriginalBattleExchange(OriginalGameData data, BattleRecord actor, BattleRecord target,
        ActionListEntry action, OriginalExchangeContext context, int? followUpCount = null, int? completionKiCost = null,
        byte followUpEffect = 0x12, bool counterattack = false, BattleRecord? completionActor = null,
        BattleResultState? retainedProjectileResult = null)
    {
        this.data = data;
        this.actor = actor;
        this.target = target;
        this.action = action;
        this.context = context;
        this.completionKiCost = completionKiCost ?? action.KiCost;
        this.completionActor = completionActor;
        IsCounterattack = counterattack;
        IsFollowUp = followUpCount.HasValue && !counterattack;
        FollowUpEffect = IsFollowUp ? followUpEffect : null;
        StatusTurn = IsFollowUp || IsCounterattack ? new(false, null, actor.StatusCounter, actor.StatusCounter) : TurnControl.ConsumeStatusTurn(actor);
        if (StatusTurn.SkippedAction) return;

        BodySwitchBound = context.BodySwitch is not null;
        context.BodySwitch?.Begin(actor, target, context, IsFollowUp || IsCounterattack, followUpEffect);

        // A counter uses physical side data without consuming or replacing the
        // defender's queued action. Its ordinary turn still owns those fields.
        if (!IsCounterattack)
        {
            actor.ActionId = action.ActionId;
            actor.ActionMetadata = action.Metadata;
            actor.ActionScale = action.Scale;
        }
        context.BodySwitch?.UpdateWorking();
        if (!IsFollowUp && !IsCounterattack && action.ActionId is 0x1E or 0x20)
            context.BodySwitch?.PrepareFormPresentation((byte)(action.ActionId + 0x1F));
        if (retainedProjectileResult is not null)
        {
            // 05:8B6A sends Double Kienzan straight to effect58. Only the
            // follow-up count changes; no repeated-target or damage pass runs.
            InitialResultCount = followUpCount!.Value;
            Result = new(InitialResultCount, retainedProjectileResult.Rank,
                retainedProjectileResult.Damage24, retainedProjectileResult.Companion);
            context.BodySwitch?.RetainCalculatedResult(Result);
            return;
        }
        if (!IsFollowUp && !IsCounterattack && action.ActionId is 0x35 or 0x36)
        {
            SpiritBombChargeState = (byte)context.BodySwitch!.Memory.ReadByte(0xC37);
            SpiritBombEffect = action.ActionId == 0x36 ? (byte)0x55 :
                (SpiritBombChargeState & 0x40) != 0 ? (byte)0x54 : (byte)0x59;
        }
        if (!IsFollowUp && !IsCounterattack && action.ActionId is 0x33 or 0x34)
            context.BodySwitch!.PrepareKaioken((byte)(action.ActionId + 0x1F));
        var actorBp = EffectiveBp(actor);
        var targetBp = EffectiveBp(target);
        var physical = data.ResolveActionChoice(actor.CardId, 0, actor.CardAttack);
        var accuracy = (context.ModeFlags & 2) != 0 ? physical.Metadata : action.Metadata;
        InitialResultCount = followUpCount ?? BattleResultAccumulator.Calculate(actor, target, actorBp, targetBp, accuracy,
            context.RandomLatch, context.ModeFlags, context.StagedMode, context.RepeatCounter);
        var modifier = InitialResultCount == 0 ? 1 : context.AttackScaleModifier;
        if (action.ActionId is 0x17 or 0x18 or 0x1C or 0x1E or 0x20 or 0x30 or 0x31 or 0x32 or 0x33 or 0x34 or 0x35 or 0x36 or 0x37 || IsProjectileFollowUp)
            context.BodySwitch?.RetainProjectileCalculation(IsFollowUp ? followUpEffect : SpiritBombEffect ?? (byte)(action.ActionId + 0x1F),
                (byte)modifier, context.RepeatCounter);
        var scale = (context.ModeFlags & 0x0A) != 0 ? physical.Scale : action.Scale;
        var defense = target.Defense;
        if ((context.FlowFlags & 0x40) != 0)
        {
            if (action.ActionId == 0x21) defense >>= 1;
            if ((target.OriginalStatusGate & 0x0C) != 0) defense = (defense >> 1) + (defense >> 2);
        }
        Formula = DamageFormula.Calculate(new DamageFormulaInput
        {
            AttackerEffectiveBattlePower = actorBp,
            DefenderEffectiveBattlePower = targetBp,
            AttackCardValue = (context.ModeFlags & 2) != 0 ? actor.CardDefense : actor.CardAttack,
            DefenseCardValue = target.CardDefense,
            DefenseRepeatCounter = context.RepeatCounter,
            AttackScale = scale,
            AttackScaleModifier = modifier,
            DoubleAttackScale = context.ActorIsSlot1400 && CardBattlePower.GetOriginalCardClass(actor.CardId) == 9 &&
                (context.Card9ScaleState & 0x40) != 0,
            DefenseScale = defense,
            TargetMaxHp = target.MaxHp,
            Entry = IsFollowUp ? DamageFormulaEntry.ShiftBy4 : DamageFormulaEntry.ShiftBy3
        });
        var hit = InitialResultCount;
        var rank = Formula.Rank;
        // 05:B9D3..BA02 overrides only the player-side damage rank for
        // encounter 05. The formula's magnitude remains intact for effects.
        if (context.ScenarioId == 5 && context.ActorIsSlot1400)
        {
            if (context.ScenarioStage == 2) rank = rank < 2 ? 1 : 3;
            else if (context.ScenarioStage < 2) rank &= 1;
        }
        if (IsFollowUp)
        {
            Result = BattleResultState.FromDamage(Formula.Damage, hit, Math.Max(1, rank));
            context.BodySwitch?.RetainCalculatedResult(Result);
            return;
        }
        statusBit = action.ActionId switch { 4 or 0x1F => 1, 0x1A => 2, _ => 0 };
        if (statusBit != 0)
        {
            var amount = StatusCounterMechanics.ResolveSharedAmount(actorBp, targetBp, context.RandomLatch);
            hit = rank = amount == 0 ? 0 : 2;
            statusAmount = action.ActionId == 0x1A && amount != 0 ? (byte)1 : amount;
        }
        var prepass = BattleResultState.FromDamage(Formula.Damage, hit, rank);
        if (action.ActionId == 9) prepass = DemonWavePrepass.Apply(prepass, context.StagedMode);
        if (action.ActionId == 0x2F && (target.CurrentHp >> 2) == 0)
            prepass = new(prepass.HitCount, 1, prepass.Damage24, prepass.Companion);
        if (action.ActionId == 0x2E) prepass = context.BodySwitch!.Prepare(prepass);
        if (action.ActionId == 0x25) prepass = context.BodySwitch!.PrepareDefenseBoost();
        if (action.ActionId is 0x21 or 0x22) prepass = context.BodySwitch!.PrepareControlSkill((byte)(action.ActionId + 0x1F), (byte)modifier);
        if (action.ActionId == 0x40) prepass = context.BodySwitch!.PrepareCopy((byte)modifier);
        var flags = ActionPropertyFlagConsumer.Apply(data.ActionFlags(action.ActionId), prepass.HitCount, prepass.Rank);
        Result = new(flags.HitCount, flags.Rank, prepass.Damage24, prepass.Companion);
        if (action.ActionId == 0x2D)
        {
            Result = context.BodySwitch!.PrepareKiDrainArithmetic();
            // Zero-byte transfer can lower rank during A435, after the
            // original skill presentation. Keep that earlier visual result.
            animationResult = Result;
        }
        context.BodySwitch?.RetainCalculatedResult(Result);
    }

    public ExchangePhase Phase { get; private set; }
    public OriginalBattleExchange? Continuation { get; private set; }
    public bool IsFollowUp { get; }
    public bool IsCounterattack { get; }
    public byte? FollowUpEffect { get; }
    public bool IsPhysicalFollowUp => FollowUpEffect == 0x12;
    public bool IsProjectileFollowUp => FollowUpEffect is 0x57 or 0x58 or 0x5D;
    internal OriginalBattleAnimationRequest? ProjectileOrigin { get; set; }
    public OriginalExchangeContext Context => context;
    public FollowUpGateResult? FollowUpDecision { get; private set; }
    public int InitialResultCount { get; }
    public DamageFormulaResult? Formula { get; }
    public BattleResultState? Result { get; private set; }
    internal BattleResultState AnimationResult => animationResult ?? Result!;
    public StatusTurnResult StatusTurn { get; }
    public PostDamageResult? HpResult { get; private set; }
    public ActionKiConsumptionResult? KiResult { get; private set; }
    public byte AppliedStatusAmount { get; private set; }
    public bool AppliedDefenseDebuff { get; private set; }
    public byte AppliedFollowUpFlags1528 { get; private set; }
    public byte AppliedFollowUpFlags1527 { get; private set; }
    public byte ActionId => action.ActionId;
    internal byte? SpiritBombEffect { get; }
    internal byte SpiritBombChargeState { get; }
    internal byte BodySwitchAnimationState => context.BodySwitch?.AnimationState ?? 0;
    internal OriginalCompletionProgress? PrepareBodySwitchProgress(byte randomLatch) =>
        BodySwitchBound ? context.BodySwitch!.PrepareProgress(randomLatch) : null;
    internal void RecordBodySwitchProgress() { if (BodySwitchBound) context.BodySwitch!.RecordAppliedProgress(); }

    public static OriginalBattleExchange Prepare(OriginalGameData data, BattleRecord actor, BattleRecord target,
        int actionListIndex, OriginalExchangeContext context) => Prepare(data, actor, target, actionListIndex, context, null);

    internal static OriginalBattleExchange Prepare(OriginalGameData data, BattleRecord actor, BattleRecord target,
        int actionListIndex, OriginalExchangeContext context, ActionListEntry? refreshedAction)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(context);
        if (context.BodySwitch is { } body)
            context = context with { BodySwitchState = body.Memory.ReadByte(0x15F1), ScenarioId = body.Memory.ReadByte(0xEA3) };
        if (ReferenceEquals(actor, target)) throw new ArgumentException("These exchanges require an opposing target.");
        if (actor.CurrentHp <= 0 || target.CurrentHp <= 0) throw new InvalidOperationException("An exchange requires living combatants.");
        if (actor.HasStatusSkip)
            return new(data, actor, target, data.ResolveActionChoice(actor.CardId, 0, actor.CardAttack), context);
        var action = refreshedAction ?? data.ResolveActionChoice(actor.CardId, actionListIndex, actor.CardAttack,
            (byte)(context.BodySwitch?.Memory.ReadByte(0xC37) ?? 0));
        if (!SupportsAction(action.ActionId, context.BodySwitch is not null))
            throw new NotSupportedException($"Action {action.ActionId} still needs its original exchange route connected.");
        if (action.ActionId != 0 && actor.Mode != 5 && !context.NativeReselected) throw new InvalidOperationException("This skill requires a Ki card.");
        // Original materialization/policy overrides can exceed remaining Ki; completion clamps the debit.
        if (refreshedAction is null && actor.CurrentKi < action.KiCost) throw new InvalidOperationException("Not enough Ki for this skill.");
        return new(data, actor, target, action, context);
    }

    // Energy Beam0E uses the ordinary damage path. Energy Barrage0F also
    // uses the existing selected-turn B7AC scale setup, like actions03/07.
    public static bool SupportsAction(byte actionId) => actionId is <= 0x0A or 0x0C or 0x0D or 0x0E or 0x0F or 0x10 or 0x11 or 0x12 or 0x13 or 0x14 or 0x15 or 0x16 or 0x17 or 0x18 or 0x19 or 0x1A or 0x1B or 0x1C or 0x1D or 0x1F or 0x20 or 0x23 or 0x24 or 0x26 or 0x27 or 0x28 or 0x29 or 0x2A or 0x2B or 0x2F or 0x37 or 0x3F;
    internal static bool SupportsAction(byte actionId, bool hasOriginalContext) =>
        SupportsAction(actionId) || hasOriginalContext && (actionId is 0x1E or 0x21 or 0x22 or 0x25 or 0x2C or 0x2D or 0x2E or 0x30 or 0x31 or 0x32 or 0x33 or 0x34 or 0x35 or 0x36 or 0x40);

    public OriginalBattleExchange? TryPreparePhysicalFollowUp(byte currentEffectId, byte randomLatch,
        byte currentFlowFlags, byte flags1527 = 0, byte flags1528 = 0)
        => TryPrepareFollowUpCore(currentEffectId, randomLatch, currentFlowFlags, flags1527, flags1528, false);

    public OriginalBattleExchange? TryPrepareFollowUp(byte currentEffectId, byte randomLatch,
        byte currentFlowFlags, byte flags1527 = 0, byte flags1528 = 0)
        => TryPrepareFollowUpCore(currentEffectId, randomLatch, currentFlowFlags, flags1527, flags1528, true);

    private OriginalBattleExchange? TryPrepareFollowUpCore(byte currentEffectId, byte randomLatch,
        byte currentFlowFlags, byte flags1527, byte flags1528, bool allowProjectile)
    {
        RequirePhase(ExchangePhase.ImpactApplied);
        if (IsFollowUp)
            throw new NotSupportedException("This continuation API connects the first follow-up only.");
        if (followUpConsidered) throw new InvalidOperationException("Follow-up was already considered.");
        followUpConsidered = true;
        if (StatusTurn.SkippedAction || actor.CurrentHp <= 0 || target.CurrentHp <= 0) return null;
        flags1527 |= AppliedFollowUpFlags1527;
        flags1528 |= AppliedFollowUpFlags1528;
        var gate = PhysicalFollowUpGate.Evaluate(actor, target, Result!, currentEffectId, randomLatch,
            context.ModeFlags, currentFlowFlags, context.StagedMode, flags1527, flags1528);
        FollowUpDecision = gate;
        if (!gate.Succeeded) return null;
        // 8B5E still selects the ordinary12 continuation for5E's
        // identity21 miss-tail. Only36/37/51 select distinct streams.
        var projectileEffect = currentEffectId switch { 0x36 => (byte)0x57, 0x37 => (byte)0x5D, 0x51 => (byte)0x58, _ => (byte)0 };
        if (projectileEffect == 0x58 && context.BodySwitch is null)
            throw new NotSupportedException("Double Kienzan continuation requires its original battle context.");
        if (projectileEffect != 0 ? !allowProjectile : flags1527 == 0x20 && currentEffectId != 0x5E)
            throw new NotSupportedException("Projectile follow-up presentation routes require their own continuation.");
        var nextContext = context with
        {
            RandomLatch = randomLatch, ModeFlags = gate.ModeFlags, FlowFlags = gate.FlowFlags,
            RepeatCounter = currentEffectId == 0x51 ? context.RepeatCounter : unchecked((byte)(context.RepeatCounter + 1)),
            // $14D3 survives the first damage calculation into $85:B7FC.
            // A zero-hit first strike sets it to one before the follow-up.
            AttackScaleModifier = InitialResultCount == 0 ? (byte)1 : context.AttackScaleModifier
        };
        // $8B5E clears working +$12, but keeps side data. Completion reads the original long-record skill.
        var preserveSkill = projectileEffect != 0 && flags1527 == 0x20 && flags1528 == 0;
        var followUpAction = new ActionListEntry(action.SelectorKey, preserveSkill ? action.ActionId : (byte)0, 0, action.Metadata, action.Scale);
        var next = new OriginalBattleExchange(data, actor, target, followUpAction, nextContext, gate.Count, completionKiCost,
            projectileEffect == 0 ? (byte)0x12 : projectileEffect,
            retainedProjectileResult: currentEffectId == 0x51 ? Result : null);
        Continuation = next;
        // The follow-up owns completion; the first impact must not charge Ki early.
        Phase = ExchangePhase.Complete;
        return next;
    }

    public void ApplyImpact()
    {
        RequirePhase(ExchangePhase.Prepared);
        if (!StatusTurn.SkippedAction)
        {
            if (FollowUpEffect == 0x58)
            {
                context.BodySwitch!.ApplyOrdinarySkill(0x58, Result!);
                AppliedFollowUpFlags1527 = (byte)context.BodySwitch.Memory.ReadByte(0x1527);
                AppliedFollowUpFlags1528 = (byte)context.BodySwitch.Memory.ReadByte(0x1528);
                Phase = ExchangePhase.ImpactApplied; return;
            }
            if (!IsFollowUp && action.ActionId == 0x1E)
            {
                context.BodySwitch!.ApplyGreatApe(Result!);
                AppliedFollowUpFlags1527 = (byte)context.BodySwitch.Memory.ReadByte(0x1527);
                AppliedFollowUpFlags1528 = (byte)context.BodySwitch.Memory.ReadByte(0x1528);
                Phase = ExchangePhase.ImpactApplied; return;
            }
            if (!IsFollowUp && action.ActionId is 0x33 or 0x34)
            {
                context.BodySwitch!.ApplyKaioken((byte)(action.ActionId + 0x1F), Result!);
                AppliedFollowUpFlags1527 = (byte)context.BodySwitch.Memory.ReadByte(0x1527);
                AppliedFollowUpFlags1528 = (byte)context.BodySwitch.Memory.ReadByte(0x1528);
                Phase = ExchangePhase.ImpactApplied; return;
            }
            if (SpiritBombEffect is { } spirit)
            {
                context.BodySwitch!.ApplyOrdinarySkill(spirit, Result!);
                AppliedFollowUpFlags1527 = (byte)context.BodySwitch.Memory.ReadByte(0x1527);
                AppliedFollowUpFlags1528 = (byte)context.BodySwitch.Memory.ReadByte(0x1528);
                Phase = ExchangePhase.ImpactApplied; return;
            }
            if (action.ActionId == 0x2E)
            {
                context.BodySwitch!.Apply(Result!); Phase = ExchangePhase.ImpactApplied; return;
            }
            if (action.ActionId == 0x2C)
            {
                context.BodySwitch!.ApplyPowerBoost(Result!); Phase = ExchangePhase.ImpactApplied; return;
            }
            if (action.ActionId == 0x25)
            {
                context.BodySwitch!.ApplyDefenseBoost(Result!); Phase = ExchangePhase.ImpactApplied; return;
            }
            if (action.ActionId == 0x2D)
            {
                Result = context.BodySwitch!.ApplyKiDrain(Result!); Phase = ExchangePhase.ImpactApplied; return;
            }
            if(action.ActionId==0x40)
            {
                context.BodySwitch!.ApplyCopy(Result!);
                AppliedFollowUpFlags1527=(byte)context.BodySwitch.Memory.ReadByte(0x1527);
                AppliedFollowUpFlags1528=(byte)context.BodySwitch.Memory.ReadByte(0x1528);
                Phase=ExchangePhase.ImpactApplied;return;
            }
            if (!IsFollowUp && action.ActionId is 0x15 or 0x16 or 0x17 or 0x18 or 0x1C or 0x20 or 0x21 or 0x22 or 0x26 or 0x27 or 0x28 or 0x29 or 0x2A or 0x2B or 0x30 or 0x31 or 0x32 or 0x37 or 0x3F && context.BodySwitch is not null)
            {
                if (action.ActionId == 0x31) animationResult = Result;
                context.BodySwitch.ApplyOrdinarySkill((byte)(action.ActionId + 0x1F), Result!);
                AppliedFollowUpFlags1527 = (byte)context.BodySwitch.Memory.ReadByte(0x1527);
                AppliedFollowUpFlags1528 = (byte)context.BodySwitch.Memory.ReadByte(0x1528);
                if (action.ActionId == 0x22) AppliedStatusAmount = (byte)((context.RandomLatch & 3) == 0 ? 2 : 1);
                if (action.ActionId == 0x31)
                {
                    Result = context.BodySwitch.CurrentResult;
                    if (Result.HitCount != 0 && AppliedFollowUpFlags1527 == 2)
                        AppliedStatusAmount = (byte)((context.RandomLatch & 1) + 1);
                }
                Phase = ExchangePhase.ImpactApplied; return;
            }
            if (!IsFollowUp && action.ActionId is 0x17 or 0x18) AppliedFollowUpFlags1527 = 0x20;
            if (action.ActionId == 0x3F && actor.CardId == 0x21) AppliedFollowUpFlags1527 = 0x20;
            // The original effect32/56 branch sets1528.7 even on a miss. The
            // later BA8B gate must retain it when this exchange owns impact.
            if (action.ActionId is 0x13 or 0x37) AppliedFollowUpFlags1528 = 0x80;
            // 05:A7AC applies effect2B at result application, after the formula
            // was calculated, even when the attack misses.
            if (action.ActionId == 0x0C && !context.EnergyBeamDebuffAlreadyApplied)
            {
                var half = (target.Defense & 255) >> 1;
                target.Defense = target.DefenseScale = half + (half >> 1);
                AppliedDefenseDebuff = true;
            }
            if (action.ActionId == 0x2F)
            {
                // A6BA returns out of ordinary damage even on a weak hit.
                // A solid hit replaces the result's displayed damage with the
                // transferred quarter; healing is uncapped and word-sized.
                if (Result!.HitCount != 0 && Result.Rank >= 2)
                {
                    var amount = target.CurrentHp >> 2;
                    target.CurrentHp -= amount;
                    actor.CurrentHp = (actor.CurrentHp + amount) & 0xFFFF;
                    Result = new(Result.HitCount, Result.Rank, amount, Result.Companion);
                }
            }
            else if (statusBit != 0)
            {
                if (statusAmount != 0)
                {
                    StatusCounterMechanics.Apply(target, statusBit, statusAmount);
                    AppliedStatusAmount = statusAmount;
                }
            }
            else
            {
                var targetSlot = context.ActorIsSlot1400 ? DamageExchangeSlot.Slot1440 : DamageExchangeSlot.Slot1400;
                HpResult = PostDamageController.Apply(target, Result!, targetSlot, context.SideSkipState,
                    context.ScenarioId, context.BodySwitchState);
            }
            context.BodySwitch?.RecordOrdinaryImpact(Result!, HpResult?.Defeated == true);
        }
        Phase = ExchangePhase.ImpactApplied;
    }

    public void Complete(byte? completionFlowFlags = null)
    {
        RequirePhase(ExchangePhase.ImpactApplied);
        if (BodySwitchBound)
        {
            var charged = completionActor ?? actor;
            var previous = charged.CurrentKi;
            var copied = context.BodySwitch!.Complete(completionFlowFlags ?? context.FlowFlags, action.ActionId == 0x0D);
            KiResult = new(previous, charged.CurrentKi, checked((ushort)(copied.KiCost ?? 0)));
            Phase = ExchangePhase.Complete; return;
        }
        if (!StatusTurn.SkippedAction && ((completionFlowFlags ?? context.FlowFlags) & 0x0D) == 0)
            KiResult = ActionKiConsumption.Apply(completionActor ?? actor, checked((ushort)completionKiCost));
        // 05:8B0B's effect2C hook removes the active source through the same
        // KO cleanup as defeated targets, independently of target damage/hits.
        if (!StatusTurn.SkippedAction && action.ActionId == 0x0D)
            PostDamageController.ApplyKoCleanup(actor);
        Phase = ExchangePhase.Complete;
    }

    private void RequirePhase(ExchangePhase expected)
    {
        if (Phase != expected) throw new InvalidOperationException($"Expected phase {expected}, actual {Phase}.");
    }

    private static long EffectiveBp(BattleRecord record) => CardBattlePower.CalculateEffectiveBattlePower(record,
        id => CardBattlePower.IsSpecialCardAttribute(CardBattlePower.GetOriginalCardAttribute(id)));
}
