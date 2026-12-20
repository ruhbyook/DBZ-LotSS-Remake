using DbzLotss.RemakeCore.Battle.Power;

namespace DbzLotss.RemakeCore.Content.Effects;

public static class EffectVmImpactCommandExecutor
{
    public static ReadOnlySpan<byte> Command2ADisplayTimerProfile => [
        0x06, 0x06, 0x06, 0x04, 0x06, 0x04, 0x06,
        0x04, 0x04, 0x06, 0x04,
        0x0C, 0x0C, 0x0C, 0x0C, 0x0C, 0x0C, 0x0C, 0x0C, 0x0C, 0x0C
    ];

    public static ReadOnlySpan<byte> ProtectedSoundEffectHelperIds => [
        0x03, 0x07, 0x0B, 0x0E, 0x10, 0x12, 0x1B, 0x2D, 0x2E, 0x31
    ];

    public static ReadOnlySpan<byte> AuxiliaryRequestIdsByActorState20 => [
        0x00, 0x02, 0x04, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF,
        0xFF, 0x05, 0x07, 0x08, 0x09, 0x0A, 0x0B, 0x0C,
        0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF,
        0x0E, 0x0F, 0x10, 0x11, 0x12, 0x13, 0x14, 0x15,
        0x16, 0x17, 0x18, 0x03, 0x19, 0x1A, 0x1B, 0x1C,
        0x1D, 0x1E, 0x1F, 0x20, 0x21, 0x22, 0x23, 0x24,
        0x25, 0x26, 0x27, 0x28, 0xFF, 0x29, 0x2A, 0x2B,
        0x2C, 0x00, 0x00, 0x01, 0x01, 0x02, 0x02, 0x06,
        0x07, 0x07, 0x05, 0x07, 0x08, 0x09, 0x0A, 0x08,
        0x09, 0x0A, 0x0C, 0x0D, 0xFF, 0xFF, 0x29, 0xFF,
        0x0C, 0x04, 0x04, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF,
        0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF,
        0x04, 0xFF, 0x00, 0x29, 0x2B, 0x02, 0x05, 0x18,
        0x2C, 0x01, 0x01, 0x01, 0x02, 0x02, 0x02, 0x02,
        0x03, 0x03, 0x03, 0x03, 0x03, 0x04, 0x04, 0x04,
        0x04, 0x04, 0x04, 0x05, 0x05, 0x05, 0x05, 0x05
    ];

    public static ReadOnlySpan<byte> Command1CGroupAEffectIds => [
        0x01, 0x04, 0x06, 0x0A, 0x0C, 0x0D, 0x0F, 0x14
    ];

    public static ReadOnlySpan<byte> Command1CGroupBEffectIds => [
        0x03, 0x08
    ];

    public static ReadOnlySpan<byte> Command1CGroupBRequestIdsByFlags01E7 => [
        0x83, 0x81, 0x80, 0x80, 0x84, 0x82, 0x80, 0x80
    ];

    public static ReadOnlySpan<byte> MarkerProfileFamiliesByTargetState34 => [
        0x07, 0x07, 0x07, 0x03, 0x03, 0x03, 0x07, 0x07,
        0x03, 0x02, 0x04, 0x04, 0x07, 0x04, 0x07, 0x07,
        0x07, 0x07, 0x05, 0x00, 0x00, 0x04, 0x02, 0x05,
        0x05, 0x01, 0x01, 0x06, 0x00, 0x00, 0x00, 0x00,
        0x00
    ];

    public static ReadOnlySpan<byte> MarkerProfileOffsetPairs => [
        0x10, 0x17, 0x11, 0x0E, 0x0F, 0x04, 0x17, 0x10, 0x18, 0x07,
        0x16, 0xFD, 0x14, 0x08, 0x15, 0xF9, 0x00, 0x24, 0x10, 0x00,
        0x0F, 0x18, 0x12, 0x0E, 0x0D, 0x06, 0x15, 0x15, 0x15, 0x0B,
        0x15, 0x01, 0x0F, 0x08, 0x11, 0xFA, 0x00, 0x24, 0x10, 0x00,
        0x0F, 0x1A, 0x12, 0x11, 0x10, 0x06, 0x14, 0x14, 0x17, 0x0C,
        0x14, 0x03, 0x10, 0x09, 0x10, 0xFC, 0x08, 0x1C, 0x0C, 0x00,
        0x0E, 0x0E, 0x12, 0x08, 0x0F, 0x02, 0x0E, 0x0E, 0x10, 0x06,
        0x0E, 0x00, 0x09, 0x07, 0x0C, 0xFC, 0x00, 0x14, 0x0A, 0x00,
        0x09, 0x0D, 0x0A, 0x08, 0x0B, 0x01, 0x0C, 0x0C, 0x0E, 0x04,
        0x0C, 0xFC, 0x08, 0x09, 0x09, 0xFE, 0x00, 0x18, 0x0C, 0x00,
        0x08, 0x11, 0x0B, 0x08, 0x08, 0xFC, 0x0F, 0x0C, 0x11, 0x04,
        0x0D, 0xFA, 0x0C, 0x08, 0x0A, 0xFC, 0x00, 0x18, 0x0A, 0x00,
        0x09, 0x12, 0x0C, 0x0C, 0x0C, 0x02, 0x0E, 0x0C, 0x10, 0x04,
        0x0D, 0xFE, 0x09, 0x07, 0x0A, 0xFC, 0x00, 0x18, 0x0A, 0x00,
        0x0E, 0x17, 0x11, 0x0C, 0x0F, 0x03, 0x10, 0x0C, 0x14, 0x03,
        0x0E, 0xFC, 0x09, 0x07, 0x0A, 0xFE, 0x00, 0x18, 0x0C, 0x00
    ];

