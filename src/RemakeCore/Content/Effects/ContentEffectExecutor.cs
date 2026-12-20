using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeCore.Battle.Events;
using System.Globalization;

namespace DbzLotss.RemakeCore.Content.Effects;

public static class ContentEffectExecutor
{
    private const int MaxNestedEffectDepth = 8;
    private const long OriginalBattlePower24BitMax = 0xFFFFFF;

    /// <summary>
    /// Effect $4C drain-KI divisor lookup, ROM-verified at LoROM $05:A99A (PC 0x02A99A).
    /// First eight entries are used on the first hit; second eight on follow-up hits.
    /// Index = (rngByte &amp; 7) | (alreadyHitOnce ? 8 : 0).
    /// </summary>
    private static readonly byte[] OriginalDrainKiDivisorTable =
    {
        0x0A, 0x0B, 0x0C, 0x0D, 0x0E, 0x10, 0x12, 0x14,
        0x03, 0x04, 0x05, 0x06, 0x07, 0x08, 0x09, 0x0A
    };

    /// <summary>
    /// Active-slot card byte ($0100,Y +$01) value that the ROM treats as the &quot;Kaioken&quot; state
    /// for effect $52 (handler at LoROM $85:A87B / PC 0x02A87B).
    /// </summary>
    private const byte OriginalKaiokenCardId = 0x3A;

    /// <summary>
    /// Active-slot card byte that triggers effect $4B&apos;s quarter-BP path instead of the default half-BP path
    /// (CMP #$2F at $85:A73C inside handler $85:A700).
    /// </summary>
    private const byte OriginalBoostQuarterCardId = 0x2F;

    /// <summary>
    /// Per-record flag id used by effect $4B to enforce the once-per-target gate that the ROM
    /// stores in the $1529 bitfield keyed by $14C5&gt;&gt;4. The headless model has no per-target index,
    /// so a record-scoped flag is the closest faithful approximation.
    /// </summary>
    private const string OriginalBoostOnceFlag = "original.flag.boost_4b_used";

    /// <summary>
    /// Per-record flag id set by effect $52 when the active card is converted to the Kaioken state byte.
    /// Mirrors the ROM&apos;s $0C36=$80 sentinel that gates downstream Kaioken behaviour.
    /// </summary>
    private const string OriginalKaiokenStateFlag = "original.flag.kaioken_active";

    /// <summary>
    /// Per-record flag id used by effect $4C to mark that a previous hit has already drained KI in the
    /// current attack chain. Selects the second half of <see cref="OriginalDrainKiDivisorTable" />.
    /// </summary>
    private const string OriginalDrainKiHitFlag = "original.flag.drain_ki_followup";

    /// <summary>
    /// Per-record flag id set when effect $4C produces a zero-amount drain. Mirrors the ROM&apos;s
    /// $14CD=1 miss marker stored at $85:A841.
    /// </summary>
    private const string OriginalDrainKiMissFlag = "original.flag.drain_ki_missed";
    private const string OriginalCopyTransformedFlag = "original.flag.copy_transformed";
    private const int OriginalCard9LowStateMask = 0x03;
    private const int OriginalCard9PromotionGate = 0x10;
    private const int OriginalCard9BoostReadyState = 0x40;
    private const int OriginalCard9IntermediateState = 0x80;
    private const byte OriginalCard9IntermediateEffectId = 0xEE;
    private const byte OriginalCard9BoostReadyEffectId = 0xEF;
    private const string OriginalAttackScaleSpecialCardFlag = "original.flag.attack_scale_special_card";
    private const byte OriginalBattleHealEffectId = 0x63;
    private const string OriginalBattleHealSourceActorCounter = "original.global_counter.battle_heal_source_1401";
    private const string OriginalBattleHealTargetActorCounter = "original.global_counter.battle_heal_target_1441";
    private const string OriginalSupportStateCounter = "original.global_counter.support_state_073c";
    private const string OriginalSupportSubstepCounter = "original.global_counter.support_substep_073d";
    private const string OriginalSupportHpTargetCounter = "original.global_counter.support_hp_target_0740";
    private const string OriginalSupportKiTargetCounter = "original.global_counter.support_ki_target_0742";
    private const string OriginalSupportRoshiTargetLowCounter = "original.global_counter.support_roshi_target_0744";
    private const string OriginalSupportRoshiTargetHighCounter = "original.global_counter.support_roshi_target_0746";
    private const string OriginalActiveEffectContextCounter = "original.global_counter.active_effect_context_0d7c";
    private const string OriginalSupportBranch0061Counter = "original.global_counter.support_branch_0061";
    private const string OriginalSupportDirectPage47Counter = "original.global_counter.direct_page_47";
    private const string OriginalSupportDelayCounter = "original.global_counter.support_delay_073f";
    private const string OriginalSupportLoopCounter = "original.global_counter.support_loop_0d62";
    private const string OriginalSupportPresentationFlag = "original.global_flag.support_presentation_073b_40";
    private const string OriginalSupportPuarFlag = "original.global_flag.support_0c35_bit3";
    private const string OriginalSupportKaioFlag = "original.global_flag.support_0c35_bit5";
    private const int OriginalBodySwitchPendingState = 1;
    private const int OriginalBodySwitchRemovalState = 0x80;
    private const int OriginalBodySwitchStagedState = 2;
    private const byte OriginalCaptainGinyuActorId = 0x31;
    private const byte OriginalCaptainGinyuStyle = 0x04;
    private const string OriginalBodySwitchRemovalToken = "original.event_token.18";
    private const string OriginalBattlePhaseCounter = "original.global_counter.battle_phase_b6";
    private const string OriginalHitCountCounter = "original.global_counter.hit_count_14cc";
    private const string OriginalResultRankCounter = "original.global_counter.result_rank_14cd";
    private const string OriginalResultDamageLowCounter = "original.global_counter.result_damage_low_14cf";
    private const string OriginalStagedBattleCounter = "original.global_counter.presentation_14e8";
    private const string OriginalKienzan1527Flag = "original.global_flag.kienzan_1527";
    private const string OriginalKienzan1528Flag = "original.global_flag.kienzan_1528";
    private const string OriginalFollowUpSetupCounter = "original.global_counter.follow_up_setup_id";
    private const string OriginalFollowUpEffectCounter = "original.global_counter.follow_up_effect_id";
    private const string OriginalSpiritBombCounter = "original.global_counter.spirit_bomb_0c37";
    private const int OriginalSpiritBombPhase = 3;
    private const int OriginalSpiritBombChargedBit = 0x40;
    private const string OriginalBodySwitchSupportFlag = "original.global_flag.body_switch_support_01ee";
    private const string OriginalBattleControllerPhaseCounter = "original.global_counter.battle_controller_phase_ab";
    private const string OriginalBattleControllerSubphaseCounter = "original.global_counter.battle_controller_subphase_ac";

    public static ContentEffectResult ExecuteAction(
        ContentPackRuntimeCatalog runtime,
        ContentEffectContext context,
        byte actionId)
    {
        ArgumentNullException.ThrowIfNull(runtime);
        ArgumentNullException.ThrowIfNull(context);

        var action = runtime.GetAction(actionId);
        var events = new List<ContentEffectEvent>();
        foreach (var effectRef in action.EffectRefs)
        {
            ExecuteEffect(runtime, context, runtime.GetEffect(effectRef), events, depth: 0);
        }

        return new ContentEffectResult(events);
    }

    public static ContentEffectResult ExecuteEffect(
        ContentPackRuntimeCatalog runtime,
        ContentEffectContext context,
        string effectRef)
    {
        ArgumentNullException.ThrowIfNull(runtime);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentException.ThrowIfNullOrWhiteSpace(effectRef);

        var events = new List<ContentEffectEvent>();
        ExecuteEffect(runtime, context, runtime.GetEffect(effectRef), events, depth: 0);
        return new ContentEffectResult(events);
    }

    private static void ExecuteEffect(
        ContentPackRuntimeCatalog runtime,
        ContentEffectContext context,
        EffectDefinition effect,
        List<ContentEffectEvent> events,
        int depth)
    {
        if (depth > MaxNestedEffectDepth)
        {
            throw new InvalidDataException("Nested content effects exceeded the maximum depth.");
        }

        if (!ChancePasses(effect.Chance, context))
        {
            events.Add(new ContentEffectEvent(
                ContentEffectEventKind.OperationSkipped,
                actor: context.Source,
                target: context.Target,
                effectId: effect.Id,
                operation: "effectChance"));
            return;
        }

        events.Add(new ContentEffectEvent(
            ContentEffectEventKind.EffectTriggered,
            actor: context.Source,
            target: context.Target,
            effectId: effect.Id));

        foreach (var operation in effect.Operations)
        {
            ExecuteOperation(runtime, context, effect.Id, operation, events, depth);
        }
    }

