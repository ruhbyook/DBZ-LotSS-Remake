using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Events;

namespace DbzLotss.RemakeCore.Content.Effects;

public static class EffectVmBattleSlotCommandExecutor
{
    private const long OriginalBattlePower24BitMax = 0xFFFFFF;
    private const int OriginalBodySwitchPendingState = 1;
    private const int OriginalBodySwitchStagedState = 2;
    private const byte OriginalCaptainGinyuActorId = 0x31;
    private const byte OriginalCaptainGinyuStyle = 0x04;
    private const string OriginalCopyTransformedFlag = "original.flag.copy_transformed";
    private const string OriginalKaiokenStateFlag = "original.flag.kaioken_active";
    private const string OriginalSpiritBombCounter = "original.global_counter.spirit_bomb_0c37";
    private const string OriginalBodySwitchSupportFlag = "original.global_flag.body_switch_support_01ee";

    public static EffectVmCommandExecutionResult Execute(
        ReadOnlySpan<byte> stream,
        int commandCursor,
        EffectVmControlState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        var command = EffectCommandDecoder.Decode(stream, commandCursor);
        var length = command.EncodedLength
            ?? throw new NotSupportedException($"Effect command ${command.CommandId:X2} does not have a known battle-slot width.");

        return command.CommandId switch
        {
            0x3D => RunCopyStaging(commandCursor, length, state),
            0x47 => RunBodySwitchStaging(commandCursor, length, state),
            0x59 => RunConditionalStagedDisplayCopy(commandCursor, length, state),
            0x63 => RunActiveStagedDisplayCopy(commandCursor, length, state),
            _ => throw new NotSupportedException($"Effect command ${command.CommandId:X2} is not a supported battle-slot command.")
        };
    }

    private static EffectVmCommandExecutionResult RunCopyStaging(int cursor, int length, EffectVmControlState state)
    {
        var stage = state.CopyStaging ?? throw new NotSupportedException("Copy requires the original live-roster and palette owner.");
        stage();
        state.ActorCommandTimer2B = 0;
        return EffectVmCommandExecutionResult.Advanced(cursor, cursor + length, length, continuesSameTick: false);
    }

    private static EffectVmCommandExecutionResult RunBodySwitchStaging(int cursor, int length, EffectVmControlState state)
    {
        var stage = state.BodySwitchStaging ?? throw new NotSupportedException("Body Switch staging requires the original shared-memory and palette owner.");
        stage();
        // 85:D301 jumps to DD51: advance one byte, clear2B and return.
        // The next command belongs to the following drawing update.
        return EffectVmCommandExecutionResult.Advanced(cursor, cursor + length, length,
            continuesSameTick: state.LegacyBodySwitchTiming);
    }

    public static EffectVmCommandExecutionResult Execute(
        ReadOnlySpan<byte> stream,
        int commandCursor,
        BattleState battleState,
        BattleActorRef activeActor,
        BattleActorRef? opposingActor = null)
    {
        ArgumentNullException.ThrowIfNull(battleState);

        var command = EffectCommandDecoder.Decode(stream, commandCursor);
        var length = command.EncodedLength
            ?? throw new NotSupportedException($"Effect command ${command.CommandId:X2} does not have a known battle-slot width.");

        return command.CommandId switch
        {
            0x3D => CopyStrongestEligiblePlayerRecord(commandCursor, length, battleState, activeActor),
            0x47 => StageBodySwitch(commandCursor, length, battleState, activeActor, RequireOpposingActor(opposingActor)),
            _ => throw new NotSupportedException($"Effect command ${command.CommandId:X2} is not a supported battle-slot record command.")
        };
    }