    public static EffectVmCommandExecutionResult Execute(
        ReadOnlySpan<byte> stream,
        int commandCursor,
        EffectVmControlState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        var command = EffectCommandDecoder.Decode(stream, commandCursor);
        var length = command.EncodedLength
            ?? throw new NotSupportedException($"Effect command ${command.CommandId:X2} does not have a known impact-command width.");

        return command.CommandId switch
        {
            0x1B => PublishActorMappedAuxiliaryRequest(commandCursor, length, state),
            0x1C => RouteStrongResult(command, commandCursor, length, state),
            0x21 => SpawnHitMarker(commandCursor, length, state),
            0x22 => PublishMarkerProfile(command, commandCursor, length, state),
            0x23 => StartSharedObject(commandCursor, length, state),
            0x27 => InitializeImpactDisplay(command, commandCursor, length, state),
            0x28 => ConditionalSharedImpactStart(command, commandCursor, length, state),
            0x29 => ClearSharedImpact(commandCursor, length, state),
            0x2A => SeedDisplayTimers(commandCursor, length, state),
            0x34 => RecordImpactTier(command, commandCursor, length, state),
            0x35 => DispatchSoundEffectHelper(command, commandCursor, length, state),
            0x3E => RecordPowerStateTierAndStart(command, commandCursor, length, state),
            0x40 => StartSharedImpact(commandCursor, length, state),
            0x50 => RunStagedDisplayGate(commandCursor, length, state),
            0x51 => StageDisplayPosition(commandCursor, length, state),
            0x52 => RunMirroredStagedPositionUpdate(command, commandCursor, length, state),
            0x54 => SeedPairedStagedDisplayLanes(commandCursor, length, state),
            0x55 => RunStagedCopybackUpdate(command, commandCursor, length, state),
            0x56 => RunStagedDisplaySyncSlideWait(commandCursor, length, state),
            0x57 => RunStagedDisplaySlideGate(commandCursor, length, state),
            0x58 => InitializePrimaryStagedDisplayLanes(commandCursor, length, state),
            0x5A => RunMovementCoupledStagedPositionUpdate(command, commandCursor, length, state),
            0x5B => RunMovementCoupledStagedPositionUpdate(command, commandCursor, length, state),
            0x6A or 0x6B or 0x6C or 0x6D or 0x70 or 0x71 or 0x72 or 0x73 or 0x74 or 0x75 or 0x76 or 0x77 or 0x78 => EffectVmObjectSlotCommandExecutor.Execute(stream, commandCursor, state),
            0x6E => SaveImpactBackup(commandCursor, length, state),
            0x6F => RestoreImpactBackup(commandCursor, length, state),
            0x7A => RunStagedPulse(commandCursor, length, state),
            _ => throw new NotSupportedException($"Effect command ${command.CommandId:X2} is not a supported impact command.")
        };
    }

    public static void ClearSharedImpactRoots(EffectVmControlState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        state.SharedImpactObjectState1546 = 0;
        state.SideLaneGroupRoot1558 = 0;
        state.SideLaneGroupRoot1560 = 0;
        state.MirroredDisplayGroupRoot1568 = 0;
    }

    private static EffectVmCommandExecutionResult StartSharedObject(
        int commandCursor,
        int length,
        EffectVmControlState state)
    {
        state.SharedImpactObjectState1546 = 0x80;
        state.SharedImpactObjectPhase1547 = 0;
        state.LastPresentationHelperId = (state.State01E7 & 0x04) == 0 ? 0x1F : 0x20;
        state.SoundEffectDispatcher?.Invoke(state.LastPresentationHelperId);
        return EffectVmCommandExecutionResult.Advanced(commandCursor, commandCursor + length, length);
    }

    private static EffectVmCommandExecutionResult InitializeImpactDisplay(
        EffectCommandDecodeResult command,
        int commandCursor,
        int length,
        EffectVmControlState state)
    {
        DecodeLane(command.OperandBytes[1], state);
        state.ImpactTier1540 = AdjustTierForBattleState(NormalizeImpactTier(command.OperandBytes[0], state), state);
        PublishImpactDisplay(state);
        state.PresentationMarker14FE = 0;
        return EffectVmCommandExecutionResult.Returned(commandCursor, commandCursor + length, length);
    }

    private static EffectVmCommandExecutionResult ClearSharedImpact(
        int commandCursor,
        int length,
        EffectVmControlState state)
    {
        state.EffectPhaseB0 &= 0xFD;
        ClearSharedImpactRoots(state);
        return EffectVmCommandExecutionResult.Advanced(commandCursor, commandCursor + length, length);
    }

    private static EffectVmCommandExecutionResult StartSharedImpact(
        int commandCursor,
        int length,
        EffectVmControlState state)
    {
        state.SharedImpactObjectState1546 = 0x80;
        state.SharedImpactObjectSubstate1548 = 0;
        return EffectVmCommandExecutionResult.Advanced(commandCursor, commandCursor + length, length, continuesSameTick: false);
    }