    private static void ExecuteOperation(
        ContentPackRuntimeCatalog runtime,
        ContentEffectContext context,
        string effectId,
        EffectOperation operation,
        List<ContentEffectEvent> events,
        int depth)
    {
        if (!ChancePasses(operation.Chance, context))
        {
            events.Add(new ContentEffectEvent(
                ContentEffectEventKind.OperationSkipped,
                actor: context.Source,
                target: context.Target,
                effectId: effectId,
                operation: operation.Op));
            return;
        }

        switch (operation.Op)
        {
            case "modifyHp":
                foreach (var target in ResolveTargets(context, operation.Target))
                {
                    ApplyHpDelta(context, effectId, operation, target, events);
                }

                break;
            case "modifyKi":
                foreach (var target in ResolveTargets(context, operation.Target))
                {
                    ApplyKiDelta(context, effectId, operation, target, events);
                }

                break;
            case "modifyStat":
                foreach (var target in ResolveTargets(context, operation.Target))
                {
                    ApplyStatDelta(context, effectId, operation, target, events);
                }

                break;
            case "setStatHalfPlusQuarter":
                foreach (var target in ResolveTargets(context, operation.Target))
                {
                    SetStatHalfPlusQuarter(context, effectId, operation, target, events);
                }

                break;
            case "applyStatus":
                foreach (var target in ResolveTargets(context, operation.Target))
                {
                    ApplyStatus(context, effectId, operation, target, events);
                }

                break;
            case "applyStatusCounter":
                foreach (var target in ResolveTargets(context, operation.Target))
                {
                    ApplyStatusCounter(context, effectId, operation, target, events);
                }

                break;
            case "applySharedStatusCounter":
                foreach (var target in ResolveTargets(context, operation.Target))
                {
                    ApplySharedStatusCounter(context, effectId, operation, target, events);
                }

                break;
            case "clearStatus":
                foreach (var target in ResolveTargets(context, operation.Target))
                {
                    ClearStatus(context, effectId, operation, target, events);
                }

                break;
            case "setFlag":
                foreach (var target in ResolveTargets(context, operation.Target))
                {
                    SetFlag(context, effectId, operation, target, events);
                }

                break;
            case "clearFlag":
                foreach (var target in ResolveTargets(context, operation.Target))
                {
                    ClearFlag(context, effectId, operation, target, events);
                }

                break;
            case "setControlBits":
                foreach (var target in ResolveTargets(context, operation.Target))
                {
                    SetControlBits(context, effectId, operation, target, events);
                }

                break;
            case "transferHpQuarter":
                foreach (var target in ResolveTargets(context, operation.Target))
                {
                    TransferHpQuarterToSource(context, effectId, operation, target, events);
                }

                break;
            case "knockOut":
                foreach (var target in ResolveTargets(context, string.IsNullOrWhiteSpace(operation.Target) ? "target" : operation.Target))
                {
                    KnockOut(context, effectId, operation, target, events);
                }

                break;
            case "copyQueuedCardAndMultiplyBattlePower":
                foreach (var target in ResolveTargets(context, string.IsNullOrWhiteSpace(operation.Target) ? "self" : operation.Target))
                {
                    CopyQueuedCardAndMultiplyBattlePower(context, effectId, operation, target, events);
                }

                break;
            case "restoreQueuedCardAndDivideBattlePower":
                foreach (var target in ResolveTargets(context, string.IsNullOrWhiteSpace(operation.Target) ? "target" : operation.Target))
                {
                    RestoreQueuedCardAndDivideBattlePower(runtime, context, effectId, operation, target, events);
                }

                break;
            case "copyStrongestEligiblePlayerRecord":
                foreach (var target in ResolveTargets(context, string.IsNullOrWhiteSpace(operation.Target) ? "self" : operation.Target))
                {
                    CopyStrongestEligiblePlayerRecord(context, effectId, operation, target, events);
                }

                break;
            case "boostRandomActiveOpponentDefense":
                BoostRandomActiveOpponentDefense(context, effectId, operation, events);
                break;
            case "drainKiByDivisorTable":
                foreach (var target in ResolveTargets(context, string.IsNullOrWhiteSpace(operation.Target) ? "target" : operation.Target))
                {
                    DrainKiByDivisorTable(context, effectId, operation, target, events);
                }

                break;
            case "boostBattlePowerHalfOrQuarterOnce":
                foreach (var target in ResolveTargets(context, string.IsNullOrWhiteSpace(operation.Target) ? "self" : operation.Target))
                {
                    BoostBattlePowerHalfOrQuarterOnce(context, effectId, operation, target, events);
                }

                break;
            case "setKaiokenState":
                foreach (var target in ResolveTargets(context, string.IsNullOrWhiteSpace(operation.Target) ? "self" : operation.Target))
                {
                    SetKaiokenState(context, effectId, operation, target, events);
                }

                break;
            case "runEffect28StagedResultForce":
                RunEffect28StagedResultForce(context, effectId, operation, events);
                break;
            case "runFollowUpPhaseEmitter":
                RunFollowUpPhaseEmitter(runtime, context, effectId, operation, events);
                break;
            case "runAttackScaleModifierPrepass":
                RunAttackScaleModifierPrepass(runtime, context, effectId, operation, events);
                break;
            case "setCard9AttackScaleStateBits":
                SetCard9AttackScaleStateBits(context, effectId, operation, events);
                break;
            case "runCard9AttackScaleGate":
                RunCard9AttackScaleGate(context, effectId, operation, events);
                break;
            case "runBattleHealPresentation":
                RunBattleHealPresentation(context, effectId, operation, events);
                break;
            case "stageSupportHpRecoveryTarget":
                foreach (var target in ResolveTargets(context, string.IsNullOrWhiteSpace(operation.Target) ? "target" : operation.Target))
                {
                    StageSupportHpRecoveryTarget(context, effectId, operation, target, events);
                }

                break;
            case "applySupportHpRecoveryStep":
                foreach (var target in ResolveTargets(context, string.IsNullOrWhiteSpace(operation.Target) ? "target" : operation.Target))
                {
                    ApplySupportHpRecoveryStep(context, effectId, operation, target, events);
                }

                break;
            case "stageSupportKiRecoveryTarget":
                foreach (var target in ResolveTargets(context, string.IsNullOrWhiteSpace(operation.Target) ? "target" : operation.Target))
                {
                    StageSupportKiRecoveryTarget(context, effectId, operation, target, events);
                }

                break;
            case "applySupportKiRecoveryStep":
                foreach (var target in ResolveTargets(context, string.IsNullOrWhiteSpace(operation.Target) ? "target" : operation.Target))
                {
                    ApplySupportKiRecoveryStep(context, effectId, operation, target, events);
                }

                break;
            case "runRoshiSupportBoostSetup":
                foreach (var target in ResolveTargets(context, string.IsNullOrWhiteSpace(operation.Target) ? "target" : operation.Target))
                {
                    RunRoshiSupportBoostSetup(context, effectId, operation, target, events);
                }

                break;
            case "runBulmaSupportCompactSetup":
                foreach (var target in ResolveTargets(context, string.IsNullOrWhiteSpace(operation.Target) ? "target" : operation.Target))
                {
                    RunBulmaSupportCompactSetup(context, effectId, operation, target, events);
                }

                break;
            case "runMrPopoSupportCompactSetup":
                foreach (var target in ResolveTargets(context, string.IsNullOrWhiteSpace(operation.Target) ? "target" : operation.Target))
                {
                    RunMrPopoSupportCompactSetup(context, effectId, operation, target, events);
                }

                break;
            case "runPuarSupportFlag":
                RunPuarSupportFlag(context, effectId, operation, events);
                break;
            case "runKaioSupportSwapAndLoop":
                foreach (var target in ResolveTargets(context, string.IsNullOrWhiteSpace(operation.Target) ? "target" : operation.Target))
                {
                    RunKaioSupportSwapAndLoop(context, effectId, operation, target, events);
                }

                break;
            case "runSpiritBombChargeGate":
                RunSpiritBombChargeGate(context, effectId, operation, events);
                break;
            case "runSpiritBombChargeProgress":
                RunSpiritBombChargeProgress(context, effectId, operation, events);
                break;
            case "clearSpiritBombChargeState":
                ClearSpiritBombChargeState(context, effectId, operation, events);
                break;
            case "runBodySwitchPrepass":
                RunBodySwitchPrepass(context, effectId, operation, events);
                break;
            case "runBodySwitchExecutor":
                foreach (var target in ResolveTargets(context, string.IsNullOrWhiteSpace(operation.Target) ? "target" : operation.Target))
                {
                    RunBodySwitchExecutor(context, effectId, operation, target, events);
                }

                break;
            case "stageBodySwitchSwap":
                foreach (var target in ResolveTargets(context, string.IsNullOrWhiteSpace(operation.Target) ? "target" : operation.Target))
                {
                    StageBodySwitchSwap(context, effectId, operation, target, events);
                }

                break;
            case "restoreBodySwitchStagedRecords":
                RestoreBodySwitchStagedRecords(context, effectId, operation, events);
                break;
            case "runBodySwitchCopyBack":
                RunBodySwitchCopyBack(context, effectId, operation, events);
                break;
            case "runDefeatedPartyScenarioTransition":
                foreach (var target in ResolveTargets(context, string.IsNullOrWhiteSpace(operation.Target) ? "self" : operation.Target))
                {
                    RunDefeatedPartyScenarioTransition(context, effectId, operation, target, events);
                }

                break;
            case "setGlobalFlagIfActiveCardEquals":
                foreach (var target in ResolveTargets(context, string.IsNullOrWhiteSpace(operation.Target) ? "self" : operation.Target))
                {
                    SetGlobalFlagIfActiveCardEquals(context, effectId, operation, target, events);
                }

                break;
            case "setGlobalCounterIfActiveCardEquals":
                foreach (var target in ResolveTargets(context, string.IsNullOrWhiteSpace(operation.Target) ? "self" : operation.Target))
                {
                    SetGlobalCounterIfActiveCardEquals(context, effectId, operation, target, events);
                }

                break;
            case "setGlobalFlag":
                SetGlobalFlag(context, effectId, operation, events);
                break;
            case "clearGlobalFlag":
                ClearGlobalFlag(context, effectId, operation, events);
                break;
            case "setGlobalCounter":
                SetGlobalCounter(context, effectId, operation, events);
                break;
            case "incrementGlobalCounter":
                IncrementGlobalCounter(context, effectId, operation, events);
                break;
            case "clearGlobalCounter":
                ClearGlobalCounter(context, effectId, operation, events);
                break;
            case "spawnSprite":
                RequestSprite(context, effectId, operation, events);
                break;
            case "playSound":
                RequestSound(context, effectId, operation, events);
                break;
            case "wait":
                events.Add(new ContentEffectEvent(
                    ContentEffectEventKind.WaitRequested,
                    actor: context.Source,
                    target: context.Target,
                    effectId: effectId,
                    operation: operation.Op,
                    waitMs: operation.DurationMs > 0 ? operation.DurationMs : Math.Max(0, operation.DurationTurns)));
                break;
            case "runEffect":
                if (string.IsNullOrWhiteSpace(operation.EffectRef))
                {
                    throw new InvalidDataException($"Operation runEffect in effect '{effectId}' requires effectRef.");
                }

                ExecuteEffect(runtime, context, runtime.GetEffect(operation.EffectRef), events, depth + 1);
                break;
            default:
                throw new InvalidDataException($"Unsupported content effect operation '{operation.Op}'.");
        }
    }

    private static void ApplyHpDelta(
        ContentEffectContext context,
        string effectId,
        EffectOperation operation,
        ResolvedTarget target,
        List<ContentEffectEvent> events)
    {
        var previous = target.Record.CurrentHp;
        var delta = ResolveDelta(previous, operation);
        target.Record.CurrentHp = ClampResource(previous + delta, target.Record.MaxHp);
        events.Add(new ContentEffectEvent(
            ContentEffectEventKind.HpChanged,
            actor: context.Source,
            target: target.Actor,
            effectId: effectId,
            operation: operation.Op,
            amount: delta,
            previousValue: previous,
            currentValue: target.Record.CurrentHp));
    }

    private static void ApplyKiDelta(
        ContentEffectContext context,
        string effectId,
        EffectOperation operation,
        ResolvedTarget target,
        List<ContentEffectEvent> events)
    {
        var previous = target.Record.CurrentKi;
        var delta = ResolveDelta(previous, operation);
        target.Record.CurrentKi = ClampResource(previous + delta, target.Record.MaxKi);
        events.Add(new ContentEffectEvent(
            ContentEffectEventKind.KiChanged,
            actor: context.Source,
            target: target.Actor,
            effectId: effectId,
            operation: operation.Op,
            amount: delta,
            previousValue: previous,
            currentValue: target.Record.CurrentKi));
    }

    private static void ApplyStatDelta(
        ContentEffectContext context,
        string effectId,
        EffectOperation operation,
        ResolvedTarget target,
        List<ContentEffectEvent> events)
    {
        var stat = operation.Stat;
        var previous = GetStat(target.Record, stat);
        var delta = ResolveDelta(previous, operation);
        SetStat(target.Record, stat, Math.Max(0, previous + delta));
        var current = GetStat(target.Record, stat);
        events.Add(new ContentEffectEvent(
            ContentEffectEventKind.StatChanged,
            actor: context.Source,
            target: target.Actor,
            effectId: effectId,
            operation: operation.Op,
            stat: stat,
            amount: delta,
            previousValue: previous,
            currentValue: current));
    }

    private static void SetStatHalfPlusQuarter(
        ContentEffectContext context,
        string effectId,
        EffectOperation operation,
        ResolvedTarget target,
        List<ContentEffectEvent> events)
    {
        var stat = operation.Stat;
        var previous = GetStat(target.Record, stat);
        var current = Math.Max(0, previous / 2 + previous / 4 + operation.Amount);
        SetStat(target.Record, stat, current);
        events.Add(new ContentEffectEvent(
            ContentEffectEventKind.StatChanged,
            actor: context.Source,
            target: target.Actor,
            effectId: effectId,
            operation: operation.Op,
            stat: stat,
            amount: checked((int)(current - previous)),
            previousValue: previous,
            currentValue: current));
    }

    private static void ApplyStatus(
        ContentEffectContext context,
        string effectId,
        EffectOperation operation,
        ResolvedTarget target,
        List<ContentEffectEvent> events)
    {
        RequireId(operation.StatusId, "statusId", operation.Op);
        var duration = Math.Max(0, operation.DurationTurns);
        target.Record.Statuses[operation.StatusId] = duration;
        events.Add(new ContentEffectEvent(
            ContentEffectEventKind.StatusApplied,
            actor: context.Source,
            target: target.Actor,
            effectId: effectId,
            operation: operation.Op,
            statusId: operation.StatusId,
            durationTurns: duration));
    }

    private static void ApplyStatusCounter(
        ContentEffectContext context,
        string effectId,
        EffectOperation operation,
        ResolvedTarget target,
        List<ContentEffectEvent> events)
    {
        var amount = operation.Amount;
        if (operation.BonusAmount > 0 && RandomMaskMatches(context, operation))
        {
            amount += operation.BonusAmount;
        }

        ApplyStatusCounterAmount(context, effectId, operation, target, amount, events);
    }

    private static void ApplySharedStatusCounter(
        ContentEffectContext context,
        string effectId,
        EffectOperation operation,
        ResolvedTarget target,
        List<ContentEffectEvent> events)
    {
        var precheckAmount = ResolveSharedStatusAmount(context, target);
        if (precheckAmount == 0)
        {
            events.Add(new ContentEffectEvent(
                ContentEffectEventKind.OperationSkipped,
                actor: context.Source,
                target: target.Actor,
                effectId: effectId,
                operation: operation.Op,
                statusId: operation.StatusId));
            return;
        }

        var amount = operation.Amount > 0 ? operation.Amount : precheckAmount;
        ApplyStatusCounterAmount(context, effectId, operation, target, amount, events);
    }

    private static void ApplyStatusCounterAmount(
        ContentEffectContext context,
        string effectId,
        EffectOperation operation,
        ResolvedTarget target,
        int amount,
        List<ContentEffectEvent> events)
    {
        RequireId(operation.StatusId, "statusId", operation.Op);
        var statusBit = operation.BitMask & 0xFF;
        if (statusBit == 0)
        {
            throw new InvalidDataException($"Operation {operation.Op} requires a nonzero bitMask.");
        }

        if (amount < 0 || amount > 0x7F)
        {
            throw new InvalidDataException($"Operation {operation.Op} amount must resolve to 0..127.");
        }

        var previousCounter = target.Record.StatusCounter;
        StatusCounterMechanics.Apply(target.Record, (byte)statusBit, (byte)amount);
        events.Add(new ContentEffectEvent(
            ContentEffectEventKind.StatChanged,
            actor: context.Source,
            target: target.Actor,
            effectId: effectId,
            operation: operation.Op,
            stat: "statusCounter",
            statusId: operation.StatusId,
            amount: amount,
            previousValue: previousCounter,
            currentValue: target.Record.StatusCounter));
    }

    private static int ResolveSharedStatusAmount(ContentEffectContext context, ResolvedTarget target)
    {
        var source = ResolveActor(context.State, context.Source);
        var latch = context.Random?.NextByte() ?? (byte)0;
        return StatusCounterMechanics.ResolveSharedAmount(source.Record.EffectiveBattlePower,
            target.Record.EffectiveBattlePower, latch);
    }

    private static void ClearStatus(
        ContentEffectContext context,
        string effectId,
        EffectOperation operation,
        ResolvedTarget target,
        List<ContentEffectEvent> events)
    {
        RequireId(operation.StatusId, "statusId", operation.Op);
        target.Record.Statuses.Remove(operation.StatusId);
        events.Add(new ContentEffectEvent(
            ContentEffectEventKind.StatusCleared,
            actor: context.Source,
            target: target.Actor,
            effectId: effectId,
            operation: operation.Op,
            statusId: operation.StatusId));
    }

