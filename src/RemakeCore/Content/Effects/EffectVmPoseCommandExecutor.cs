namespace DbzLotss.RemakeCore.Content.Effects;

public static class EffectVmPoseCommandExecutor
{
    public static void ExecuteOrientationTick(EffectVmControlState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        var mode = state.CurrentActorOrientation31 & 255;
        if (mode == 0) return;
        mode = (mode + 1) & 255;
        if (mode == 0) mode = 0x80;
        state.CurrentActorOrientation31 = mode;
        var phase = (mode >> 1) & 3;
        SetOrientation(state, phase is 1 or 2 ? 0xC0 : 0, sideBaseline: true);
        SetPose(state, (byte)((phase & 1) == 0 ? 4 : 3));
    }

    public static EffectVmCommandExecutionResult Execute(ReadOnlySpan<byte> stream, int cursor, EffectVmControlState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        var command = EffectCommandDecoder.Decode(stream, cursor);
        if (command.Category != EffectCommandCategory.Pose)
            throw new NotSupportedException($"Effect command ${command.CommandId:X2} is not a pose/state command.");
        var length = command.EncodedLength ?? throw new NotSupportedException("Unknown pose-command width.");
        var operand = command.OperandBytes.Count == 0 ? (byte)0 : command.OperandBytes[0];
        switch (command.CommandId)
        {
            case 0x03: SetPose(state, operand); break;
            case 0x04:
                state.CurrentActorAction2C = operand | 0x80;
                state.CurrentActorActionDelay2D = 0;
                state.ActorState30 = 0;
                if ((state.CurrentEffectIdB7 & 255) is 0x2F or 0x43)
                {
                    state.StagedDisplayAction148C = 0x83;
                    state.StagedDisplayActionDelay148D = 0;
                    state.StagedDisplayActionCursor1490 = 0;
                }
                return EffectVmCommandExecutionResult.Returned(cursor, cursor + length, length);
            case 0x10: state.CurrentActorMarker29 = operand; break;
            case 0x1A:
                SetOrientation(state, (operand & 15) == 15 ? operand & 0xF0 : operand, (operand & 15) != 15);
                break;
            case 0x20:
                state.CurrentActorOrientation31 = operand;
                if (operand == 0) SetOrientation(state, 0, sideBaseline: true);
                break;
            case 0x2B: state.EffectPhaseB0 = (state.ImpactTier1540 & 255) == 0x20 ? operand & 0xFD : operand; break;
            case 0x2D:
                state.EffectSubphaseB6 = operand == 0 ? state.PresentationSide14C2 & 1
                    : operand is 0x80 or 0x81 ? ((operand ^ state.PresentationSide14C2) & 1) + 3 : operand;
                break;
            case 0x31:
                if ((state.CurrentActorId01 & 255) == operand) SetPose(state, command.OperandBytes[1]);
                break;
            case 0x3B:
                if ((state.CurrentActorState34 & 255) == operand) SetPose(state, command.OperandBytes[1]);
                break;
            case 0x44:
                operand = (byte)state.BodySwitchAppearance(operand);
                var family = state.ActorGraphicsFamilyLookup?.Invoke((byte)(operand & 0x7F))
                    ?? throw new NotSupportedException("Actor identity refresh requires the ROM graphics family table.");
                state.CurrentActorState20 = operand;
                state.CurrentActorPose21 = (state.CurrentActorPose21 | 0x80) & 255;
                state.CurrentActorState34 = family;
                state.ActorPaletteRefreshCount++;
                state.PresentationDirtyCounter0715 = (state.PresentationDirtyCounter0715 + 1) & 255;
                break;
            case 0x53:
                state.StagedDisplay1481Pose = operand | 0x80;
                state.StagedDisplay14A1Pose = operand | 0x80;
                break;
            case 0x5C:
                // 05:CFB1 clears the fixed primary lane, even when another actor runs it.
                state.MarkerProfileSlot1400State34 = 0;
                break;
            case 0x67:
            case 0x68:
                return ChangeForm(command.CommandId, cursor, length, state);
            default: throw new NotSupportedException($"Effect command ${command.CommandId:X2} is not a supported pose/state command.");
        }
        return EffectVmCommandExecutionResult.Advanced(cursor, cursor + length, length);
    }

    // 05:D3D6/D3E9 select a battle side independently of the executing stream.
    private static EffectVmCommandExecutionResult ChangeForm(byte command, int cursor, int length, EffectVmControlState state)
    {
        var refresh = state.PortraitRefresh ?? throw new NotSupportedException("Actor form change requires original portrait resources.");
        var side = (state.PresentationSide14C2 & 1) ^ (command == 0x67 ? 1 : 0);
        int identity;
        if (command == 0x68)
        {
            state.SelectedActorFlags00 |= 2;
            // B594 joins B5BE's conditional tail; other identities remain unchanged.
            identity = state.AuxiliaryRequestActorState20 switch { 9 => 0x10, 0x0F => 0x11, 0x42 => 0x4D, var other => other };
            state.AuxiliaryRequestActorState20 = identity;
        }
        else
        {
            state.OpposingSlotFlags00 &= 0xFD;
            identity = state.TargetActorState20 switch { 0x10 => 9, 0x11 => 0x0F, 0x4D => 0x42, var other => other };
            state.TargetActorState20 = identity;
        }
        state.Memory?.WriteByte(4, side); state.Memory?.WriteByte(5, identity);
        refresh(side, identity); state.ActorCommandTimer2B = 0;
        return EffectVmCommandExecutionResult.Advanced(cursor, cursor + length, length, continuesSameTick: false);
    }

    private static void SetPose(EffectVmControlState state, byte pose)
    {
        state.CurrentActorPose21 = state.BodySwitchPose(pose) | 0x80;
        state.ActorPoseWriteCount++;
    }

    private static void SetOrientation(EffectVmControlState state, int mask, bool sideBaseline) =>
        state.CurrentActorByte22 = ((state.CurrentActorByte22 & 0x3F) |
            (sideBaseline && state.CurrentActorSlotPointer != 0x1400 ? 0x40 : 0)) ^ mask;
}