    private static EffectVmCommandExecutionResult PublishActorMappedAuxiliaryRequest(
        int commandCursor,
        int length,
        EffectVmControlState state)
    {
        var requestTable = AuxiliaryRequestIdsByActorState20;
        var requestId = requestTable[state.AuxiliaryRequestActorState20 & 0x7F];
        if (requestId != 0xFF)
        {
            state.AuxiliaryRequestId121B = requestId;
            state.AuxiliaryRequestClass121C = 0x82;
            state.AuxiliaryRequestCompanion121E = 0x04;
            state.AuxiliaryRequestBankContext24 = 0x8C;
        }

        state.AuxiliaryRequestStage15E8 = 0x02;
        return EffectVmCommandExecutionResult.Advanced(commandCursor, commandCursor + length, length, continuesSameTick: false);
    }

    private static EffectVmCommandExecutionResult RouteStrongResult(
        EffectCommandDecodeResult command,
        int commandCursor,
        int length,
        EffectVmControlState state)
    {
        var operandLow = command.OperandBytes[0] & 0xFF;
        if ((state.StrongResultRank14CD & 0xFF) != 0x04)
        {
            return EffectVmCommandExecutionResult.Advanced(commandCursor, commandCursor + length, length);
        }

        if ((state.State01E7 & 0x80) != 0)
        {
            ResetStrongResultPhases(state);
            return ResetOrSkipStrongResultStream(commandCursor, length, operandLow, state);
        }

        var effectId = state.CurrentEffectIdB7 & 0xFF;
        if (Command1CGroupAEffectIds.Contains((byte)effectId))
        {
            state.AuxiliaryRequestId121B = (state.State01E7 & 0x01) != 0 ? 0x85 : 0x86;
            PublishAuxiliaryRequestTail(0x04, state);
        }
        else if (Command1CGroupBEffectIds.Contains((byte)effectId))
        {
            state.AuxiliaryRequestId121B = Command1CGroupBRequestIdsByFlags01E7[state.State01E7 & 0x07];
            PublishAuxiliaryRequestTail((state.StrongResultSelector2F & 0x01) + 0x05, state);
        }
        else
        {
            return EffectVmCommandExecutionResult.Advanced(commandCursor, commandCursor + length, length);
        }

        state.AuxiliaryRequestStage15E8 = 0x02;
        ResetStrongResultPhases(state);
        return ResetOrSkipStrongResultStream(commandCursor, length, operandLow, state);
    }

    private static void PublishAuxiliaryRequestTail(int requestClass, EffectVmControlState state)
    {
        state.AuxiliaryRequestClass121C = requestClass & 0xFF;
        state.AuxiliaryRequestStage15E8 = 0x01;
        state.AuxiliaryRequestCompanion121E = 0x04;
        state.AuxiliaryRequestBankContext24 = 0x8C;
    }

    private static void ResetStrongResultPhases(EffectVmControlState state)
    {
        state.StrongResultPhase1425 = 0x02;
        state.StrongResultPhase1465 = 0x02;
    }

    private static EffectVmCommandExecutionResult ResetOrSkipStrongResultStream(
        int commandCursor,
        int length,
        int operandLow,
        EffectVmControlState state)
    {
        if (operandLow < 0x02)
        {
            state.CurrentActorStreamSubstate33 = operandLow + 0x02;
            state.CurrentActorStreamCursor3536 = 0;
            state.ActorCommandTimer2B = 0;
            return EffectVmCommandExecutionResult.StreamHandoff(commandCursor, 0, length);
        }

        return EffectVmCommandExecutionResult.Advanced(commandCursor, commandCursor + operandLow, length, continuesSameTick: false);
    }

    private static EffectVmCommandExecutionResult SpawnHitMarker(
        int commandCursor,
        int length,
        EffectVmControlState state)
    {
        var actorX = state.CurrentActorPositionX24 & 0xFFFF;
        var actorY = state.CurrentActorPositionY26 & 0xFFFF;
        state.HitMarkerType1552 = 0x82;
        state.HitMarkerY1556 = (actorY - 0x20) & 0xFFFF;
        state.HitMarkerX1554 = (state.CurrentActorFlags32 & 0x40) == 0
            ? (actorX + 0x10) & 0xFFFF
            : (actorX - 0x10) & 0xFFFF;
        state.HitMarkerTimer1553 = 0x10;
        return EffectVmCommandExecutionResult.Advanced(commandCursor, commandCursor + length, length);
    }