    private static void SetFlag(
        ContentEffectContext context,
        string effectId,
        EffectOperation operation,
        ResolvedTarget target,
        List<ContentEffectEvent> events)
    {
        RequireId(operation.FlagId, "flagId", operation.Op);
        target.Record.Flags.Add(operation.FlagId);
        events.Add(new ContentEffectEvent(
            ContentEffectEventKind.FlagSet,
            actor: context.Source,
            target: target.Actor,
            effectId: effectId,
            operation: operation.Op,
            flagId: operation.FlagId));
    }

    private static void ClearFlag(
        ContentEffectContext context,
        string effectId,
        EffectOperation operation,
        ResolvedTarget target,
        List<ContentEffectEvent> events)
    {
        RequireId(operation.FlagId, "flagId", operation.Op);
        target.Record.Flags.Remove(operation.FlagId);
        events.Add(new ContentEffectEvent(
            ContentEffectEventKind.FlagCleared,
            actor: context.Source,
            target: target.Actor,
            effectId: effectId,
            operation: operation.Op,
            flagId: operation.FlagId));
    }

    /// <summary>
    /// Sets a flag in <see cref="BattleState.GlobalFlags" />. Models the original ROM&apos;s
    /// encounter-scoped presentation flag bytes (for example $1527 / $1528) which are not attached
    /// to a specific battle record.
    /// </summary>
    private static void SetGlobalFlag(
        ContentEffectContext context,
        string effectId,
        EffectOperation operation,
        List<ContentEffectEvent> events)
    {
        RequireId(operation.FlagId, "flagId", operation.Op);
        context.State.GlobalFlags.Add(operation.FlagId);
        events.Add(new ContentEffectEvent(
            ContentEffectEventKind.GlobalFlagSet,
            actor: context.Source,
            target: null,
            effectId: effectId,
            operation: operation.Op,
            flagId: operation.FlagId));
    }

    private static void SetGlobalFlagValue(
        ContentEffectContext context,
        string effectId,
        string operation,
        string flagId,
        List<ContentEffectEvent> events)
    {
        RequireId(flagId, "flagId", operation);
        context.State.GlobalFlags.Add(flagId);
        events.Add(new ContentEffectEvent(
            ContentEffectEventKind.GlobalFlagSet,
            actor: context.Source,
            target: null,
            effectId: effectId,
            operation: operation,
            flagId: flagId));
    }

    private static void ClearGlobalFlag(
        ContentEffectContext context,
        string effectId,
        EffectOperation operation,
        List<ContentEffectEvent> events)
    {
        RequireId(operation.FlagId, "flagId", operation.Op);
        context.State.GlobalFlags.Remove(operation.FlagId);
        events.Add(new ContentEffectEvent(
            ContentEffectEventKind.GlobalFlagCleared,
            actor: context.Source,
            target: null,
            effectId: effectId,
            operation: operation.Op,
            flagId: operation.FlagId));
    }

    /// <summary>
    /// Increments a counter in <see cref="BattleState.GlobalCounters" /> by
    /// <see cref="EffectOperation.Amount" /> (defaulting to 1). Models the original ROM&apos;s
    /// encounter-scoped presentation counters such as $14E8.
    /// </summary>
    private static void IncrementGlobalCounter(
        ContentEffectContext context,
        string effectId,
        EffectOperation operation,
        List<ContentEffectEvent> events)
    {
        RequireId(operation.FlagId, "flagId", operation.Op);
        var increment = operation.Amount == 0 ? 1 : operation.Amount;
        var previous = context.State.GlobalCounters.TryGetValue(operation.FlagId, out var current) ? current : 0;
        var next = unchecked(previous + increment);
        context.State.GlobalCounters[operation.FlagId] = next;
        events.Add(new ContentEffectEvent(
            ContentEffectEventKind.GlobalCounterIncremented,
            actor: context.Source,
            target: null,
            effectId: effectId,
            operation: operation.Op,
            flagId: operation.FlagId,
            amount: increment,
            previousValue: previous,
            currentValue: next));
    }

    private static void ClearGlobalCounter(
        ContentEffectContext context,
        string effectId,
        EffectOperation operation,
        List<ContentEffectEvent> events)
    {
        RequireId(operation.FlagId, "flagId", operation.Op);
        var previous = context.State.GlobalCounters.TryGetValue(operation.FlagId, out var current) ? current : 0;
        context.State.GlobalCounters.Remove(operation.FlagId);
        events.Add(new ContentEffectEvent(
            ContentEffectEventKind.GlobalCounterIncremented,
            actor: context.Source,
            target: null,
            effectId: effectId,
            operation: operation.Op,
            flagId: operation.FlagId,
            amount: -previous,
            previousValue: previous,
            currentValue: 0));
    }

    private static void SetGlobalCounter(
        ContentEffectContext context,
        string effectId,
        EffectOperation operation,
        List<ContentEffectEvent> events)
    {
        RequireId(operation.FlagId, "flagId", operation.Op);
        SetGlobalCounterValue(context, effectId, operation.Op, operation.FlagId, operation.Amount, events);
    }

    private static void SetGlobalCounterValue(
        ContentEffectContext context,
        string effectId,
        string operation,
        string flagId,
        int value,
        List<ContentEffectEvent> events)
    {
        RequireId(flagId, "flagId", operation);
        var previous = context.State.GlobalCounters.TryGetValue(flagId, out var current) ? current : 0;
        context.State.GlobalCounters[flagId] = value;
        events.Add(new ContentEffectEvent(
            ContentEffectEventKind.GlobalCounterIncremented,
            actor: context.Source,
            target: null,
            effectId: effectId,
            operation: operation,
            flagId: flagId,
            amount: value - previous,
            previousValue: previous,
            currentValue: value));
    }

    private static void SetControlBits(
        ContentEffectContext context,
        string effectId,
        EffectOperation operation,
        ResolvedTarget target,
        List<ContentEffectEvent> events)
    {
        var previous = target.Record.Control;
        var bitMask = operation.Amount & 0xFF;
        target.Record.Control = (byte)(previous | bitMask);
        events.Add(new ContentEffectEvent(
            ContentEffectEventKind.StatChanged,
            actor: context.Source,
            target: target.Actor,
            effectId: effectId,
            operation: operation.Op,
            stat: "control",
            amount: bitMask,
            previousValue: previous,
            currentValue: target.Record.Control));
    }

    private static void TransferHpQuarterToSource(
        ContentEffectContext context,
        string effectId,
        EffectOperation operation,
        ResolvedTarget target,
        List<ContentEffectEvent> events)
    {
        var source = ResolveActor(context.State, context.Source);
        var amount = Math.Max(0, target.Record.CurrentHp) / 4;
        var previousTargetHp = target.Record.CurrentHp;
        target.Record.CurrentHp = Math.Max(0, previousTargetHp - amount);
        events.Add(new ContentEffectEvent(
            ContentEffectEventKind.HpChanged,
            actor: context.Source,
            target: target.Actor,
            effectId: effectId,
            operation: operation.Op,
            amount: -amount,
            previousValue: previousTargetHp,
            currentValue: target.Record.CurrentHp));

        var previousSourceHp = source.Record.CurrentHp;
        // 85:A6EB adds into the original HP word. It can exceed maximum HP,
        // but its carry is discarded instead of extending the stored value.
        source.Record.CurrentHp = (previousSourceHp + amount) & 0xFFFF;
        events.Add(new ContentEffectEvent(
            ContentEffectEventKind.HpChanged,
            actor: context.Source,
            target: source.Actor,
            effectId: effectId,
            operation: operation.Op,
            amount: amount,
            previousValue: previousSourceHp,
            currentValue: source.Record.CurrentHp));
    }

    private static void KnockOut(
        ContentEffectContext context,
        string effectId,
        EffectOperation operation,
        ResolvedTarget target,
        List<ContentEffectEvent> events)
    {
        var previousHp = target.Record.CurrentHp;
        var previousSlotFlags = target.Record.SlotFlags;
        var previousEffectId = target.Record.CurrentEffectId;
        PostDamageController.ApplyKoCleanup(target.Record);
        events.Add(new ContentEffectEvent(
            ContentEffectEventKind.HpChanged,
            actor: context.Source,
            target: target.Actor,
            effectId: effectId,
            operation: operation.Op,
            amount: -Math.Max(0, previousHp),
            previousValue: previousHp,
            currentValue: target.Record.CurrentHp));
        events.Add(new ContentEffectEvent(
            ContentEffectEventKind.StatChanged,
            actor: context.Source,
            target: target.Actor,
            effectId: effectId,
            operation: operation.Op,
            stat: "slotFlags",
            amount: target.Record.SlotFlags - previousSlotFlags,
            previousValue: previousSlotFlags,
            currentValue: target.Record.SlotFlags));
        events.Add(new ContentEffectEvent(
            ContentEffectEventKind.StatChanged,
            actor: context.Source,
            target: target.Actor,
            effectId: effectId,
            operation: operation.Op,
            stat: "currentEffectId",
            amount: target.Record.CurrentEffectId - previousEffectId,
            previousValue: previousEffectId,
            currentValue: target.Record.CurrentEffectId));
    }

    private static void CopyQueuedCardAndMultiplyBattlePower(
        ContentEffectContext context,
        string effectId,
        EffectOperation operation,
        ResolvedTarget target,
        List<ContentEffectEvent> events)
    {
        var previousCard = target.Record.CardId;
        target.Record.CardId = target.Record.QueuedCardId;
        events.Add(new ContentEffectEvent(
            ContentEffectEventKind.StatChanged,
            actor: context.Source,
            target: target.Actor,
            effectId: effectId,
            operation: operation.Op,
            stat: "cardId",
            amount: target.Record.CardId - previousCard,
            previousValue: previousCard,
            currentValue: target.Record.CardId));

        var previousBattlePower = GetOriginalLiveBattlePower(target.Record);
        var scaledBattlePower = ScaleOriginalBattlePowerByTen(previousBattlePower);
        target.Record.BaseBattlePower = scaledBattlePower;
        target.Record.EffectiveBattlePower = scaledBattlePower;
        events.Add(new ContentEffectEvent(
            ContentEffectEventKind.StatChanged,
            actor: context.Source,
            target: target.Actor,
            effectId: effectId,
            operation: operation.Op,
            stat: "battlePower",
            amount: checked((int)Math.Clamp(scaledBattlePower - previousBattlePower, int.MinValue, int.MaxValue)),
            previousValue: previousBattlePower,
            currentValue: scaledBattlePower));
    }

    private static long ScaleOriginalBattlePowerByTen(long battlePower)
    {
        var nonNegativeBattlePower = Math.Max(0, battlePower);
        return nonNegativeBattlePower > OriginalBattlePower24BitMax / 10
            ? OriginalBattlePower24BitMax
            : nonNegativeBattlePower * 10;
    }

    private static void RestoreQueuedCardAndDivideBattlePower(
        ContentPackRuntimeCatalog runtime,
        ContentEffectContext context,
        string effectId,
        EffectOperation operation,
        ResolvedTarget target,
        List<ContentEffectEvent> events)
    {
        if (!IsOriginalSpecialCard(runtime, target.Record.CardId))
        {
            events.Add(new ContentEffectEvent(
                ContentEffectEventKind.OperationSkipped,
                actor: context.Source,
                target: target.Actor,
                effectId: effectId,
                operation: operation.Op,
                stat: "cardId"));
            return;
        }

        if (IsOriginalSpecialCard(runtime, target.Record.QueuedCardId))
        {
            events.Add(new ContentEffectEvent(
                ContentEffectEventKind.OperationSkipped,
                actor: context.Source,
                target: target.Actor,
                effectId: effectId,
                operation: operation.Op,
                stat: "queuedCardId"));
            return;
        }

        var previousCard = target.Record.CardId;
        target.Record.CardId = target.Record.QueuedCardId;
        events.Add(new ContentEffectEvent(
            ContentEffectEventKind.StatChanged,
            actor: context.Source,
            target: target.Actor,
            effectId: effectId,
            operation: operation.Op,
            stat: "cardId",
            amount: target.Record.CardId - previousCard,
            previousValue: previousCard,
            currentValue: target.Record.CardId));

        var previousBattlePower = GetOriginalLiveBattlePower(target.Record);
        var scaledBattlePower = ScaleOriginalBattlePowerDownByTen(previousBattlePower);
        target.Record.BaseBattlePower = scaledBattlePower;
        target.Record.EffectiveBattlePower = scaledBattlePower;
        events.Add(new ContentEffectEvent(
            ContentEffectEventKind.StatChanged,
            actor: context.Source,
            target: target.Actor,
            effectId: effectId,
            operation: operation.Op,
            stat: "battlePower",
            amount: checked((int)Math.Clamp(scaledBattlePower - previousBattlePower, int.MinValue, int.MaxValue)),
            previousValue: previousBattlePower,
            currentValue: scaledBattlePower));
    }

    private static long ScaleOriginalBattlePowerDownByTen(long battlePower)
    {
        return Math.Max(0, battlePower) / 10;
    }

    private static long GetOriginalLiveBattlePower(BattleRecord record)
    {
        return record.EffectiveBattlePower > 0
            ? record.EffectiveBattlePower
            : record.BaseBattlePower;
    }