    private static EffectVmCommandExecutionResult RunConditionalStagedDisplayCopy(
        int commandCursor,
        int length,
        EffectVmControlState state)
    {
        if ((state.PresentationCounter14E8 & 0xFF) != 0x02)
        {
            return EffectVmCommandExecutionResult.Advanced(commandCursor, commandCursor + length, length);
        }

        if ((state.CurrentEffectIdB7 & 0xFF) == 0x60)
        {
            CopyPrimaryLaneToStagedDisplay(seed: 0x23, state);
        }
        else
        {
            CopySecondaryLaneToStagedDisplay(seed: 0x00, state);
        }

        FinalizeStagedDisplayCopy(state);
        return EffectVmCommandExecutionResult.Advanced(commandCursor, commandCursor + length, length);
    }

    private static EffectVmCommandExecutionResult RunActiveStagedDisplayCopy(
        int commandCursor,
        int length,
        EffectVmControlState state)
    {
        CopyPrimaryLaneToStagedDisplay(seed: 0x09, state);
        FinalizeStagedDisplayCopy(state);
        return EffectVmCommandExecutionResult.Advanced(commandCursor, commandCursor + length, length);
    }

    private static void CopyPrimaryLaneToStagedDisplay(int seed, EffectVmControlState state)
    {
        state.StagedDisplay1480State20 = seed & 0xFF;
        state.StagedDisplay1481Pose = state.PrimaryDisplayLane1421Pose & 0xFF;
        state.StagedDisplay1482 = state.PrimaryDisplayLane1422 & 0xFF;
        state.StagedDisplay1483 = state.PrimaryDisplayLane1423 & 0xFF;
        state.StagedDisplay1484X = state.PrimaryDisplayLane1424X & 0xFFFF;
        state.StagedDisplay1486Y = state.PrimaryDisplayLane1426Y & 0xFFFF;
    }

    private static void CopySecondaryLaneToStagedDisplay(int seed, EffectVmControlState state)
    {
        state.StagedDisplay1480State20 = seed & 0xFF;
        state.StagedDisplay1481Pose = state.SecondaryDisplayLane1461Pose & 0xFF;
        state.StagedDisplay1482 = state.SecondaryDisplayLane1462 & 0xFF;
        state.StagedDisplay1483 = state.SecondaryDisplayLane1463 & 0xFF;
        state.StagedDisplay1484X = state.SecondaryDisplayLane1464X & 0xFFFF;
        state.StagedDisplay1486Y = state.SecondaryDisplayLane1466Y & 0xFFFF;
    }

    private static void FinalizeStagedDisplayCopy(EffectVmControlState state)
    {
        state.StagedDisplay1482 = (state.StagedDisplay1482 + 0x08) & 0xFF;

        var effectId = state.CurrentEffectIdB7 & 0xFF;
        if (effectId is 0x60 or 0x69)
        {
            state.StagedDisplay1483 = (state.StagedDisplay1483 + 1) & 0xFF;
        }

        AlignStagedDisplayFromCurrentActor(state);
        RefreshSecondaryPresentationLane(state);
    }

    private static void AlignStagedDisplayFromCurrentActor(EffectVmControlState state)
    {
        var actorX = state.CurrentActorPositionX24 & 0xFFFF;
        var actorY = state.CurrentActorPositionY26 & 0xFFFF;
        if ((state.CurrentActorPose21 & 0x7F) == 0x03)
        {
            state.StagedDisplay1484X = actorX;
            state.StagedDisplay1486Y = (actorY + 0x000C) & 0xFFFF;
            return;
        }

        var xOffset = (state.CurrentEffectIdB7 & 0xFF) == 0x60 ? -0x18 : 0x0C;
        state.StagedDisplay1484X = (actorX + xOffset) & 0xFFFF;
        state.StagedDisplay1486Y = actorY;
    }

    private static void RefreshSecondaryPresentationLane(EffectVmControlState state)
    {
        state.LastPresentationRefreshLane = 0x1460;
        state.PresentationDirtyCounter0715++;
    }