    private static EffectVmCommandExecutionResult PublishMarkerProfile(
        EffectCommandDecodeResult command,
        int commandCursor,
        int length,
        EffectVmControlState state)
    {
        var profileId = command.OperandBytes[0] & 0xFF;
        var column = (profileId - 1) * 2;
        if (column < 0 || column + 1 >= 20)
        {
            return EffectVmCommandExecutionResult.Advanced(commandCursor, commandCursor + length, length);
        }

        var useSlot1400 = (state.PresentationSide14C2 & 1) != 0;
        var targetX = useSlot1400 ? state.MarkerProfileSlot1400X24 : state.MarkerProfileSlot1440X24;
        var targetY = useSlot1400 ? state.MarkerProfileSlot1400Y26 : state.MarkerProfileSlot1440Y26;
        var targetState34 = (useSlot1400 ? state.MarkerProfileSlot1400State34 : state.MarkerProfileSlot1440State34) & 0xFF;
        var familyTable = MarkerProfileFamiliesByTargetState34;
        if (targetState34 >= familyTable.Length)
        {
            return EffectVmCommandExecutionResult.Advanced(commandCursor, commandCursor + length, length);
        }

        var family = familyTable[targetState34];
        var pairIndex = family * 20 + column;
        var offsetPairs = MarkerProfileOffsetPairs;
        var xOffset = offsetPairs[pairIndex];
        var yOffset = offsetPairs[pairIndex + 1];
        var markerX = (useSlot1400
            ? (targetX & 0xFFFF) + xOffset
            : (targetX & 0xFFFF) - xOffset) & 0xFFFF;

        // DF60 stores the low Y byte before testing X; clipping retains the old high byte.
        state.HitMarkerY1556 = (state.HitMarkerY1556 & 0xFF00) | (((targetY & 0xFF) - yOffset) & 0xFF);
        // 05:DF60 calls 95F6 even when horizontal clipping skips the other marker stores.
        var pose = state.SelectedActorPose21 & 0x7F;
        var sound = pose is 6 or 7 or 15 ? 0x1C : pose is 12 or 13 or 16 ? 0x1D : 0x1C + (state.FramePhase4F & 1);
        state.SoundEffectDispatcher?.Invoke(sound);
        if (markerX >= 0x0100)
        {
            return EffectVmCommandExecutionResult.Advanced(commandCursor, commandCursor + length, length);
        }

        state.HitMarkerType1552 = 0x80;
        state.HitMarkerTimer1553 = 0x08;
        state.HitMarkerX1554 = markerX & 0xFF;
        state.HitMarkerCompanion1555 = 0;
        state.HitMarkerCompanion1557 = 0;
        return EffectVmCommandExecutionResult.Advanced(commandCursor, commandCursor + length, length);
    }

    private static EffectVmCommandExecutionResult SeedDisplayTimers(
        int commandCursor,
        int length,
        EffectVmControlState state)
    {
        var profile = Command2ADisplayTimerProfile;
        for (var index = 0; index < profile.Length; index++)
        {
            state.DisplayTimerRecordTimers1571[index] = profile[index];
        }

        return EffectVmCommandExecutionResult.Advanced(commandCursor, commandCursor + length, length);
    }

    private static EffectVmCommandExecutionResult DispatchSoundEffectHelper(
        EffectCommandDecodeResult command,
        int commandCursor,
        int length,
        EffectVmControlState state)
    {
        var helperId = command.OperandBytes[0] & 0xFF;
        if (helperId == 0xFF)
        {
            var latchedHelperId = state.SoundEffectHelperLatch15DA & 0xFF;
            if (IsProtectedSoundEffectHelperId(latchedHelperId))
            {
                DispatchSoundEffectHelper(latchedHelperId | 0x80, state);
            }

            return EffectVmCommandExecutionResult.Advanced(commandCursor, commandCursor + length, length);
        }

        if (helperId < 0x80 && IsProtectedSoundEffectHelperId(helperId))
        {
            state.SoundEffectHelperLatch15DA = helperId;
        }

        DispatchSoundEffectHelper(helperId, state);
        return EffectVmCommandExecutionResult.Advanced(commandCursor, commandCursor + length, length);
    }

    public static bool IsProtectedSoundEffectHelperId(int helperId)
    {
        return ProtectedSoundEffectHelperIds.Contains((byte)(helperId & 0xFF));
    }

    private static void DispatchSoundEffectHelper(int helperId, EffectVmControlState state)
    {
        state.LastSoundEffectHelperId = helperId & 0xFF;
        state.SoundEffectHelperDispatchCount++;
        state.SoundEffectDispatcher?.Invoke(helperId & 0xFF);
    }

    private static EffectVmCommandExecutionResult RecordImpactTier(
        EffectCommandDecodeResult command,
        int commandCursor,
        int length,
        EffectVmControlState state)
    {
        DecodeLane(command.OperandBytes[1], state);
        state.ImpactTier1540 = AdjustTierForBattleState(NormalizeImpactTier(command.OperandBytes[0], state), state);
        // 05:DB99 calls F85E to reset the selected impact lane, but keeps
        // the camera request that an earlier command in this tick issued.
        ResetImpactMotionState(state, clearCamera: false);
        RecordCurrentTier(state);
        return EffectVmCommandExecutionResult.Advanced(commandCursor, commandCursor + length, length);
    }

    private static EffectVmCommandExecutionResult ConditionalSharedImpactStart(
        EffectCommandDecodeResult command,
        int commandCursor,
        int length,
        EffectVmControlState state)
    {
        var requestedTier = command.OperandBytes[0] & 0xFF;
        if (requestedTier == 0x96)
        {
            state.SideLaneDisplayLatch1551 = 0x80;
            // 05:DC57 calls DBFA, past DBF3's write to $1541.
            // The secondary display starts without replacing the impact lane.
            DecodeLaneSideSetup(0x91, state);
            return EffectVmCommandExecutionResult.Returned(commandCursor, commandCursor + length, length);
        }

        var normalizedTier = NormalizeImpactTier(requestedTier, state);
        if (normalizedTier == (state.ImpactTier1540 & 0xFF) &&
            (normalizedTier != 5 || Tier5BattlePowerGuardPasses(state)))
        {
            state.SharedImpactObjectState1546 = 0x80;
            state.SharedImpactObjectSubstate1548 = 0;
        }

        return EffectVmCommandExecutionResult.Returned(commandCursor, commandCursor + length, length);
    }