    private static bool IsOriginalSpecialCard(ContentPackRuntimeCatalog runtime, byte cardId)
    {
        return runtime.TryGetCard(cardId, out var card) &&
            card is not null &&
            card.Tags.Any(tag =>
                string.Equals(tag, "original.card_attr.special", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(tag, "original.card_attr.flagged", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(tag, "original.card_attribute.bit7", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(tag, "original.card.special", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(tag, "special", StringComparison.OrdinalIgnoreCase));
    }

    private static void CopyStrongestEligiblePlayerRecord(
        ContentEffectContext context,
        string effectId,
        EffectOperation operation,
        ResolvedTarget target,
        List<ContentEffectEvent> events)
    {
        var copySource = BattleRecordFlags.SelectStrongestCopySource(context.State.PlayerRecords);

        if (copySource is null)
        {
            events.Add(new ContentEffectEvent(
                ContentEffectEventKind.OperationSkipped,
                actor: context.Source,
                target: target.Actor,
                effectId: effectId,
                operation: operation.Op,
                stat: "copySource"));
            return;
        }

        target.Record.PreviousCardId = target.Record.CardId;
        SetCopiedByteStat(context, effectId, operation, target, "cardId", target.Record.CardId, copySource.CardId, events);
        target.Record.CardId = copySource.CardId;

        SetCopiedByteStat(context, effectId, operation, target, "queuedCardId", target.Record.QueuedCardId, copySource.CardId, events);
        target.Record.QueuedCardId = copySource.CardId;

        SetCopiedIntStat(context, effectId, operation, target, "currentHp", target.Record.CurrentHp, copySource.CurrentHp, events);
        target.Record.CurrentHp = copySource.CurrentHp;

        SetCopiedIntStat(context, effectId, operation, target, "maxHp", target.Record.MaxHp, copySource.MaxHp, events);
        target.Record.MaxHp = copySource.MaxHp;

        var selectedBattlePower = copySource.EffectiveBattlePower != 0
            ? copySource.EffectiveBattlePower
            : copySource.BaseBattlePower;
        var copiedBattlePower = ScaleOriginalBattlePowerToThreeQuarters(selectedBattlePower);
        SetCopiedLongStat(context, effectId, operation, target, "battlePower", target.Record.EffectiveBattlePower, copiedBattlePower, events);
        target.Record.BaseBattlePower = copiedBattlePower;
        target.Record.EffectiveBattlePower = copiedBattlePower;

        target.Record.ActorPoseState = (byte)(target.Record.ActorPoseState | 0x80);
        target.Record.Flags.Add(OriginalCopyTransformedFlag);
        events.Add(new ContentEffectEvent(
            ContentEffectEventKind.FlagSet,
            actor: context.Source,
            target: target.Actor,
            effectId: effectId,
            operation: operation.Op,
            flagId: OriginalCopyTransformedFlag));
    }

    private static long ScaleOriginalBattlePowerToThreeQuarters(long battlePower)
    {
        var nonNegativeBattlePower = Math.Max(0, battlePower);
        var scaled = nonNegativeBattlePower - nonNegativeBattlePower / 4;
        return Math.Min(scaled, OriginalBattlePower24BitMax);
    }

    /// <summary>
    /// Effect $44 Power Up (KI) prepass ($85:A34A). Repeatedly samples RNG byte $2F,
    /// accepts indexes 0..4 with active $0Exx bit $40 set, then adds 20 Defense clamped
    /// to the original 8-bit field. The headless model maps $0Exx to opponent records.
    /// </summary>
    private static void BoostRandomActiveOpponentDefense(
        ContentEffectContext context,
        string effectId,
        EffectOperation operation,
        List<ContentEffectEvent> events)
    {
        var amount = operation.Amount == 0 ? 20 : operation.Amount;
        var maxIndexExclusive = Math.Min(5, context.State.OpponentRecords.Count);
        if (maxIndexExclusive == 0)
        {
            events.Add(new ContentEffectEvent(
                ContentEffectEventKind.OperationSkipped,
                actor: context.Source,
                target: null,
                effectId: effectId,
                operation: operation.Op,
                stat: "defense"));
            return;
        }

        for (var attempt = 0; attempt < 64; attempt++)
        {
            var rngByte = context.Random is null ? (byte)0 : context.Random.NextByte();
            var index = rngByte & 0x07;
            if (index >= maxIndexExclusive)
            {
                continue;
            }

            var record = context.State.OpponentRecords[index];
            if (!BattleRecordFlags.HasPresent(record.SlotFlags))
            {
                continue;
            }

            var previous = record.Defense;
            var current = Math.Min(0xFF, Math.Max(0, previous + amount));
            record.Defense = current;
            events.Add(new ContentEffectEvent(
                ContentEffectEventKind.StatChanged,
                actor: context.Source,
                target: new BattleActorRef(BattleSide.Opponent, index),
                effectId: effectId,
                operation: operation.Op,
                stat: "defense",
                amount: current - previous,
                previousValue: previous,
                currentValue: current));
            return;
        }

        events.Add(new ContentEffectEvent(
            ContentEffectEventKind.OperationSkipped,
            actor: context.Source,
            target: null,
            effectId: effectId,
            operation: operation.Op,
            stat: "defense"));
    }

    private static void SetCopiedByteStat(
        ContentEffectContext context,
        string effectId,
        EffectOperation operation,
        ResolvedTarget target,
        string stat,
        byte previous,
        byte current,
        List<ContentEffectEvent> events)
    {
        events.Add(new ContentEffectEvent(
            ContentEffectEventKind.StatChanged,
            actor: context.Source,
            target: target.Actor,
            effectId: effectId,
            operation: operation.Op,
            stat: stat,
            amount: current - previous,
            previousValue: previous,
            currentValue: current));
    }

    private static void SetCopiedIntStat(
        ContentEffectContext context,
        string effectId,
        EffectOperation operation,
        ResolvedTarget target,
        string stat,
        int previous,
        int current,
        List<ContentEffectEvent> events)
    {
        events.Add(new ContentEffectEvent(
            ContentEffectEventKind.StatChanged,
            actor: context.Source,
            target: target.Actor,
            effectId: effectId,
            operation: operation.Op,
            stat: stat,
            amount: current - previous,
            previousValue: previous,
            currentValue: current));
    }

    private static void SetCopiedLongStat(
        ContentEffectContext context,
        string effectId,
        EffectOperation operation,
        ResolvedTarget target,
        string stat,
        long previous,
        long current,
        List<ContentEffectEvent> events)
    {
        events.Add(new ContentEffectEvent(
            ContentEffectEventKind.StatChanged,
            actor: context.Source,
            target: target.Actor,
            effectId: effectId,
            operation: operation.Op,
            stat: stat,
            amount: checked((int)Math.Clamp(current - previous, int.MinValue, int.MaxValue)),
            previousValue: previous,
            currentValue: current));
    }

    /// <summary>
    /// Effect $28 staged-result prepass ($85:A394): during presentation counter $14E8==2,
    /// force hit-present and rank to 3 and publish low result word $14CF=$FFFF.
    /// </summary>
    private static void RunEffect28StagedResultForce(
        ContentEffectContext context,
        string effectId,
        EffectOperation operation,
        List<ContentEffectEvent> events)
    {
        var stagedCounter = context.State.GlobalCounters.TryGetValue(OriginalStagedBattleCounter, out var value)
            ? value
            : 0;
        if (stagedCounter != 2)
        {
            events.Add(new ContentEffectEvent(
                ContentEffectEventKind.OperationSkipped,
                actor: context.Source,
                target: context.Target,
                effectId: effectId,
                operation: operation.Op,
                flagId: OriginalStagedBattleCounter,
                currentValue: stagedCounter));
            return;
        }

        SetGlobalCounterValue(context, effectId, operation.Op, OriginalHitCountCounter, 3, events);
        SetGlobalCounterValue(context, effectId, operation.Op, OriginalResultRankCounter, 3, events);
        SetGlobalCounterValue(context, effectId, operation.Op, OriginalResultDamageLowCounter, 0xFFFF, events);
    }

    private static void RunFollowUpPhaseEmitter(
        ContentPackRuntimeCatalog runtime,
        ContentEffectContext context,
        string effectId,
        EffectOperation operation,
        List<ContentEffectEvent> events)
    {
        var sourceEffectId = ResolveSourceEffectId(effectId, operation);
        if (context.State.GlobalCounters.TryGetValue(OriginalStagedBattleCounter, out var stagedCounter) &&
            stagedCounter == 2)
        {
            AddFollowUpSkip(context, effectId, operation.Op, OriginalStagedBattleCounter, stagedCounter, events);
            return;
        }

        if ((context.State.BattleFlowFlags & 0x08) != 0)
        {
            AddFollowUpSkip(context, effectId, operation.Op, "battleFlowFlags", context.State.BattleFlowFlags, events);
            return;
        }

        if ((context.State.BattleModeFlags & BattleModeFlags.AlternateFormulaSource) != 0)
        {
            AddFollowUpSkip(context, effectId, operation.Op, "battleModeFlags", context.State.BattleModeFlags, events);
            return;
        }

        var hitCount = context.State.GlobalCounters.TryGetValue(OriginalHitCountCounter, out var hitCountValue)
            ? hitCountValue
            : 0;
        var resultRank = context.State.GlobalCounters.TryGetValue(OriginalResultRankCounter, out var resultRankValue)
            ? resultRankValue
            : 0;
        var has1528 = context.State.GlobalFlags.Contains(OriginalKienzan1528Flag);
        var has1527 = context.State.GlobalFlags.Contains(OriginalKienzan1527Flag);
        var successCount = 0;

        if (has1528)
        {
            if (hitCount != 0 && resultRank == 0)
            {
                AddFollowUpSkip(context, effectId, operation.Op, OriginalKienzan1528Flag, resultRank, events);
                return;
            }

            successCount = RunSpecialCardFollowUpChance(runtime, context, effectId, operation.Op, sourceEffectId, events);
        }
        else if (has1527)
        {
            if (hitCount != 0)
            {
                AddFollowUpSkip(context, effectId, operation.Op, OriginalKienzan1527Flag, hitCount, events);
                return;
            }

            successCount = RunBit5FallbackChance(context, effectId, operation.Op, events);
        }
        else
        {
            if (EffectResultBranchSelector.IsFollowUpSuccessGateSkipped(sourceEffectId))
            {
                AddFollowUpSkip(context, effectId, operation.Op, "skipList", sourceEffectId, events);
                return;
            }

            successCount = RunSpecialCardFollowUpChance(runtime, context, effectId, operation.Op, sourceEffectId, events);
        }

        if (successCount <= 0)
        {
            AddFollowUpSkip(context, effectId, operation.Op, "followUpChance", sourceEffectId, events);
            return;
        }

        var source = ResolveActor(context.State, context.Source);
        SetGlobalCounterValue(context, effectId, operation.Op, OriginalHitCountCounter, successCount, events);
        if (has1527 && !has1528)
        {
            SetGlobalCounterValue(context, effectId, operation.Op, OriginalFollowUpSetupCounter, 0x3B, events);
        }
        else
        {
            SetRecordByteStat(context, effectId, operation.Op, source, "actionId", source.Record.ActionId, 0, events);
            source.Record.ActionId = 0;
        }

        SetGlobalCounterValue(context, effectId, operation.Op, OriginalBattlePhaseCounter, 2, events);
        var followUpEffectId = ResolveFollowUpEffectId(sourceEffectId);
        SetGlobalCounterValue(context, effectId, operation.Op, OriginalFollowUpEffectCounter, followUpEffectId, events);
        SetRecordByteStat(context, effectId, operation.Op, source, "currentEffectId", source.Record.CurrentEffectId, followUpEffectId, events);
        source.Record.CurrentEffectId = followUpEffectId;
    }

    private static int RunSpecialCardFollowUpChance(
        ContentPackRuntimeCatalog runtime,
        ContentEffectContext context,
        string effectId,
        string operation,
        byte sourceEffectId,
        List<ContentEffectEvent> events)
    {
        var source = ResolveActor(context.State, context.Source);
        var opposing = context.Target is BattleActorRef targetRef
            ? ResolveActor(context.State, targetRef)
            : ResolveActor(context.State, FindFirstOpponent(context));

        if (IsOriginalSpecialCard(runtime, source.Record.CardId))
        {
            AddFollowUpSkip(context, effectId, operation, "flaggedFormExcluded", source.Record.CardId, events);
            return 0;
        }

        if (sourceEffectId == 0x51)
        {
            ApplySpecialCardFollowUpSuccess(context, effectId, operation, events);
            return 1;
        }

        var chance = (0x0A +
            source.Record.Level +
            source.Record.PriorityValue) & 0xFF;
        chance = ((chance - NormalizeOriginalCardValue(source.Record.CardAttack)) & 0xFF) - opposing.Record.Level;
        if (chance < 0)
        {
            events.Add(new ContentEffectEvent(
                ContentEffectEventKind.OperationSkipped,
                actor: context.Source,
                target: context.Target,
                effectId: effectId,
                operation: operation,
                stat: "specialCardChance",
                amount: chance,
                currentValue: 0));
            return 0;
        }

        chance = Math.Min(chance, 0x18);
        var mask = sourceEffectId is 0x2F or 0x43 ? 0x0F : 0x1F;
        var roll = (context.Random is null ? 0 : context.Random.NextByte()) & mask;
        if (roll < chance)
        {
            ApplySpecialCardFollowUpSuccess(context, effectId, operation, events);
            return 1;
        }

        events.Add(new ContentEffectEvent(
            ContentEffectEventKind.OperationSkipped,
            actor: context.Source,
            target: context.Target,
            effectId: effectId,
            operation: operation,
            stat: "specialCardChance",
            amount: chance,
            currentValue: roll));
        return 0;
    }

    private static int NormalizeOriginalCardValue(byte cardValue)
    {
        return cardValue == 8 ? 10 : cardValue;
    }

    private static byte ResolveSourceEffectId(string effectId, EffectOperation operation)
    {
        if (operation.Amount is > 0 and <= 0xFF)
        {
            return (byte)operation.Amount;
        }

        var lastDot = effectId.LastIndexOf('.');
        var token = lastDot >= 0 ? effectId[(lastDot + 1)..] : effectId;
        return byte.TryParse(token, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var parsed)
            ? parsed
            : (byte)0;
    }

    private static byte ResolveFollowUpEffectId(byte sourceEffectId)
    {
        return sourceEffectId switch
        {
            0x36 => 0x57,
            0x37 => 0x5D,
            0x51 => 0x58,
            _ => 0x12
        };
    }

    private static void ApplySpecialCardFollowUpSuccess(
        ContentEffectContext context,
        string effectId,
        string operation,
        List<ContentEffectEvent> events)
    {
        SetBattleModeFlags(
            context,
            effectId,
            operation,
            BattleModeFlags.MarkPointerBackedAttackScale(context.State.BattleModeFlags),
            events);
        SetBattleFlowFlags(
            context,
            effectId,
            operation,
            BattleModeFlags.ClearSpecialDefenseScaleFlowFlag(context.State.BattleFlowFlags),
            events);
    }

    private static int RunBit5FallbackChance(
        ContentEffectContext context,
        string effectId,
        string operation,
        List<ContentEffectEvent> events)
    {
        var source = ResolveActor(context.State, context.Source);
        var opposing = context.Target is BattleActorRef targetRef
            ? ResolveActor(context.State, targetRef)
            : ResolveActor(context.State, FindFirstOpponent(context));

        if (source.Record.ActionMetadata == 0xFF)
        {
            return 2;
        }

        var roll = (context.Random is null ? 0 : context.Random.NextByte()) & 0x0F;
        var threshold = unchecked((byte)(source.Record.ActionMetadata - opposing.Record.PriorityValue));
        if (threshold >= roll)
        {
            return 1;
        }

        events.Add(new ContentEffectEvent(
            ContentEffectEventKind.OperationSkipped,
            actor: context.Source,
            target: context.Target,
            effectId: effectId,
            operation: operation,
            stat: "bit5FallbackChance",
            amount: threshold,
            currentValue: roll));
        return 0;
    }

    private static void AddFollowUpSkip(
        ContentEffectContext context,
        string effectId,
        string operation,
        string reason,
        int currentValue,
        List<ContentEffectEvent> events)
    {
        events.Add(new ContentEffectEvent(
            ContentEffectEventKind.OperationSkipped,
            actor: context.Source,
            target: context.Target,
            effectId: effectId,
            operation: operation,
            flagId: reason,
            currentValue: currentValue));
    }

    /// <summary>
    /// Effect $4C drain-KI handler ($85:A7E5). Reads the active RNG byte ($7E:002F equivalent),
    /// indexes <see cref="OriginalDrainKiDivisorTable" />, and deducts floor(targetCurrentKi / divisor)
    /// from the target. The follow-up flag controls which half of the table is used (matches the ROM
    /// branch on $14CC/$14CD). Source KI is intentionally unchanged: the ROM handler at
    /// $85:A7E5..$85:A852 only writes the target slot.
    /// </summary>
    private static void DrainKiByDivisorTable(
        ContentEffectContext context,
        string effectId,
        EffectOperation operation,
        ResolvedTarget target,
        List<ContentEffectEvent> events)
    {
        var followUp = target.Record.Flags.Contains(OriginalDrainKiHitFlag);
        var rngByte = context.Random is null ? (byte)0 : context.Random.NextByte();
        var index = (rngByte & 0x07) | (followUp ? 0x08 : 0x00);
        var divisor = OriginalDrainKiDivisorTable[index];

        var previousKi = target.Record.CurrentKi;
        var amount = previousKi <= 0 ? 0 : previousKi / divisor;
        var actualAmount = Math.Min(previousKi, amount);
        target.Record.CurrentKi = Math.Max(0, previousKi - actualAmount);

        if (actualAmount == 0)
        {
            target.Record.Flags.Add(OriginalDrainKiMissFlag);
            events.Add(new ContentEffectEvent(
                ContentEffectEventKind.OperationSkipped,
                actor: context.Source,
                target: target.Actor,
                effectId: effectId,
                operation: operation.Op,
                stat: "ki"));
            return;
        }

        target.Record.Flags.Add(OriginalDrainKiHitFlag);
        events.Add(new ContentEffectEvent(
            ContentEffectEventKind.KiChanged,
            actor: context.Source,
            target: target.Actor,
            effectId: effectId,
            operation: operation.Op,
            amount: -actualAmount,
            previousValue: previousKi,
            currentValue: target.Record.CurrentKi));
    }

    /// <summary>
    /// Effect $4B once-per-target BP boost ($85:A700). Adds floor(BP/2) to the active record's
    /// EffectiveBattlePower, or floor(BP/4) when CardId == <see cref="OriginalBoostQuarterCardId" />,
    /// saturating at the original 24-bit BP ceiling. The once-per-target gate uses
    /// <see cref="OriginalBoostOnceFlag" /> on the boosted record (the ROM uses the $1529 bitfield
    /// keyed by $14C5&gt;&gt;4; the headless model has no per-target index, so the closest faithful
    /// approximation is a per-record flag).
    /// </summary>
    private static void BoostBattlePowerHalfOrQuarterOnce(
        ContentEffectContext context,
        string effectId,
        EffectOperation operation,
        ResolvedTarget target,
        List<ContentEffectEvent> events)
    {
        if (target.Record.Flags.Contains(OriginalBoostOnceFlag))
        {
            events.Add(new ContentEffectEvent(
                ContentEffectEventKind.OperationSkipped,
                actor: context.Source,
                target: target.Actor,
                effectId: effectId,
                operation: operation.Op,
                stat: "battlePower"));
            return;
        }

        target.Record.Flags.Add(OriginalBoostOnceFlag);

        var previousBattlePower = Math.Max(0, target.Record.EffectiveBattlePower);
        var divisor = target.Record.CardId == OriginalBoostQuarterCardId ? 4L : 2L;
        var boost = previousBattlePower / divisor;
        var raw = previousBattlePower + boost;
        var clamped = raw > OriginalBattlePower24BitMax ? OriginalBattlePower24BitMax : raw;
        target.Record.EffectiveBattlePower = clamped;

        events.Add(new ContentEffectEvent(
            ContentEffectEventKind.StatChanged,
            actor: context.Source,
            target: target.Actor,
            effectId: effectId,
            operation: operation.Op,
            stat: "battlePower",
            amount: checked((int)Math.Clamp(clamped - previousBattlePower, int.MinValue, int.MaxValue)),
            previousValue: previousBattlePower,
            currentValue: clamped));
    }

    /// <summary>
    /// Effect $52 Kaioken state writer ($85:A87B). Sets the active record's CardId to
    /// <see cref="OriginalKaiokenCardId" /> and adds <see cref="OriginalKaiokenStateFlag" />,
    /// mirroring the ROM&apos;s `STA $0100,Y / STA $0C36` pair.
    /// </summary>
    private static void SetKaiokenState(
        ContentEffectContext context,
        string effectId,
        EffectOperation operation,
        ResolvedTarget target,
        List<ContentEffectEvent> events)
    {
        var previousCard = target.Record.CardId;
        target.Record.CardId = OriginalKaiokenCardId;
        target.Record.Flags.Add(OriginalKaiokenStateFlag);
        events.Add(new ContentEffectEvent(
            ContentEffectEventKind.StatChanged,
            actor: context.Source,
            target: target.Actor,
            effectId: effectId,
            operation: operation.Op,
            stat: "cardId",
            amount: OriginalKaiokenCardId - previousCard,
            previousValue: previousCard,
            currentValue: OriginalKaiokenCardId));
        events.Add(new ContentEffectEvent(
            ContentEffectEventKind.FlagSet,
            actor: context.Source,
            target: target.Actor,
            effectId: effectId,
            operation: operation.Op,
            flagId: OriginalKaiokenStateFlag));
    }

    private static void RunAttackScaleModifierPrepass(
        ContentPackRuntimeCatalog runtime,
        ContentEffectContext context,
        string effectId,
        EffectOperation operation,
        List<ContentEffectEvent> events)
    {
        var rawActionId = operation.Amount;
        if (!AttackScaleSetup.AppliesTo(rawActionId))
        {
            SetAttackScaleModifier(context, effectId, operation.Op, 0, events);
            events.Add(new ContentEffectEvent(
                ContentEffectEventKind.OperationSkipped,
                actor: context.Source,
                target: context.Target,
                effectId: effectId,
                operation: operation.Op,
                stat: "attackScaleModifier"));
            return;
        }

        var flagged = context.Target is BattleActorRef targetRef &&
            IsOriginalAttackScaleSpecialCard(runtime, ResolveActor(context.State, targetRef).Record);
        var staged = context.State.GlobalCounters.TryGetValue(OriginalStagedBattleCounter, out var stagedCounter) &&
            stagedCounter == 2;
        // Preserve the content adapter's consumption contract; early exits never request a random byte.
        var latch = flagged || staged || context.Random is null ? (byte)0 : context.Random.NextByte();
        var setup = AttackScaleSetup.Evaluate(rawActionId, flagged, staged ? (byte)2 : (byte)0,
            latch, (byte)context.State.BattleFlowFlags);
        SetBattleFlowFlags(context, effectId, operation.Op, setup.FlowFlags, events);
        SetAttackScaleModifier(context, effectId, operation.Op, setup.Modifier, events);
    }

    private static bool IsOriginalAttackScaleSpecialCard(ContentPackRuntimeCatalog runtime, BattleRecord record)
    {
        return record.Flags.Contains(OriginalAttackScaleSpecialCardFlag) ||
            IsOriginalSpecialCard(runtime, record.CardId);
    }

    private static void SetCard9AttackScaleStateBits(
        ContentEffectContext context,
        string effectId,
        EffectOperation operation,
        List<ContentEffectEvent> events)
    {
        var bitMask = operation.Amount & 0xFF;
        SetCard9AttackScaleState(
            context,
            effectId,
            operation.Op,
            context.State.Card9AttackScaleState | bitMask,
            events);
    }

    private static void RunCard9AttackScaleGate(
        ContentEffectContext context,
        string effectId,
        EffectOperation operation,
        List<ContentEffectEvent> events)
    {
        var source = ResolveActor(context.State, context.Source);
        if (context.Source.Side != BattleSide.Player ||
            context.Source.Index != 0 ||
            source.Record.CardAttack != 9 ||
            context.State.Card9AttackScaleState >= OriginalCard9BoostReadyState ||
            (context.State.Card9AttackScaleState & OriginalCard9LowStateMask) == 0)
        {
            events.Add(new ContentEffectEvent(
                ContentEffectEventKind.OperationSkipped,
                actor: context.Source,
                target: context.Target,
                effectId: effectId,
                operation: operation.Op,
                stat: "card9AttackScaleState"));
            return;
        }

        var effectIdByte = (context.State.Card9AttackScaleState & OriginalCard9PromotionGate) == 0
            ? OriginalCard9IntermediateEffectId
            : OriginalCard9BoostReadyEffectId;
        var nextState = (context.State.Card9AttackScaleState & OriginalCard9PromotionGate) == 0
            ? context.State.Card9AttackScaleState | OriginalCard9IntermediateState
            : context.State.Card9AttackScaleState | OriginalCard9BoostReadyState;

        SetCard9AttackScaleState(context, effectId, operation.Op, nextState, events);
        SetRecordByteStat(context, effectId, operation.Op, source, "currentEffectId", source.Record.CurrentEffectId, effectIdByte, events);
        source.Record.CurrentEffectId = effectIdByte;
    }

    private static void SetBattleFlowFlags(
        ContentEffectContext context,
        string effectId,
        string operation,
        int value,
        List<ContentEffectEvent> events)
    {
        var previous = context.State.BattleFlowFlags;
        context.State.BattleFlowFlags = value & 0xFF;
        events.Add(new ContentEffectEvent(
            ContentEffectEventKind.StatChanged,
            actor: context.Source,
            target: null,
            effectId: effectId,
            operation: operation,
            stat: "battleFlowFlags",
            amount: context.State.BattleFlowFlags - previous,
            previousValue: previous,
            currentValue: context.State.BattleFlowFlags));
    }

    private static void SetBattleModeFlags(
        ContentEffectContext context,
        string effectId,
        string operation,
        int value,
        List<ContentEffectEvent> events)
    {
        var previous = context.State.BattleModeFlags;
        context.State.BattleModeFlags = value & 0xFF;
        events.Add(new ContentEffectEvent(
            ContentEffectEventKind.StatChanged,
            actor: context.Source,
            target: null,
            effectId: effectId,
            operation: operation,
            stat: "battleModeFlags",
            amount: context.State.BattleModeFlags - previous,
            previousValue: previous,
            currentValue: context.State.BattleModeFlags));
    }

    private static void SetAttackScaleModifier(
        ContentEffectContext context,
        string effectId,
        string operation,
        int value,
        List<ContentEffectEvent> events)
    {
        var previous = context.State.AttackScaleModifier;
        context.State.AttackScaleModifier = value & 0xFF;
        events.Add(new ContentEffectEvent(
            ContentEffectEventKind.StatChanged,
            actor: context.Source,
            target: null,
            effectId: effectId,
            operation: operation,
            stat: "attackScaleModifier",
            amount: context.State.AttackScaleModifier - previous,
            previousValue: previous,
            currentValue: context.State.AttackScaleModifier));
    }

    private static void SetCard9AttackScaleState(
        ContentEffectContext context,
        string effectId,
        string operation,
        int value,
        List<ContentEffectEvent> events)
    {
        var previous = context.State.Card9AttackScaleState;
        context.State.Card9AttackScaleState = value & 0xFF;
        events.Add(new ContentEffectEvent(
            ContentEffectEventKind.StatChanged,
            actor: context.Source,
            target: null,
            effectId: effectId,
            operation: operation,
            stat: "card9AttackScaleState",
            amount: context.State.Card9AttackScaleState - previous,
            previousValue: previous,
            currentValue: context.State.Card9AttackScaleState));
    }

    private static void SetRecordByteStat(
        ContentEffectContext context,
        string effectId,
        string operation,
        ResolvedTarget target,
        string stat,
        byte previous,
        byte current,
        List<ContentEffectEvent> events)
    {
        events.Add(new ContentEffectEvent(
            ContentEffectEventKind.StatChanged,
            actor: context.Source,
            target: target.Actor,
            effectId: effectId,
            operation: operation,
            stat: stat,
            amount: current - previous,
            previousValue: previous,
            currentValue: current));
    }

    private static void RunBattleHealPresentation(
        ContentEffectContext context,
        string effectId,
        EffectOperation operation,
        List<ContentEffectEvent> events)
    {
        var source = ResolveActor(context.State, context.Source);
        SetRecordByteStat(
            context,
            effectId,
            operation.Op,
            source,
            "currentEffectId",
            source.Record.CurrentEffectId,
            OriginalBattleHealEffectId,
            events);
        source.Record.CurrentEffectId = OriginalBattleHealEffectId;
        SetGlobalCounterValue(context, effectId, operation.Op, OriginalBattleHealSourceActorCounter, 0x0B, events);
        SetGlobalCounterValue(context, effectId, operation.Op, OriginalBattleHealTargetActorCounter, 0x0C, events);
    }

    private static void StageSupportHpRecoveryTarget(
        ContentEffectContext context,
        string effectId,
        EffectOperation operation,
        ResolvedTarget target,
        List<ContentEffectEvent> events)
    {
        SetGlobalCounterValue(context, effectId, operation.Op, OriginalSupportHpTargetCounter, Math.Max(0, target.Record.MaxHp), events);
        AdvanceSupportState(context, effectId, operation.Op, events);
    }

    private static void ApplySupportHpRecoveryStep(
        ContentEffectContext context,
        string effectId,
        EffectOperation operation,
        ResolvedTarget target,
        List<ContentEffectEvent> events)
    {
        var stagedTarget = context.State.GlobalCounters.TryGetValue(OriginalSupportHpTargetCounter, out var targetHp)
            ? targetHp
            : target.Record.MaxHp;
        var step = operation.Amount > 0 ? operation.Amount : 11;
        var previous = target.Record.CurrentHp;
        target.Record.CurrentHp = Math.Min(Math.Max(0, stagedTarget), Math.Max(0, previous) + step);
        events.Add(new ContentEffectEvent(
            ContentEffectEventKind.HpChanged,
            actor: context.Source,
            target: target.Actor,
            effectId: effectId,
            operation: operation.Op,
            amount: target.Record.CurrentHp - previous,
            previousValue: previous,
            currentValue: target.Record.CurrentHp));
        AdvanceSupportState(context, effectId, operation.Op, events);
    }

    private static void StageSupportKiRecoveryTarget(
        ContentEffectContext context,
        string effectId,
        EffectOperation operation,
        ResolvedTarget target,
        List<ContentEffectEvent> events)
    {
        var bonus = operation.Amount > 0 ? operation.Amount : 10;
        var stagedTarget = Math.Min(Math.Max(0, target.Record.MaxKi), Math.Max(0, target.Record.CurrentKi) + bonus);
        SetGlobalCounterValue(context, effectId, operation.Op, OriginalSupportKiTargetCounter, stagedTarget, events);
        AdvanceSupportState(context, effectId, operation.Op, events);
    }

    private static void ApplySupportKiRecoveryStep(
        ContentEffectContext context,
        string effectId,
        EffectOperation operation,
        ResolvedTarget target,
        List<ContentEffectEvent> events)
    {
        var stagedTarget = context.State.GlobalCounters.TryGetValue(OriginalSupportKiTargetCounter, out var targetKi)
            ? targetKi
            : target.Record.MaxKi;
        var step = operation.Amount > 0 ? operation.Amount : 4;
        var previous = target.Record.CurrentKi;
        target.Record.CurrentKi = Math.Min(Math.Max(0, stagedTarget), Math.Max(0, previous) + step);
        events.Add(new ContentEffectEvent(
            ContentEffectEventKind.KiChanged,
            actor: context.Source,
            target: target.Actor,
            effectId: effectId,
            operation: operation.Op,
            amount: target.Record.CurrentKi - previous,
            previousValue: previous,
            currentValue: target.Record.CurrentKi));
        AdvanceSupportState(context, effectId, operation.Op, events);
    }

    private static void RunRoshiSupportBoostSetup(
        ContentEffectContext context,
        string effectId,
        EffectOperation operation,
        ResolvedTarget target,
        List<ContentEffectEvent> events)
    {
        if ((target.Record.SlotFlags & 0x20) != 0)
        {
            SetGlobalCounterValue(context, effectId, operation.Op, OriginalSupportStateCounter, 4, events);
            SetGlobalFlagValue(context, effectId, operation.Op, OriginalSupportPresentationFlag, events);
            return;
        }

        var boostedFlags = (byte)(target.Record.SlotFlags | 0x20);
        SetRecordByteStat(
            context,
            effectId,
            operation.Op,
            target,
            "slotFlags",
            target.Record.SlotFlags,
            boostedFlags,
            events);
        target.Record.SlotFlags = boostedFlags;

        var activeContext = context.State.GlobalCounters.TryGetValue(OriginalActiveEffectContextCounter, out var value)
            ? value
            : 0;
        if (ActiveEffectContext.ShouldSetRoshiContextFlag(activeContext))
        {
            var contextFlags = (byte)(target.Record.SlotFlags | 0x04);
            SetRecordByteStat(
                context,
                effectId,
                operation.Op,
                target,
                "slotFlags",
                target.Record.SlotFlags,
                contextFlags,
                events);
            target.Record.SlotFlags = contextFlags;
        }

        var battlePower = Math.Clamp(target.Record.BaseBattlePower, 0, OriginalBattlePower24BitMax);
        SetGlobalCounterValue(context, effectId, operation.Op, OriginalSupportRoshiTargetLowCounter, (int)(battlePower & 0xFFFF), events);
        SetGlobalCounterValue(context, effectId, operation.Op, OriginalSupportRoshiTargetHighCounter, (int)((battlePower >> 16) & 0xFF), events);
        AdvanceSupportState(context, effectId, operation.Op, events);
    }

    private static void RunBulmaSupportCompactSetup(
        ContentEffectContext context,
        string effectId,
        EffectOperation operation,
        ResolvedTarget target,
        List<ContentEffectEvent> events)
    {
        SetSupportCompactEntry(context, effectId, operation.Op, target.Actor, 0x0143, 8, events);
        AdvanceSupportState(context, effectId, operation.Op, events);
        SetSupportCompactEntry(context, effectId, operation.Op, target.Actor, 0x0144, 8, events);
        AdvanceSupportState(context, effectId, operation.Op, events);
        SetSupportCompactEntry(context, effectId, operation.Op, target.Actor, 0x0145, 5, events);
        AdvanceSupportState(context, effectId, operation.Op, events);
    }

    private static void RunMrPopoSupportCompactSetup(
        ContentEffectContext context,
        string effectId,
        EffectOperation operation,
        ResolvedTarget target,
        List<ContentEffectEvent> events)
    {
        if (context.State.GlobalCounters.TryGetValue(OriginalSupportBranch0061Counter, out var branch) && branch != 0)
        {
            SetGlobalCounterValue(context, effectId, operation.Op, OriginalSupportStateCounter, 5, events);
            return;
        }

        SetSupportCompactEntry(context, effectId, operation.Op, target.Actor, 0x0143, 8, events);
        SetSupportCompactEntry(context, effectId, operation.Op, target.Actor, 0x0144, 8, events);
        SetSupportCompactEntry(context, effectId, operation.Op, target.Actor, 0x0145, 5, events);
        AdvanceSupportState(context, effectId, operation.Op, events);
    }

    private static void RunPuarSupportFlag(
        ContentEffectContext context,
        string effectId,
        EffectOperation operation,
        List<ContentEffectEvent> events)
    {
        if (context.State.GlobalCounters.TryGetValue(OriginalSupportDirectPage47Counter, out var directPage47) && directPage47 < 0)
        {
            SetGlobalFlagValue(context, effectId, operation.Op, OriginalSupportPuarFlag, events);
            AdvanceSupportState(context, effectId, operation.Op, events);
        }

        SetGlobalFlagValue(context, effectId, operation.Op, OriginalSupportPresentationFlag, events);
        AdvanceSupportState(context, effectId, operation.Op, events);
    }

    private static void RunKaioSupportSwapAndLoop(
        ContentEffectContext context,
        string effectId,
        EffectOperation operation,
        ResolvedTarget target,
        List<ContentEffectEvent> events)
    {
        var key143 = SupportCompactEntryCounterKey(target.Actor, 0x0143);
        var key144 = SupportCompactEntryCounterKey(target.Actor, 0x0144);
        var value143 = context.State.GlobalCounters.TryGetValue(key143, out var current143) ? current143 : 0;
        var value144 = context.State.GlobalCounters.TryGetValue(key144, out var current144) ? current144 : 0;
        SetGlobalCounterValue(context, effectId, operation.Op, key143, value144, events);
        SetGlobalCounterValue(context, effectId, operation.Op, key144, value143, events);
        AdvanceSupportState(context, effectId, operation.Op, events);

        SetGlobalFlagValue(context, effectId, operation.Op, OriginalSupportKaioFlag, events);
        var threshold = operation.Amount > 0 ? operation.Amount : 0x20;
        var previousDelay = context.State.GlobalCounters.TryGetValue(OriginalSupportDelayCounter, out var delay)
            ? delay
            : 0;
        var nextDelay = previousDelay + 1;
        if (nextDelay >= threshold)
        {
            SetGlobalCounterValue(context, effectId, operation.Op, OriginalSupportDelayCounter, 0, events);
            var loop = context.State.GlobalCounters.TryGetValue(OriginalSupportLoopCounter, out var currentLoop)
                ? currentLoop + 1
                : 1;
            if (loop >= 5)
            {
                SetGlobalCounterValue(context, effectId, operation.Op, OriginalSupportLoopCounter, 0, events);
                SetGlobalCounterValue(context, effectId, operation.Op, OriginalSupportStateCounter, 2, events);
            }
            else
            {
                SetGlobalCounterValue(context, effectId, operation.Op, OriginalSupportLoopCounter, loop, events);
                SetGlobalCounterValue(context, effectId, operation.Op, OriginalSupportStateCounter, 0, events);
            }
        }
        else
        {
            SetGlobalCounterValue(context, effectId, operation.Op, OriginalSupportDelayCounter, nextDelay, events);
        }
    }

    private static void SetSupportCompactEntry(
        ContentEffectContext context,
        string effectId,
        string operation,
        BattleActorRef actor,
        int field,
        int value,
        List<ContentEffectEvent> events)
    {
        SetGlobalCounterValue(context, effectId, operation, SupportCompactEntryCounterKey(actor, field), value, events);
    }

    private static string SupportCompactEntryCounterKey(BattleActorRef actor, int field)
    {
        return $"original.global_counter.support_compact_{actor.Side.ToString().ToLowerInvariant()}_{actor.Index}_{field:x4}";
    }

    private static void AdvanceSupportState(
        ContentEffectContext context,
        string effectId,
        string operation,
        List<ContentEffectEvent> events)
    {
        var previousState = context.State.GlobalCounters.TryGetValue(OriginalSupportStateCounter, out var state)
            ? state
            : 0;
        SetGlobalCounterValue(context, effectId, operation, OriginalSupportStateCounter, previousState + 1, events);
        SetGlobalCounterValue(context, effectId, operation, OriginalSupportSubstepCounter, 0, events);
    }

    /// <summary>
    /// Effect $54 Spirit Bomb charge gate. When $0C37 bit6 is set the original clears $0C37;
    /// otherwise it falls into the same progress path used by effect $59.
    /// </summary>
    private static void RunSpiritBombChargeGate(
        ContentEffectContext context,
        string effectId,
        EffectOperation operation,
        List<ContentEffectEvent> events)
    {
        var current = context.State.GlobalCounters.TryGetValue(OriginalSpiritBombCounter, out var value)
            ? value
            : 0;
        if ((current & OriginalSpiritBombChargedBit) != 0)
        {
            ClearSpiritBombChargeState(context, effectId, operation, events);
            return;
        }

        RunSpiritBombChargeProgress(context, effectId, operation, events);
    }

    /// <summary>
    /// Effect $59 charge progress path: sets battle phase $B6=3 and increments $0C37.
    /// </summary>
    private static void RunSpiritBombChargeProgress(
        ContentEffectContext context,
        string effectId,
        EffectOperation operation,
        List<ContentEffectEvent> events)
    {
        SetGlobalCounterValue(
            context,
            effectId,
            operation.Op,
            OriginalBattlePhaseCounter,
            OriginalSpiritBombPhase,
            events);
        var increment = new EffectOperation
        {
            Op = operation.Op,
            FlagId = OriginalSpiritBombCounter,
            Amount = operation.Amount == 0 ? 1 : operation.Amount
        };
        IncrementGlobalCounter(context, effectId, increment, events);
    }

    /// <summary>
    /// Effect $55 charged Spirit Bomb release clears the $0C37 charge byte.
    /// </summary>
    private static void ClearSpiritBombChargeState(
        ContentEffectContext context,
        string effectId,
        EffectOperation operation,
        List<ContentEffectEvent> events)
    {
        var clear = new EffectOperation
        {
            Op = operation.Op,
            FlagId = OriginalSpiritBombCounter
        };
        ClearGlobalCounter(context, effectId, clear, events);
    }

    private static void RunBodySwitchPrepass(
        ContentEffectContext context,
        string effectId,
        EffectOperation operation,
        List<ContentEffectEvent> events)
    {
        if (context.State.BodySwitchState != 0)
        {
            if (!TryRestoreBodySwitchStagedRecords(context, effectId, operation.Op, events, addSkipWhenUnavailable: false))
            {
                SetBodySwitchState(context, effectId, operation.Op, 0, events);
            }
        }

        if (context.State.ScenarioId == PostDamageController.CaptainGinyuScenarioId)
        {
            SetGlobalCounterValue(context, effectId, operation.Op, OriginalHitCountCounter, 3, events);
            SetGlobalCounterValue(context, effectId, operation.Op, OriginalResultRankCounter, 3, events);
            SetBodySwitchState(context, effectId, operation.Op, OriginalBodySwitchPendingState, events);
            return;
        }

        var removalToken = string.IsNullOrWhiteSpace(operation.FlagId)
            ? OriginalBodySwitchRemovalToken
            : operation.FlagId;
        if (context.State.EventTokens.Remove(removalToken))
        {
            SetBodySwitchState(context, effectId, operation.Op, OriginalBodySwitchRemovalState, events);
            SetGlobalCounterValue(context, effectId, operation.Op, OriginalHitCountCounter, 0, events);
            return;
        }

        if (operation.Amount != 0 && operation.BonusAmount >= 2)
        {
            SetBodySwitchState(context, effectId, operation.Op, OriginalBodySwitchPendingState, events);
            return;
        }

        events.Add(new ContentEffectEvent(
            ContentEffectEventKind.OperationSkipped,
            actor: context.Source,
            target: context.Target,
            effectId: effectId,
            operation: operation.Op));
    }

    private static void RunBodySwitchExecutor(
        ContentEffectContext context,
        string effectId,
        EffectOperation operation,
        ResolvedTarget target,
        List<ContentEffectEvent> events)
    {
        if ((context.State.BodySwitchState & OriginalBodySwitchRemovalState) != 0)
        {
            KnockOut(context, effectId, operation, target, events);
            SetGlobalCounterValue(context, effectId, operation.Op, OriginalBattlePhaseCounter, 4, events);
            return;
        }

        if (operation.Amount != 0 && operation.BonusAmount >= 2)
        {
            SetGlobalCounterValue(context, effectId, operation.Op, OriginalBattlePhaseCounter, 2, events);
            return;
        }

        events.Add(new ContentEffectEvent(
            ContentEffectEventKind.OperationSkipped,
            actor: context.Source,
            target: target.Actor,
            effectId: effectId,
            operation: operation.Op));
    }

    private static void StageBodySwitchSwap(
        ContentEffectContext context,
        string effectId,
        EffectOperation operation,
        ResolvedTarget target,
        List<ContentEffectEvent> events)
    {
        if (context.State.BodySwitchState != OriginalBodySwitchPendingState)
        {
            events.Add(new ContentEffectEvent(
                ContentEffectEventKind.OperationSkipped,
                actor: context.Source,
                target: target.Actor,
                effectId: effectId,
                operation: operation.Op));
            return;
        }

        var (playerActor, opponentActor) = BodySwitchRecordFields.GetPlayerAndOpponent(context.Source, target.Actor);
        var source = ResolveActor(context.State, playerActor);
        target = ResolveActor(context.State, opponentActor);
        var sourceSnapshot = BattleRecordSnapshot.FromRecord(source.Record);
        var targetSnapshot = BattleRecordSnapshot.FromRecord(target.Record);

        context.State.BodySwitchSourceSide = source.Actor.Side;
        context.State.BodySwitchSourceIndex = source.Actor.Index;
        context.State.BodySwitchTargetSide = target.Actor.Side;
        context.State.BodySwitchTargetIndex = target.Actor.Index;
        context.State.BodySwitchSourceSnapshot = sourceSnapshot;
        context.State.BodySwitchTargetSnapshot = targetSnapshot;

        BodySwitchRecordFields.Exchange(source.Record, target.Record);

        target.Record.FavoriteCardStyle = sourceSnapshot.FavoriteCardStyle;
        source.Record.CardId = OriginalCaptainGinyuActorId;
        source.Record.FavoriteCardStyle = OriginalCaptainGinyuStyle;
        source.Record.SlotFlags = (byte)(source.Record.SlotFlags | 0x80);
        target.Record.SlotFlags = (byte)(target.Record.SlotFlags & 0x7F);
        source.Record.Control = (byte)(source.Record.Control | 0x70);
        source.Record.CurrentHp = 10;

        ClearBodySwitchVolatileState(context.State);
        SetBodySwitchState(context, effectId, operation.Op, OriginalBodySwitchStagedState, events);
        events.Add(new ContentEffectEvent(
            ContentEffectEventKind.StatChanged,
            actor: context.Source,
            target: source.Actor,
            effectId: effectId,
            operation: operation.Op,
            stat: "cardId",
            previousValue: targetSnapshot.CardId,
            currentValue: source.Record.CardId,
            amount: source.Record.CardId - targetSnapshot.CardId));
        events.Add(new ContentEffectEvent(
            ContentEffectEventKind.HpChanged,
            actor: context.Source,
            target: source.Actor,
            effectId: effectId,
            operation: operation.Op,
            previousValue: targetSnapshot.CurrentHp,
            currentValue: source.Record.CurrentHp,
            amount: source.Record.CurrentHp - targetSnapshot.CurrentHp));
    }

    private static void RestoreBodySwitchStagedRecords(
        ContentEffectContext context,
        string effectId,
        EffectOperation operation,
        List<ContentEffectEvent> events)
    {
        _ = TryRestoreBodySwitchStagedRecords(context, effectId, operation.Op, events, addSkipWhenUnavailable: true);
    }

    private static void RunBodySwitchCopyBack(
        ContentEffectContext context,
        string effectId,
        EffectOperation operation,
        List<ContentEffectEvent> events)
    {
        if (!TryResolveBodySwitchStagedRecords(context, out var source, out var target))
        {
            events.Add(new ContentEffectEvent(
                ContentEffectEventKind.OperationSkipped,
                actor: context.Source,
                target: context.Target,
                effectId: effectId,
                operation: operation.Op));
            return;
        }

        // $85:9DA1 and $85:9DF1 independently gate the selected saved player
        // and opposing records. The second branch can follow the first one,
        // including when the first branch already cleared the staged phase.
        var sourceKnockedOut = context.Source == source.Actor && source.Record.CurrentHp == 0;
        var targetKnockedOut = context.Target == target.Actor && target.Record.CurrentHp == 0;
        if (!sourceKnockedOut && !targetKnockedOut)
        {
            events.Add(new ContentEffectEvent(
                ContentEffectEventKind.OperationSkipped,
                actor: context.Source,
                target: context.Target,
                effectId: effectId,
                operation: operation.Op));
            return;
        }

        // The ROM's exchange lane is separate from the long records. Detach
        // an aliased Core lane before restoration so changing its identity
        // cannot overwrite a persistent record or inherit restored body stats.
        var activeSlot = context.State.ActiveSlot;
        if (targetKnockedOut && activeSlot is not null &&
            (context.State.PlayerRecords.Contains(activeSlot) || context.State.OpponentRecords.Contains(activeSlot)))
        {
            activeSlot = BattleRecordSnapshot.FromRecord(activeSlot).ToRecord();
        }

        if (sourceKnockedOut)
        {
            var savedTarget = context.State.BodySwitchTargetSnapshot!;
            CopyBodySwitchLiveTargetFieldsToSource(target.Record, source.Record);
            target.Record.CardId = savedTarget.CardId;
            target.Record.FavoriteCardStyle = savedTarget.FavoriteCardStyle;
            if (context.State.ScenarioId == PostDamageController.CaptainGinyuScenarioId)
            {
                events.Add(new ContentEffectEvent(
                    ContentEffectEventKind.StatChanged,
                    actor: context.Source,
                    effectId: effectId,
                    operation: operation.Op,
                    stat: "bodySwitchState",
                    previousValue: OriginalBodySwitchStagedState,
                    currentValue: OriginalBodySwitchStagedState));
            }
            else
            {
                ClearBodySwitchSavedState(context.State);
                SetBodySwitchState(context, effectId, operation.Op, 0, events);
            }
        }

        if (targetKnockedOut)
        {
            // $85:9E01 calls the real deferred restore only while still
            // staged, removes the opposing record, and leaves the player at
            // exactly 6 HP. $85:B6B2 selects a lane; it does not refresh stats.
            _ = TryRestoreBodySwitchStagedRecords(context, effectId, operation.Op, events, addSkipWhenUnavailable: false);
            target.Record.SlotFlags = 0;
            source.Record.SlotFlags |= BattleRecordFlags.HighFlagsMask;
            var previousHp = source.Record.CurrentHp;
            source.Record.CurrentHp = 6;
            if (activeSlot is not null)
            {
                activeSlot.CardId = source.Record.CardId;
                context.State.ActiveSlot = activeSlot;
            }

            events.Add(new ContentEffectEvent(
                ContentEffectEventKind.HpChanged,
                actor: context.Source,
                target: source.Actor,
                effectId: effectId,
                operation: operation.Op,
                amount: 6 - previousHp,
                previousValue: previousHp,
                currentValue: 6));
        }
    }

    private static void RunDefeatedPartyScenarioTransition(
        ContentEffectContext context,
        string effectId,
        EffectOperation operation,
        ResolvedTarget active,
        List<ContentEffectEvent> events)
    {
        if (!DefeatedPartyScenarioTransition.ShouldTrigger(
                context.State.ScenarioId,
                active.Record,
                context.State.DefeatedPartyBits))
        {
            events.Add(new ContentEffectEvent(
                ContentEffectEventKind.OperationSkipped,
                actor: context.Source,
                target: active.Actor,
                effectId: effectId,
                operation: operation.Op,
                stat: "defeatedPartyScenarioTransition",
                currentValue: context.State.DefeatedPartyBits));
            return;
        }

        var previousEffectId = active.Record.CurrentEffectId;
        active.Record.CurrentEffectId = DefeatedPartyScenarioTransition.EffectId;
        events.Add(new ContentEffectEvent(
            ContentEffectEventKind.StatChanged,
            actor: context.Source,
            target: active.Actor,
            effectId: effectId,
            operation: operation.Op,
            stat: "currentEffectId",
            amount: DefeatedPartyScenarioTransition.EffectId - previousEffectId,
            previousValue: previousEffectId,
            currentValue: DefeatedPartyScenarioTransition.EffectId));

        ClearDefeatedPartyTransitionVolatileState(context, effectId, operation.Op, events);
        SetGlobalCounterValue(
            context,
            effectId,
            operation.Op,
            OriginalBattleControllerPhaseCounter,
            DefeatedPartyScenarioTransition.BattleControllerPhase,
            events);
        SetGlobalCounterValue(
            context,
            effectId,
            operation.Op,
            OriginalBattleControllerSubphaseCounter,
            0,
            events);
    }

    private static void ClearDefeatedPartyTransitionVolatileState(
        ContentEffectContext context,
        string effectId,
        string operation,
        List<ContentEffectEvent> events)
    {
        SetSelectorStateByte(
            context,
            effectId,
            operation,
            "selectorKaiokenState",
            context.State.SelectorState.KaiokenState,
            0,
            value => context.State.SelectorState.KaiokenState = value,
            events);
        SetSelectorStateByte(
            context,
            effectId,
            operation,
            "selectorSpiritBombState",
            context.State.SelectorState.SpiritBombState,
            0,
            value => context.State.SelectorState.SpiritBombState = value,
            events);
        ClearGlobalCounter(
            context,
            effectId,
            new EffectOperation { Op = operation, FlagId = OriginalSpiritBombCounter },
            events);
        ClearGlobalFlag(
            context,
            effectId,
            new EffectOperation { Op = operation, FlagId = OriginalBodySwitchSupportFlag },
            events);

        foreach (var record in context.State.PlayerRecords.Concat(context.State.OpponentRecords))
        {
            record.Flags.Remove(OriginalKaiokenStateFlag);
        }
    }

    private static void SetSelectorStateByte(
        ContentEffectContext context,
        string effectId,
        string operation,
        string stat,
        byte previousValue,
        byte currentValue,
        Action<byte> setValue,
        List<ContentEffectEvent> events)
    {
        if (previousValue == currentValue)
        {
            return;
        }

        setValue(currentValue);
        events.Add(new ContentEffectEvent(
            ContentEffectEventKind.StatChanged,
            actor: context.Source,
            target: null,
            effectId: effectId,
            operation: operation,
            stat: stat,
            amount: currentValue - previousValue,
            previousValue: previousValue,
            currentValue: currentValue));
    }

    private static bool TryRestoreBodySwitchStagedRecords(
        ContentEffectContext context,
        string effectId,
        string operation,
        List<ContentEffectEvent> events,
        bool addSkipWhenUnavailable)
    {
        if (context.State.BodySwitchState != OriginalBodySwitchStagedState ||
            context.State.BodySwitchSourceSide is not BattleSide sourceSide ||
            context.State.BodySwitchTargetSide is not BattleSide targetSide ||
            context.State.BodySwitchSourceSnapshot is null ||
            context.State.BodySwitchTargetSnapshot is null ||
            context.State.BodySwitchSourceIndex < 0 ||
            context.State.BodySwitchTargetIndex < 0)
        {
            if (addSkipWhenUnavailable)
            {
                events.Add(new ContentEffectEvent(
                    ContentEffectEventKind.OperationSkipped,
                    actor: context.Source,
                    target: context.Target,
                    effectId: effectId,
                    operation: operation));
            }

            return false;
        }

        var source = ResolveActor(
            context.State,
            new BattleActorRef(sourceSide, context.State.BodySwitchSourceIndex));
        var target = ResolveActor(
            context.State,
            new BattleActorRef(targetSide, context.State.BodySwitchTargetIndex));

        // Restore the live body fields, including any changes since staging.
        // Saved snapshots retain original identity for presentation/copy-back;
        // they are not a rollback of the current records.
        BodySwitchRecordFields.Exchange(source.Record, target.Record);
        ClearBodySwitchSavedState(context.State);
        SetBodySwitchState(context, effectId, operation, 0, events);
        return true;
    }

    private static bool TryResolveBodySwitchStagedRecords(
        ContentEffectContext context,
        out ResolvedTarget source,
        out ResolvedTarget target)
    {
        source = default;
        target = default;
        if (context.State.BodySwitchState != OriginalBodySwitchStagedState ||
            context.State.BodySwitchSourceSide is not BattleSide sourceSide ||
            context.State.BodySwitchTargetSide is not BattleSide targetSide ||
            context.State.BodySwitchSourceSnapshot is null ||
            context.State.BodySwitchTargetSnapshot is null ||
            context.State.BodySwitchSourceIndex < 0 ||
            context.State.BodySwitchTargetIndex < 0)
        {
            return false;
        }

        source = ResolveActor(
            context.State,
            new BattleActorRef(sourceSide, context.State.BodySwitchSourceIndex));
        target = ResolveActor(
            context.State,
            new BattleActorRef(targetSide, context.State.BodySwitchTargetIndex));
        return true;
    }

    private static void CopyBodySwitchLiveTargetFieldsToSource(BattleRecord liveTarget, BattleRecord source)
    {
        // $85:9DB7..9DE4 copies current +$01..+$0D and style; only the
        // opposing identity/style are restored from saved staging bytes.
        source.CardId = liveTarget.CardId;
        source.Level = liveTarget.Level;
        source.CurrentHp = 0;
        source.CurrentKi = liveTarget.CurrentKi;
        source.MaxKi = liveTarget.MaxKi;
        source.BaseBattlePower = liveTarget.BaseBattlePower;
        source.EffectiveBattlePower = liveTarget.EffectiveBattlePower;
        source.MaxHp = liveTarget.MaxHp;
        source.FavoriteCardStyle = liveTarget.FavoriteCardStyle;
    }

    private static void ClearBodySwitchSavedState(BattleState state)
    {
        state.BodySwitchSourceSide = null;
        state.BodySwitchSourceIndex = -1;
        state.BodySwitchTargetSide = null;
        state.BodySwitchTargetIndex = -1;
        state.BodySwitchSourceSnapshot = null;
        state.BodySwitchTargetSnapshot = null;
    }

    private static void ClearBodySwitchVolatileState(BattleState state)
    {
        state.GlobalCounters.Remove(OriginalSpiritBombCounter);
        state.GlobalFlags.Remove(OriginalBodySwitchSupportFlag);
        foreach (var record in state.PlayerRecords.Concat(state.OpponentRecords))
        {
            record.Flags.Remove(OriginalKaiokenStateFlag);
        }
    }

    private static void SetBodySwitchState(
        ContentEffectContext context,
        string effectId,
        string operation,
        int state,
        List<ContentEffectEvent> events)
    {
        var previous = context.State.BodySwitchState;
        context.State.BodySwitchState = state;
        events.Add(new ContentEffectEvent(
            ContentEffectEventKind.StatChanged,
            actor: context.Source,
            target: null,
            effectId: effectId,
            operation: operation,
            stat: "bodySwitchState",
            amount: state - previous,
            previousValue: previous,
            currentValue: state));
    }

    /// <summary>
    /// Effect <c>setGlobalFlagIfActiveCardEquals</c> models gates where the original handler
    /// first checks the active source card byte (+$01) before writing an encounter flag.
    /// </summary>
    private static void SetGlobalFlagIfActiveCardEquals(
        ContentEffectContext context,
        string effectId,
        EffectOperation operation,
        ResolvedTarget target,
        List<ContentEffectEvent> events)
    {
        RequireId(operation.FlagId, "flagId", operation.Op);
        if (target.Record.CardId != (byte)operation.CardId)
        {
            events.Add(new ContentEffectEvent(
                ContentEffectEventKind.OperationSkipped,
                actor: context.Source,
                target: target.Actor,
                effectId: effectId,
                operation: operation.Op,
                flagId: operation.FlagId));
            return;
        }

        SetGlobalFlag(context, effectId, operation, events);
    }

    private static void SetGlobalCounterIfActiveCardEquals(
        ContentEffectContext context,
        string effectId,
        EffectOperation operation,
        ResolvedTarget target,
        List<ContentEffectEvent> events)
    {
        RequireId(operation.FlagId, "flagId", operation.Op);
        if (target.Record.CardId != (byte)operation.CardId)
        {
            events.Add(new ContentEffectEvent(
                ContentEffectEventKind.OperationSkipped,
                actor: context.Source,
                target: target.Actor,
                effectId: effectId,
                operation: operation.Op,
                flagId: operation.FlagId));
            return;
        }

        SetGlobalCounter(context, effectId, operation, events);
    }

    private static void RequestSprite(
        ContentEffectContext context,
        string effectId,
        EffectOperation operation,
        List<ContentEffectEvent> events)
    {
        RequireId(operation.SpriteRef, "spriteRef", operation.Op);
        events.Add(new ContentEffectEvent(
            ContentEffectEventKind.SpriteRequested,
            actor: context.Source,
            target: context.Target,
            effectId: effectId,
            operation: operation.Op,
            spriteId: operation.SpriteRef));
    }

    private static void RequestSound(
        ContentEffectContext context,
        string effectId,
        EffectOperation operation,
        List<ContentEffectEvent> events)
    {
        RequireId(operation.SoundRef, "soundRef", operation.Op);
        events.Add(new ContentEffectEvent(
            ContentEffectEventKind.SoundRequested,
            actor: context.Source,
            target: context.Target,
            effectId: effectId,
            operation: operation.Op,
            soundId: operation.SoundRef));
    }

    private static List<ResolvedTarget> ResolveTargets(ContentEffectContext context, string selector)
    {
        var resolvedSelector = string.IsNullOrWhiteSpace(selector) ? "target" : selector;
        return resolvedSelector switch
        {
            "self" or "source" => new List<ResolvedTarget> { ResolveActor(context.State, context.Source) },
            "target" => new List<ResolvedTarget> { ResolveActor(context.State, context.Target ?? FindFirstOpponent(context)) },
            "ally" => new List<ResolvedTarget> { FindFirstLiving(context.State, context.Source.Side, context.Source) },
            "opponent" => new List<ResolvedTarget> { ResolveActor(context.State, context.Target ?? FindFirstOpponent(context)) },
            "all-allies" => ResolveSide(context.State, context.Source.Side),
            "all-opponents" => ResolveSide(context.State, Opposite(context.Source.Side)),
            "all-combatants" => ResolveSide(context.State, BattleSide.Player)
                .Concat(ResolveSide(context.State, BattleSide.Opponent))
                .ToList(),
            "all-records" => ResolveAllRecords(context.State),
            "field" => new List<ResolvedTarget>(),
            _ => throw new InvalidDataException($"Unsupported effect target selector '{selector}'.")
        };
    }

    private static BattleActorRef FindFirstOpponent(ContentEffectContext context)
    {
        return FindFirstLiving(context.State, Opposite(context.Source.Side), null).Actor;
    }

    private static ResolvedTarget FindFirstLiving(BattleState state, BattleSide side, BattleActorRef? fallback)
    {
        var records = GetRecords(state, side);
        for (var index = 0; index < records.Count; index++)
        {
            if (records[index].CurrentHp > 0)
            {
                return new ResolvedTarget(new BattleActorRef(side, index), records[index]);
            }
        }

        return fallback is null
            ? throw new InvalidDataException($"No living {side} target is available.")
            : ResolveActor(state, fallback.Value);
    }

    private static List<ResolvedTarget> ResolveSide(BattleState state, BattleSide side)
    {
        var records = GetRecords(state, side);
        var targets = new List<ResolvedTarget>();
        for (var index = 0; index < records.Count; index++)
        {
            if (records[index].CurrentHp > 0)
            {
                targets.Add(new ResolvedTarget(new BattleActorRef(side, index), records[index]));
            }
        }

        return targets;
    }

    private static List<ResolvedTarget> ResolveAllRecords(BattleState state)
    {
        return ResolveRecords(state, BattleSide.Player)
            .Concat(ResolveRecords(state, BattleSide.Opponent))
            .ToList();
    }

    private static List<ResolvedTarget> ResolveRecords(BattleState state, BattleSide side)
    {
        var records = GetRecords(state, side);
        var targets = new List<ResolvedTarget>();
        for (var index = 0; index < records.Count; index++)
        {
            targets.Add(new ResolvedTarget(new BattleActorRef(side, index), records[index]));
        }

        return targets;
    }

    private static ResolvedTarget ResolveActor(BattleState state, BattleActorRef actor)
    {
        var records = GetRecords(state, actor.Side);
        if (actor.Index < 0 || actor.Index >= records.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(actor), $"Actor {actor.Side}[{actor.Index}] is outside the battle state.");
        }

        return new ResolvedTarget(actor, records[actor.Index]);
    }

    private static List<BattleRecord> GetRecords(BattleState state, BattleSide side)
    {
        return side == BattleSide.Player ? state.PlayerRecords : state.OpponentRecords;
    }

    private static BattleSide Opposite(BattleSide side)
    {
        return side == BattleSide.Player ? BattleSide.Opponent : BattleSide.Player;
    }

    private static bool ChancePasses(double chance, ContentEffectContext context)
    {
        if (chance >= 1)
        {
            return true;
        }

        if (chance <= 0)
        {
            return false;
        }

        return context.Random is null || context.Random.NextByte() / 255.0 < chance;
    }

    private static bool RandomMaskMatches(ContentEffectContext context, EffectOperation operation)
    {
        if (operation.RandomMask == 0)
        {
            return false;
        }

        if (context.Random is null)
        {
            return false;
        }

        return (context.Random.NextByte() & operation.RandomMask) == operation.RandomEquals;
    }

    private static int ResolveDelta(long currentValue, EffectOperation operation)
    {
        var percentDelta = operation.Percent == 0
            ? 0
            : (int)Math.Round(currentValue * operation.Percent / 100.0, MidpointRounding.AwayFromZero);
        return operation.Amount + percentDelta;
    }

    private static int ClampResource(int value, int maxValue)
    {
        var clamped = Math.Max(0, value);
        return maxValue > 0 ? Math.Min(clamped, maxValue) : clamped;
    }

    private static long GetStat(BattleRecord record, string stat)
    {
        return stat switch
        {
            "hp" => record.CurrentHp,
            "ki" => record.CurrentKi,
            "attack" => record.Attack,
            "defense" => record.Defense,
            "defenseScale" => record.DefenseScale,
            "speed" => record.Speed,
            "battlePower" => record.EffectiveBattlePower,
            _ => throw new InvalidDataException($"Unsupported stat '{stat}'.")
        };
    }

    private static void SetStat(BattleRecord record, string stat, long value)
    {
        switch (stat)
        {
            case "hp":
                record.CurrentHp = ClampResource(checked((int)value), record.MaxHp);
                break;
            case "ki":
                record.CurrentKi = ClampResource(checked((int)value), record.MaxKi);
                break;
            case "attack":
                record.Attack = checked((int)value);
                break;
            case "defense":
                record.Defense = checked((int)value);
                break;
            case "defenseScale":
                record.DefenseScale = checked((int)value);
                break;
            case "speed":
                record.Speed = checked((int)value);
                break;
            case "battlePower":
                record.EffectiveBattlePower = value;
                break;
            default:
                throw new InvalidDataException($"Unsupported stat '{stat}'.");
        }
    }

    private static void RequireId(string id, string field, string operation)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            throw new InvalidDataException($"Operation {operation} requires {field}.");
        }
    }

    private readonly record struct ResolvedTarget(BattleActorRef Actor, BattleRecord Record);
}