    private static EffectVmCommandExecutionResult CopyStrongestEligiblePlayerRecord(
        int commandCursor,
        int length,
        BattleState battleState,
        BattleActorRef activeActor)
    {
        var target = ResolveActor(battleState, activeActor);
        var copySource = BattleRecordFlags.SelectStrongestCopySource(battleState.PlayerRecords);
        if (copySource is null)
        {
            return EffectVmCommandExecutionResult.Advanced(commandCursor, commandCursor + length, length);
        }

        target.PreviousCardId = target.CardId;
        target.CardId = copySource.CardId;
        target.QueuedCardId = copySource.CardId;
        target.CurrentHp = copySource.CurrentHp;
        target.MaxHp = copySource.MaxHp;

        var selectedBattlePower = copySource.EffectiveBattlePower != 0
            ? copySource.EffectiveBattlePower
            : copySource.BaseBattlePower;
        var copiedBattlePower = ScaleOriginalBattlePowerToThreeQuarters(selectedBattlePower);
        target.BaseBattlePower = copiedBattlePower;
        target.EffectiveBattlePower = copiedBattlePower;
        target.ActorPoseState = (byte)(target.ActorPoseState | 0x80);
        target.Flags.Add(OriginalCopyTransformedFlag);

        return EffectVmCommandExecutionResult.Advanced(commandCursor, commandCursor + length, length);
    }

    private static EffectVmCommandExecutionResult StageBodySwitch(
        int commandCursor,
        int length,
        BattleState battleState,
        BattleActorRef activeActor,
        BattleActorRef opposingActor)
    {
        if (battleState.BodySwitchState != OriginalBodySwitchPendingState)
        {
            return EffectVmCommandExecutionResult.Advanced(commandCursor, commandCursor + length, length);
        }

        var (playerActor, opponentActor) = BodySwitchRecordFields.GetPlayerAndOpponent(activeActor, opposingActor);
        var activeRecord = ResolveActor(battleState, playerActor);
        var opposingRecord = ResolveActor(battleState, opponentActor);
        var activeSnapshot = BattleRecordSnapshot.FromRecord(activeRecord);
        var opposingSnapshot = BattleRecordSnapshot.FromRecord(opposingRecord);

        battleState.BodySwitchSourceSide = playerActor.Side;
        battleState.BodySwitchSourceIndex = playerActor.Index;
        battleState.BodySwitchTargetSide = opponentActor.Side;
        battleState.BodySwitchTargetIndex = opponentActor.Index;
        battleState.BodySwitchSourceSnapshot = activeSnapshot;
        battleState.BodySwitchTargetSnapshot = opposingSnapshot;

        BodySwitchRecordFields.Exchange(activeRecord, opposingRecord);

        activeRecord.CardId = OriginalCaptainGinyuActorId;
        activeRecord.FavoriteCardStyle = OriginalCaptainGinyuStyle;
        activeRecord.SlotFlags = (byte)(activeRecord.SlotFlags | 0x80);
        opposingRecord.SlotFlags = (byte)(opposingRecord.SlotFlags & 0x7F);
        activeRecord.Control = (byte)(activeRecord.Control | 0x70);
        activeRecord.CurrentHp = 10;

        ClearBodySwitchVolatileState(battleState);
        battleState.BodySwitchState = OriginalBodySwitchStagedState;
        return EffectVmCommandExecutionResult.Advanced(commandCursor, commandCursor + length, length);
    }

    private static BattleActorRef RequireOpposingActor(BattleActorRef? opposingActor)
    {
        return opposingActor ?? throw new ArgumentNullException(nameof(opposingActor), "Command $47 requires an opposing actor record.");
    }

    private static BattleRecord ResolveActor(BattleState state, BattleActorRef actor)
    {
        var records = actor.Side == BattleSide.Player ? state.PlayerRecords : state.OpponentRecords;
        if ((uint)actor.Index >= (uint)records.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(actor), actor.Index, $"No {actor.Side} battle record exists at index {actor.Index}.");
        }

        return records[actor.Index];
    }

    private static long ScaleOriginalBattlePowerToThreeQuarters(long battlePower)
    {
        var nonNegativeBattlePower = Math.Max(0, battlePower);
        var scaled = nonNegativeBattlePower - nonNegativeBattlePower / 4;
        return Math.Min(scaled, OriginalBattlePower24BitMax);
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
}