    private static EffectVmCommandExecutionResult RecordPowerStateTierAndStart(
        EffectCommandDecodeResult command,
        int commandCursor,
        int length,
        EffectVmControlState state)
    {
        DecodeLane(0x02, state);

        var tier = command.OperandBytes[0] & 0xFF;
        var powerState = state.PowerState01EF & 0xFF;
        if (powerState >= 0x04)
        {
            tier++;
        }

        if (powerState >= 0x0A)
        {
            tier++;
        }

        if (powerState >= 0x10)
        {
            tier++;
        }

        state.ImpactTier1540 = tier & 0xFF;
        // 05:D306 resets the selected lane through F85E, retaining an
        // earlier camera request just as command34 does.
        ResetImpactMotionState(state, clearCamera: false);
        RecordCurrentTier(state);

        if ((state.ImpactTier1540 & 0xFF) != 5 || Tier5BattlePowerGuardPasses(state))
        {
            state.SharedImpactObjectState1546 = 0x80;
            state.SharedImpactObjectSubstate1548 = 0;
        }

        return EffectVmCommandExecutionResult.Returned(commandCursor, commandCursor + length, length);
    }

    private static EffectVmCommandExecutionResult StageDisplayPosition(
        int commandCursor,
        int length,
        EffectVmControlState state)
    {
        state.StagedDisplay1484X = state.CurrentActorPositionX24 & 0xFFFF;
        state.StagedDisplay1486Y = (state.CurrentActorPositionY26 - 0x40) & 0xFFFF;
        state.StagedDisplay1481Pose = 0x85;
        state.StagedDisplay14A0State20 = 0x80;
        return EffectVmCommandExecutionResult.Advanced(commandCursor, commandCursor + length, length);
    }

    private static EffectVmCommandExecutionResult RunStagedDisplayGate(
        int commandCursor,
        int length,
        EffectVmControlState state)
    {
        if ((state.StagedDisplay1480State20 & 0x80) != 0)
        {
            CopyCurrentActorToStagedLanes(state);
            var activePose = (state.CurrentActorPose21 | 0x80) & 0xFF;
            state.StagedDisplay1481Pose = activePose;
            state.StagedDisplay14A1Pose = activePose;
            state.StagedDisplay1484X = 0x007E;
            state.StagedDisplay14A4X = 0x0082;
            state.StagedDisplay1486Y = 0x005F;
            state.StagedDisplay14A6Y = 0x005F;
            return EffectVmCommandExecutionResult.Waiting(commandCursor, length);
        }

        if ((state.StagedDisplay1484X & 0xFFFF) != 0x0050)
        {
            state.StagedDisplay1484X = (state.StagedDisplay1484X - 2) & 0xFFFF;
            state.StagedDisplay14A4X = (state.StagedDisplay14A4X + 2) & 0xFFFF;
            return EffectVmCommandExecutionResult.Waiting(commandCursor, length);
        }

        state.CurrentActorMarker29 = 0x8F;
        state.StagedDisplay1489Marker = 0x8F;
        state.StagedDisplay14A9Marker = 0x8F;
        return EffectVmCommandExecutionResult.Advanced(commandCursor, commandCursor + length, length);
    }

    private static EffectVmCommandExecutionResult SeedPairedStagedDisplayLanes(
        int commandCursor,
        int length,
        EffectVmControlState state)
    {
        state.StagedDisplay14A0State20 = state.StagedDisplay1480State20 & 0xFF;
        state.StagedDisplay14A1Pose = state.StagedDisplay1481Pose & 0xFF;
        state.StagedDisplay14A2 = state.StagedDisplay1482 & 0xFF;
        state.StagedDisplay14A3 = state.StagedDisplay1483 & 0xFF;
        state.StagedDisplay14A4X = state.StagedDisplay1484X & 0xFFFF;
        state.StagedDisplay14A6Y = state.StagedDisplay1486Y & 0xFFFF;
        state.StagedDisplay14A9Marker = state.StagedDisplay1489Marker & 0xFF;

        state.StagedDisplay1481Pose = 0x80;
        state.StagedDisplay14A1Pose = 0x80;
        state.StagedDisplay1484X = 0x0080;
        state.StagedDisplay14A4X = 0x0080;
        state.StagedDisplay1486Y = 0x0028;
        state.StagedDisplay14A6Y = 0x0090;
        return EffectVmCommandExecutionResult.Advanced(commandCursor, commandCursor + length, length);
    }

    private static EffectVmCommandExecutionResult RunMirroredStagedPositionUpdate(
        EffectCommandDecodeResult command,
        int commandCursor,
        int length,
        EffectVmControlState state)
    {
        if (RunStagedMovementGate(command, state, applyFixedYPreStep: true))
        {
            return EffectVmCommandExecutionResult.Advanced(commandCursor, commandCursor + length, length);
        }

        state.StagedDisplay1484X = state.CurrentActorPositionX24 & 0xFFFF;
        state.StagedDisplay1486Y = (0x00BE - state.CurrentActorPositionY26) & 0xFFFF;
        return EffectVmCommandExecutionResult.Waiting(commandCursor, length);
    }

    private static EffectVmCommandExecutionResult RunStagedCopybackUpdate(
        EffectCommandDecodeResult command,
        int commandCursor,
        int length,
        EffectVmControlState state)
    {
        state.CurrentActorPositionY26 = state.StagedDisplay1486Y & 0xFFFF;
        if (RunStagedMovementGate(command, state, EffectVmActorMovementDirection.MirroredFlags, applyFixedYPreStep: true))
        {
            return EffectVmCommandExecutionResult.Advanced(commandCursor, commandCursor + length, length);
        }

        state.StagedDisplay1484X = state.CurrentActorPositionX24 & 0xFFFF;
        state.StagedDisplay1486Y = state.CurrentActorPositionY26 & 0xFFFF;
        state.CurrentActorPositionY26 = (0x00BE - state.CurrentActorPositionY26) & 0xFFFF;
        return EffectVmCommandExecutionResult.Waiting(commandCursor, length);
    }

