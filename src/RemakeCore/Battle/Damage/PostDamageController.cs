namespace DbzLotss.RemakeCore.Battle.Damage;

public static class PostDamageController
{
    public const byte KoEffectId = 0x1E;
    public const int CaptainGinyuScenarioId = 0x51;
    public const int BodySwitchCompleteState = 2;
    private const long OriginalBattlePower24BitMax = 0xFFFFFF;

    public static PostDamageResult Apply(BattleRecord target, PostDamageInput input)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(input);

        return ApplyCore(
            target,
            input.HitCount,
            input.Rank,
            Math.Max(0, input.Damage),
            ClampDamageToInt(input.Damage),
            forceLethalDamage: false,
            IsProtected(input.TargetSide, input.SideSkipMode),
            input.TargetSide == BattleSide.Opponent,
            input.ScenarioId,
            input.BodySwitchState);
    }

    public static PostDamageResult Apply(
        BattleRecord target,
        BattleResultState resultState,
        BattleSide targetSide,
        DamageSideSkipMode sideSkipMode = DamageSideSkipMode.None,
        int scenarioId = 0,
        int bodySwitchState = 0)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(resultState);

        return ApplyCore(
            target,
            resultState.HitCount,
            resultState.Rank,
            resultState.Damage24,
            resultState.DamageLowWord,
            resultState.DamageHigh != 0,
            IsProtected(targetSide, sideSkipMode),
            targetSide == BattleSide.Opponent,
            scenarioId,
            bodySwitchState);
    }

    public static PostDamageResult Apply(
        BattleRecord target,
        BattleResultState resultState,
        DamageExchangeSlot targetSlot,
        int rawSideSkip1700,
        int scenarioId = 0,
        int bodySwitchState = 0)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(resultState);

        return ApplyCore(
            target,
            resultState.HitCount,
            resultState.Rank,
            resultState.Damage24,
            resultState.DamageLowWord,
            resultState.DamageHigh != 0,
            DamageSideSkip.IsProtected(targetSlot, rawSideSkip1700),
            targetSlot == DamageExchangeSlot.Slot1440,
            scenarioId,
            bodySwitchState);
    }

    public static PostDamageResult Apply(
        BattleState state,
        BattleRecord target,
        BattleResultState resultState,
        DamageExchangeSlot targetSlot,
        int rawSideSkip1700,
        Func<byte, bool>? isSpecialCard = null,
        byte presentationState01D6 = 0)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(resultState);

        if (TryRestoreBpX10State(target, presentationState01D6, isSpecialCard, out var restoredResult))
        {
            return restoredResult;
        }

        var result = Apply(
            target,
            resultState,
            targetSlot,
            rawSideSkip1700,
            state.ScenarioId,
            state.BodySwitchState);

        if (result.Defeated)
        {
            PublishKoState(state, targetSlot, target.CardId);
        }

        return result;
    }

    private static bool TryRestoreBpX10State(
        BattleRecord target,
        byte presentationState01D6,
        Func<byte, bool>? isSpecialCard,
        out PostDamageResult result)
    {
        var previousHp = target.CurrentHp;
        result = new PostDamageResult(
            PostDamagePresentation.SurvivedDamage,
            subtractedHp: false,
            sideSkipProtected: false,
            defeated: false,
            oneHpExceptionApplied: false,
            previousHp,
            target.CurrentHp);

        // 05:A435 tests the sign of $01D6 before checking either target slot's identity.
        if (presentationState01D6 >= 0x80 || isSpecialCard is null)
        {
            return false;
        }

        if (!isSpecialCard((byte)(target.CardId & 0x7F)) || isSpecialCard((byte)(target.QueuedCardId & 0x7F)))
        {
            return false;
        }

        var previousBattlePower = target.EffectiveBattlePower > 0
            ? target.EffectiveBattlePower
            : target.BaseBattlePower;
        var restoredBattlePower = Math.Min(
            OriginalBattlePower24BitMax,
            Math.Max(0, previousBattlePower)) / 10;
        target.CardId = target.QueuedCardId;
        target.BaseBattlePower = restoredBattlePower;
        target.EffectiveBattlePower = restoredBattlePower;
        result = new PostDamageResult(
            PostDamagePresentation.BpX10Restored,
            subtractedHp: false,
            sideSkipProtected: false,
            defeated: false,
            oneHpExceptionApplied: false,
            previousHp,
            target.CurrentHp,
            bpX10Restored: true);
        return true;
    }

    private static PostDamageResult ApplyCore(
        BattleRecord target,
        int hitCount,
        int rank,
        long resultMagnitude,
        int hpDamage,
        bool forceLethalDamage,
        bool sideSkipProtected,
        bool oneHpExceptionEligible,
        int scenarioId,
        int bodySwitchState)
    {
        var previousHp = target.CurrentHp;

        if (hitCount == 0)
        {
            return Result(PostDamagePresentation.NoHitOrNoDamage);
        }

        if (rank == 0)
        {
            return Result(PostDamagePresentation.RankZero);
        }

        if (rank == 1 || resultMagnitude <= 0)
        {
            return Result(PostDamagePresentation.RankOne);
        }

        // Protection skips subtraction, but the original still tests the remaining HP.
        if (!sideSkipProtected)
        {
            var remaining = forceLethalDamage ? -1 : target.CurrentHp - Math.Max(0, hpDamage);
            target.CurrentHp = Math.Max(0, remaining);
        }

        if (target.CurrentHp > 0)
        {
            return new PostDamageResult(
                PostDamagePresentation.SurvivedDamage,
                subtractedHp: !sideSkipProtected,
                sideSkipProtected: sideSkipProtected,
                defeated: false,
                oneHpExceptionApplied: false,
                previousHp,
                target.CurrentHp);
        }

        if (oneHpExceptionEligible &&
            scenarioId == CaptainGinyuScenarioId &&
            bodySwitchState != BodySwitchCompleteState)
        {
            target.CurrentHp = 1;
            return new PostDamageResult(
                PostDamagePresentation.SurvivedDamage,
                subtractedHp: !sideSkipProtected,
                sideSkipProtected: sideSkipProtected,
                defeated: false,
                oneHpExceptionApplied: true,
                previousHp,
                target.CurrentHp);
        }

        ApplyKoCleanup(target);
        return new PostDamageResult(
            PostDamagePresentation.Defeated,
            subtractedHp: !sideSkipProtected,
            sideSkipProtected: sideSkipProtected,
            defeated: true,
            oneHpExceptionApplied: false,
            previousHp,
            target.CurrentHp);

        PostDamageResult Result(byte presentationId)
        {
            return new PostDamageResult(
                presentationId,
                subtractedHp: false,
                sideSkipProtected: false,
                defeated: false,
                oneHpExceptionApplied: false,
                previousHp,
                target.CurrentHp);
        }
    }

    public static bool IsProtected(BattleSide targetSide, DamageSideSkipMode mode)
    {
        return mode == DamageSideSkipMode.ProtectAnyTarget ||
            (mode == DamageSideSkipMode.ProtectPlayerTarget && targetSide == BattleSide.Player) ||
            (mode == DamageSideSkipMode.ProtectOpponentTarget && targetSide == BattleSide.Opponent);
    }

    public static void ApplyKoCleanup(BattleRecord target)
    {
        ArgumentNullException.ThrowIfNull(target);
        target.SlotFlags = BattleRecordFlags.ClearPresent(target.SlotFlags);
        target.CurrentHp = 0;
        target.CurrentEffectId = KoEffectId;
    }

    public static void PublishKoState(BattleState state, DamageExchangeSlot targetSlot, byte defeatedActorId)
    {
        ArgumentNullException.ThrowIfNull(state);

        var markers = KoSideMarker.MarkDefeated(targetSlot);
        if (markers.FirstSideMarker != KoSideMarker.None)
        {
            state.FirstSideKoMarker = markers.FirstSideMarker;
        }

        if (markers.SecondSideMarker != KoSideMarker.None)
        {
            state.SecondSideKoMarker = markers.SecondSideMarker;
        }

        if (targetSlot == DamageExchangeSlot.Slot1400)
        {
            state.DefeatedPartyBits = DefeatedPartyQueue.QueueActor(state.DefeatedPartyBits, defeatedActorId);
        }
    }

    private static int ClampDamageToInt(long damage)
    {
        if (damage <= 0)
        {
            return 0;
        }

        return damage > int.MaxValue ? int.MaxValue : (int)damage;
    }
}