    private static EffectVmCommandExecutionResult RunMovementCoupledStagedPositionUpdate(
        EffectCommandDecodeResult command,
        int commandCursor,
        int length,
        EffectVmControlState state)
    {
        var direction = (command.CommandId & 0xFF) == 0x5B
            ? EffectVmActorMovementDirection.MirroredFlags
            : EffectVmActorMovementDirection.CurrentFlags;
        var completed = RunStagedMovementGate(command, state, direction);
        // D743/D6E2 jumps to DD51 on completion. Its RTS returns to CF63/CF68,
        // so the staged position refresh also runs on the completing tick.
        if ((state.PresentationCounter14E8 & 0xFF) == 0x02)
        {
            UpdateStagedPositionFromCurrentActor(state);
        }

        return completed
            ? EffectVmCommandExecutionResult.Advanced(commandCursor, commandCursor + length,
                length, continuesSameTick: false)
            : EffectVmCommandExecutionResult.Waiting(commandCursor, length);
    }

    private static bool RunStagedMovementGate(
        EffectCommandDecodeResult command,
        EffectVmControlState state,
        EffectVmActorMovementDirection direction = EffectVmActorMovementDirection.CurrentFlags,
        bool applyFixedYPreStep = false)
    {
        return EffectVmActorMovement.RunTimedVectorGate(
            command.OperandBytes[0],
            command.OperandBytes[1],
            state,
            direction,
            applyFixedYPreStep);
    }

    private static void UpdateStagedPositionFromCurrentActor(EffectVmControlState state)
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

    private static EffectVmCommandExecutionResult RunStagedDisplaySlideGate(
        int commandCursor,
        int length,
        EffectVmControlState state)
    {
        var primaryLaneY = state.PrimaryDisplayLane1426Y & 0xFFFF;
        state.StagedDisplay1486Y = primaryLaneY;
        state.StagedDisplay14A6Y = primaryLaneY;
        state.StagedDisplay1484X = (state.StagedDisplay1484X - 2) & 0xFFFF;
        state.StagedDisplay14A4X = (state.StagedDisplay14A4X + 2) & 0xFFFF;

        return (state.StagedDisplay14A4X & 0xFFFF) < 0x00C8
            ? EffectVmCommandExecutionResult.Waiting(commandCursor, length)
            : EffectVmCommandExecutionResult.Advanced(commandCursor, commandCursor + length, length);
    }

    private static EffectVmCommandExecutionResult RunStagedDisplaySyncSlideWait(
        int commandCursor,
        int length,
        EffectVmControlState state)
    {
        if ((state.CurrentActorState20 & 0xFF) != (state.StagedDisplay14A0State20 & 0xFF))
        {
            CopyCurrentActorToPrimaryAndStagedLanes(state);
            state.StagedDisplay1481Pose = 0;
            state.StagedDisplay14A1Pose = 0;
            state.StagedDisplay1486Y = 0x0100;
            state.StagedDisplay14A6Y = 0x0100;
            return EffectVmCommandExecutionResult.Waiting(commandCursor, length);
        }

        state.PrimaryDisplayLane1424X = (state.PrimaryDisplayLane1424X - 2) & 0xFFFF;
        state.SecondaryDisplayLane1464X = (state.SecondaryDisplayLane1464X + 2) & 0xFFFF;

        if ((state.SecondaryDisplayLane1464X & 0xFFFF) < 0x0098)
        {
            CopyPrimaryLaneToStaged1480Through25(state);
            state.StagedDisplay1481Pose = (state.PrimaryDisplayLane1421Pose | 0x80) & 0xFF;
            return EffectVmCommandExecutionResult.Waiting(commandCursor, length);
        }

        CopySecondaryLaneToStaged14A0Through25(state);
        state.StagedDisplay14A1Pose = (state.SecondaryDisplayLane1461Pose | 0x80) & 0xFF;
        return EffectVmCommandExecutionResult.Advanced(commandCursor, commandCursor + length, length);
    }

    private static EffectVmCommandExecutionResult InitializePrimaryStagedDisplayLanes(
        int commandCursor,
        int length,
        EffectVmControlState state)
    {
        state.PrimaryDisplayLane1420State20 = (state.CurrentEffectIdB7 & 0xFF) == 0x44
            ? state.PrimaryLaneInitEffect44Override14D5 & 0xFF
            : state.PrimaryLaneInitState1401 & 0xFF;
        // 05:B0D3/B102 use 16-bit STX, including the OBJ tile-bank byte.
        state.PrimaryDisplayLane1422 = 0x02;
        state.PrimaryDisplayLane1423 = 0;
        state.PrimaryDisplayLane1432 = 0x0002;
        state.PrimaryDisplayLane1424X = 0x0040;

        state.SecondaryDisplayLane1460State20 = state.SecondaryLaneInitState1441 & 0xFF;
        state.SecondaryDisplayLane1462 = 0x45;
        state.SecondaryDisplayLane1463 = 1;
        state.SecondaryDisplayLane1472 = 0x45;
        state.SecondaryDisplayLane1464X = 0x00C0;

        state.StagedDisplay1480State20 = 0x80;
        state.StagedDisplay14A0State20 = 0x80;
        return EffectVmCommandExecutionResult.Advanced(commandCursor, commandCursor + length, length);
    }

    private static void CopyCurrentActorToStagedLanes(EffectVmControlState state)
    {
        state.StagedDisplay1480State20 = state.CurrentActorState20 & 0xFF;
        state.StagedDisplay1482 = state.CurrentActorByte22 & 0xFF;
        state.StagedDisplay1483 = state.CurrentActorByte23 & 0xFF;
        state.StagedDisplay1484X = state.CurrentActorPositionX24 & 0xFFFF;
        state.StagedDisplay1486Y = state.CurrentActorPositionY26 & 0xFFFF;

        state.StagedDisplay14A0State20 = state.CurrentActorState20 & 0xFF;
        state.StagedDisplay14A2 = state.CurrentActorByte22 & 0xFF;
        state.StagedDisplay14A3 = state.CurrentActorByte23 & 0xFF;
        state.StagedDisplay14A4X = state.CurrentActorPositionX24 & 0xFFFF;
        state.StagedDisplay14A6Y = state.CurrentActorPositionY26 & 0xFFFF;
    }

    private static void CopyCurrentActorToPrimaryAndStagedLanes(EffectVmControlState state)
    {
        state.PrimaryDisplayLane1420State20 = state.CurrentActorState20 & 0xFF;
        state.PrimaryDisplayLane1421Pose = state.CurrentActorPose21 & 0xFF;
        state.PrimaryDisplayLane1422 = state.CurrentActorByte22 & 0xFF;
        state.PrimaryDisplayLane1423 = state.CurrentActorByte23 & 0xFF;
        state.PrimaryDisplayLane1424X = state.CurrentActorPositionX24 & 0xFFFF;
        state.PrimaryDisplayLane1426Y = state.CurrentActorPositionY26 & 0xFFFF;

        state.SecondaryDisplayLane1460State20 = state.CurrentActorState20 & 0xFF;
        state.SecondaryDisplayLane1461Pose = state.CurrentActorPose21 & 0xFF;
        state.SecondaryDisplayLane1462 = state.CurrentActorByte22 & 0xFF;
        state.SecondaryDisplayLane1463 = state.CurrentActorByte23 & 0xFF;
        state.SecondaryDisplayLane1464X = state.CurrentActorPositionX24 & 0xFFFF;
        state.SecondaryDisplayLane1466Y = state.CurrentActorPositionY26 & 0xFFFF;

        CopyCurrentActorToStagedLanes(state);
    }

    private static void CopyPrimaryLaneToStaged1480Through25(EffectVmControlState state)
    {
        state.StagedDisplay1480State20 = state.PrimaryDisplayLane1420State20 & 0xFF;
        state.StagedDisplay1481Pose = state.PrimaryDisplayLane1421Pose & 0xFF;
        state.StagedDisplay1482 = state.PrimaryDisplayLane1422 & 0xFF;
        state.StagedDisplay1483 = state.PrimaryDisplayLane1423 & 0xFF;
        state.StagedDisplay1484X = state.PrimaryDisplayLane1424X & 0xFFFF;
    }

    private static void CopySecondaryLaneToStaged14A0Through25(EffectVmControlState state)
    {
        state.StagedDisplay14A0State20 = state.SecondaryDisplayLane1460State20 & 0xFF;
        state.StagedDisplay14A1Pose = state.SecondaryDisplayLane1461Pose & 0xFF;
        state.StagedDisplay14A2 = state.SecondaryDisplayLane1462 & 0xFF;
        state.StagedDisplay14A3 = state.SecondaryDisplayLane1463 & 0xFF;
        state.StagedDisplay14A4X = state.SecondaryDisplayLane1464X & 0xFFFF;
    }

    private static EffectVmCommandExecutionResult SaveImpactBackup(
        int commandCursor,
        int length,
        EffectVmControlState state)
    {
        state.ImpactBackupTier1542 = state.ImpactTier1540 & 0xFF;
        state.ImpactBackupLane1543 = state.ImpactLane1541 & 0xFF;
        state.ImpactBackupSharedObject1544 = state.SharedImpactObjectState1546 & 0xFF;
        state.ImpactBackupLastTier1502_1545 = state.LastImpactTier1502 & 0xFF;
        return EffectVmCommandExecutionResult.Advanced(commandCursor, commandCursor + length, length);
    }

    private static EffectVmCommandExecutionResult RestoreImpactBackup(
        int commandCursor,
        int length,
        EffectVmControlState state)
    {
        state.ImpactTier1540 = state.ImpactBackupTier1542 & 0xFF;
        state.ImpactLane1541 = state.ImpactBackupLane1543 & 0xFF;
        state.SharedImpactObjectState1546 = state.ImpactBackupSharedObject1544 & 0xFF;
        state.LastImpactTier1502 = state.ImpactBackupLastTier1502_1545 & 0xFF;
        return EffectVmCommandExecutionResult.Advanced(commandCursor, commandCursor + length, length);
    }

    private static EffectVmCommandExecutionResult RunStagedPulse(
        int commandCursor,
        int length,
        EffectVmControlState state)
    {
        state.StagedPulseMarker153B = 0x82;

        if (((state.StagedPulseGate47 | state.StagedPulseGate48) & 0xC0) != 0)
        {
            state.StagedPulseThresholdCounter14CC = (state.StagedPulseThresholdCounter14CC + 1) & 0xFF;
            var tierIndex = state.StagedPulseThresholdCounter14CC switch
            {
                9 => 0,
                21 => 1,
                35 => 2,
                49 => 3,
                _ => -1
            };

            if (tierIndex >= 0)
            {
                state.ImpactTier1540 = 0x28 + tierIndex;
                ResetImpactMotionState(state);
                RecordCurrentTier(state);
                state.SharedImpactObjectState1546 = 0x80;
                state.SharedImpactObjectSubstate1548 = 0;
                state.DisplayTimerRoot1570 = 0;
            }
        }

        state.StagedPulseWaitCounter14CDCE = (state.StagedPulseWaitCounter14CDCE + 1) & 0xFFFF;
        if (state.StagedPulseWaitCounter14CDCE < 0x012C)
        {
            return EffectVmCommandExecutionResult.Waiting(commandCursor, length);
        }

        state.StagedPulseMarker153B = 0x80;
        state.ActorCommandTimer2B = 0;
        return EffectVmCommandExecutionResult.Advanced(commandCursor, commandCursor + length, length);
    }

    private static void DecodeLane(int operandHigh, EffectVmControlState state)
    {
        var high = operandHigh & 0xFF;
        state.ImpactLane1541 = high & 0x7F;
        DecodeLaneSideSetup(high, state);
    }

    private static void DecodeLaneSideSetup(int operandHigh, EffectVmControlState state)
    {
        var high = operandHigh & 0xFF;
        if ((high & 0x10) == 0)
        {
            return;
        }

        var side = state.PresentationSide14C2 & 1;
        if ((high & 1) != 0)
        {
            side ^= 1;
        }

        state.SideLaneSetupGroupOffset = (high & 0x80) != 0 ? 8 : 0;
        state.SideLaneSetupFlags155E = side;
        state.SideLaneSetupDelay1559 = 0;
        state.SideLaneSetupSubstate155F = 0;
    }

    private static int NormalizeImpactTier(int lowByte, EffectVmControlState state)
    {
        var low = lowByte & 0xFF;
        if (low >= 0xF0)
        {
            return ((low & 0x0F) + 7) & 0xFF;
        }

        if (low >= 0xE0)
        {
            var actorId = (byte)(state.ImpactProfileActorId20 & 0x7F);
            var actorClass = CardBattlePower.GetOriginalCardClass(actorId);
            // 05:DE3D retains the normalized actor class for the profile search.
            state.Memory?.WriteByte(3, actorClass);
            var resolved = ImpactActorProfileTierTable.Resolve(
                (byte)(low & 0x0F),
                actorClass,
                out var forcesLane10);
            if (forcesLane10)
            {
                // 05:DE55..DE62 retains tier20/forced operand10 in DP04/05,
                // then calls DBF3: its bank flag/delay/substate are required too.
                state.Memory?.WriteWord(4, 0x1020);
                DecodeLane(0x10, state);
            }

            return resolved;
        }

        if ((low == 0x91 || low == 0x92) && (state.CurrentActorId01 & 0xFF) == 0x10)
        {
            return (low + 1) & 0xFF;
        }

        return low;
    }

    private static int AdjustTierForBattleState(int tier, EffectVmControlState state)
    {
        var adjusted = tier & 0xFF;
        if (adjusted == 0 && (state.State01E7 & 0x80) == 0)
        {
            return 1;
        }

        if (adjusted == 2 && (state.State01E7 & 0x04) == 0)
        {
            return 3;
        }

        return adjusted;
    }

    private static void ResetImpactMotionState(EffectVmControlState state, bool clearCamera = true)
    {
        if (clearCamera) state.CameraMotionFlags14FF = 0;
        state.SharedImpactObjectState1546 = 0;

        switch (state.ImpactLane1541 & 0xFF)
        {
            case 2:
                state.MotionAccumulator17DB = 0;
                state.ImpactSweep17DD = 0;
                break;
            case 3:
                state.SecondaryMotion17DF = 0;
                state.DirectVertical17E1 = 0;
                break;
            default:
                state.DepthMotion17E3 = 0;
                state.RangeValue17E5 = 0;
                break;
        }
    }

    private static void PublishImpactDisplay(EffectVmControlState state)
    {
        if (state.Memory is not null)
        {
            state.ImpactGraphicsLoader?.Invoke((byte)state.ImpactTier1540);
            state.ImpactGraphicsLength89 = state.ImpactGraphicsSizeLookup?.Invoke((byte)state.ImpactTier1540)
                ?? throw new NotSupportedException("Original graphics transfer requires the ROM impact resource table.");
            state.ImpactGraphicsLoadCount++;
            EffectVmVideoCommandExecutor.PrepareTransfer(state);
        }
        state.ImpactDisplayInitialized0800 = 1;
        state.ImpactDisplayTier0800 = state.ImpactTier1540 & 0xFF;
        state.ImpactDisplayLane0801 = state.ImpactLane1541 & 0xFF;
        RecordCurrentTier(state);
    }

    internal static void RecordCurrentTier(EffectVmControlState state)
    {
        var lane = state.ImpactLane1541 & 255;
        var index = lane is >= 1 and <= 4 ? lane - 1 : 0;
        var tier = state.ImpactTier1540 & 0xFF;
        switch (index)
        {
            case 0:
                state.LastImpactTier1502 = tier;
                break;
            case 1:
                state.LastImpactTier1503 = tier;
                break;
            case 2:
                state.LastImpactTier1504 = tier;
                break;
            default:
                state.LastImpactTier1505 = tier;
                break;
        }
    }

    private static bool Tier5BattlePowerGuardPasses(EffectVmControlState state)
    {
        return state.ActiveBattlePowerForTierGuard >= 10000 &&
            state.OpposingBattlePowerForTierGuard >= 10000;
    }
}
