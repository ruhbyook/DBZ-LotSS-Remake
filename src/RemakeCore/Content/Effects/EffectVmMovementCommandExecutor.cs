namespace DbzLotss.RemakeCore.Content.Effects;

public static class EffectVmMovementCommandExecutor
{
    public static EffectVmCommandExecutionResult Execute(
        ReadOnlySpan<byte> stream,
        int commandCursor,
        EffectVmControlState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        var command = EffectCommandDecoder.Decode(stream, commandCursor);
        var length = command.EncodedLength
            ?? throw new NotSupportedException($"Effect command ${command.CommandId:X2} does not have a known movement-command width.");

        return command.CommandId switch
        {
            0x02 => RunTimedVector(command, commandCursor, length, state),
            0x07 => RunTimedVector(command, commandCursor, length, state, EffectVmActorMovementDirection.MirroredFlags),
            0x09 => RunYSubtractSettle(command, commandCursor, length, state),
            0x16 => RunTimedVector(command, commandCursor, length, state, applyFixedYPreStep: true),
            0x17 => RunTimedVector(command, commandCursor, length, state, EffectVmActorMovementDirection.MirroredFlags, applyFixedYPreStep: true),
            0x19 => RunLowEffectSafetyClampedMovement(command, commandCursor, length, state),
            0x1D => RunSidePhaseGuardedMovement(command, commandCursor, length, state),
            0x1E => RunSidePhaseGuardedMovement(command, commandCursor, length, state, EffectVmActorMovementDirection.MirroredFlags),
            0x25 => RunYSubtractPrestepTimedVector(command, commandCursor, length, state, EffectVmActorMovementDirection.MirroredFlags),
            0x26 => RunYPrestepTimedVector(command, commandCursor, length, state, operandShift: 4, direction: EffectVmActorMovementDirection.MirroredFlags, yMaximum: 0x0070),
            0x45 => RunTimedVector(command, commandCursor, length, state, EffectVmActorMovementDirection.ForcedClear, applyFixedYPreStep: true),
            0x2F => RunHorizontalWobble(command, commandCursor, length, state),
            0x30 => RunVerticalWobble(command, commandCursor, length, state),
            0x41 => RunYPrestepTimedVector(command, commandCursor, length, state, operandShift: 3, direction: EffectVmActorMovementDirection.MirroredFlags),
            0x5D => RunFixedYAddPrestepTimedVector(command, commandCursor, length, state),
            0x5E => RunFixedYAddPrestepTimedVector(command, commandCursor, length, state, EffectVmActorMovementDirection.MirroredFlags),
            0x60 => RunYSubtractSettleAndMirrorStagedY(command, commandCursor, length, state),
            0x7C => RunTimedVector(command, commandCursor, length, state, EffectVmActorMovementDirection.ForcedClear, applyFixedYPreStep: true),
            0x7D => RunTimedVector(command, commandCursor, length, state, EffectVmActorMovementDirection.ForcedSet, applyFixedYPreStep: true),
            0x7E => RunYPrestepTimedVector(command, commandCursor, length, state, operandShift: 3, direction: EffectVmActorMovementDirection.ForcedSet),
            0x7F => RunTimedVector(command, commandCursor, length, state, EffectVmActorMovementDirection.ForcedClear),
            0x80 => RunTimedVector(command, commandCursor, length, state, EffectVmActorMovementDirection.ForcedClear, applyFixedYPreStep: true),
            0x81 => RunTimedVector(command, commandCursor, length, state, EffectVmActorMovementDirection.ForcedClear),
            _ => throw new NotSupportedException($"Effect command ${command.CommandId:X2} is not a supported movement command.")
        };
    }

    private static EffectVmCommandExecutionResult RunTimedVector(
        EffectCommandDecodeResult command,
        int commandCursor,
        int length,
        EffectVmControlState state,
        EffectVmActorMovementDirection direction = EffectVmActorMovementDirection.CurrentFlags,
        bool applyFixedYPreStep = false)
    {
        return EffectVmActorMovement.RunTimedVectorGate(command.OperandBytes[0], command.OperandBytes[1], state, direction, applyFixedYPreStep)
            ? EffectVmCommandExecutionResult.Advanced(commandCursor, commandCursor + length, length, continuesSameTick: false)
            : EffectVmCommandExecutionResult.Waiting(commandCursor, length);
    }

    private static EffectVmCommandExecutionResult RunYSubtractSettle(
        EffectCommandDecodeResult command,
        int commandCursor,
        int length,
        EffectVmControlState state)
    {
        EffectVmActorMovement.ScaleRawVector((command.OperandBytes[0] & 0xFF) << 4, state);
        EffectVmActorMovement.SubtractYDelta(state);
        return EffectVmActorMovement.RunThresholdGateUsingCurrentDelta(command.OperandBytes[1], state)
            ? EffectVmCommandExecutionResult.Advanced(commandCursor, commandCursor + length, length, continuesSameTick: false)
            : EffectVmCommandExecutionResult.Waiting(commandCursor, length);
    }

    private static EffectVmCommandExecutionResult RunYSubtractSettleAndMirrorStagedY(
        EffectCommandDecodeResult command,
        int commandCursor,
        int length,
        EffectVmControlState state)
    {
        var result = RunYSubtractSettle(command, commandCursor, length, state);
        state.StagedDisplay1486Y = (state.CurrentActorPositionY26 + 0x0008) & 0xFFFF;
        return result;
    }

    private static EffectVmCommandExecutionResult RunLowEffectSafetyClampedMovement(
        EffectCommandDecodeResult command,
        int commandCursor,
        int length,
        EffectVmControlState state)
    {
        EffectVmActorMovement.ScaleRawVector((command.OperandBytes[0] & 0xFF) << 4, state);
        EffectVmActorMovement.AddYDelta(state);

        if ((state.CurrentEffectIdB7 & 0xFF) < 0x20 &&
            (state.RangeValue17E5 & 0xFFFF) >= 0x0128 &&
            (state.CurrentActorPositionY26 & 0x8000) == 0 &&
            (state.CurrentActorPositionY26 & 0xFFFF) > 0x0070)
        {
            state.CurrentActorPositionY26 = 0x0070;
            state.ActorCommandTimer2B = 0;
            return EffectVmCommandExecutionResult.Advanced(commandCursor, commandCursor + length, length, continuesSameTick: false);
        }

        return EffectVmActorMovement.RunThresholdGateUsingCurrentDelta(command.OperandBytes[1], state)
            ? EffectVmCommandExecutionResult.Advanced(commandCursor, commandCursor + length, length, continuesSameTick: false)
            : EffectVmCommandExecutionResult.Waiting(commandCursor, length);
    }

    private static EffectVmCommandExecutionResult RunSidePhaseGuardedMovement(
        EffectCommandDecodeResult command,
        int commandCursor,
        int length,
        EffectVmControlState state,
        EffectVmActorMovementDirection direction = EffectVmActorMovementDirection.CurrentFlags)
    {
        if ((state.SideState17D2 & 0x01) != 0)
        {
            return RunTimedVector(command, commandCursor, length, state, direction, applyFixedYPreStep: true);
        }

        return RunFixedYAddPrestepTimedVector(command, commandCursor, length, state, direction, yMaximum: 0x0070);
    }

    private static EffectVmCommandExecutionResult RunFixedYAddPrestepTimedVector(
        EffectCommandDecodeResult command,
        int commandCursor,
        int length,
        EffectVmControlState state,
        EffectVmActorMovementDirection direction = EffectVmActorMovementDirection.CurrentFlags,
        int? yMaximum = null)
    {
        EffectVmActorMovement.ScaleRawVector(0x0100, state);
        EffectVmActorMovement.AddYDelta(state);
        if (yMaximum.HasValue && (state.CurrentActorPositionY26 & 0xFFFF) > yMaximum.Value)
        {
            state.CurrentActorPositionY26 = yMaximum.Value;
        }

        return RunTimedVector(command, commandCursor, length, state, direction);
    }

    private static EffectVmCommandExecutionResult RunYSubtractPrestepTimedVector(
        EffectCommandDecodeResult command,
        int commandCursor,
        int length,
        EffectVmControlState state,
        EffectVmActorMovementDirection direction)
    {
        EffectVmActorMovement.ScaleRawVector((command.OperandBytes[0] & 0xFF) << 4, state);
        EffectVmActorMovement.SubtractYDelta(state);
        return RunTimedVector(command, commandCursor, length, state, direction);
    }

    private static EffectVmCommandExecutionResult RunYPrestepTimedVector(
        EffectCommandDecodeResult command,
        int commandCursor,
        int length,
        EffectVmControlState state,
        int operandShift,
        EffectVmActorMovementDirection direction,
        int? yMaximum = null)
    {
        EffectVmActorMovement.ScaleRawVector((command.OperandBytes[0] & 0xFF) << operandShift, state);
        EffectVmActorMovement.AddYDelta(state);
        if (yMaximum.HasValue && (state.CurrentActorPositionY26 & 0xFFFF) > yMaximum.Value)
        {
            state.CurrentActorPositionY26 = yMaximum.Value;
        }

        return RunTimedVector(command, commandCursor, length, state, direction);
    }

    private static EffectVmCommandExecutionResult RunHorizontalWobble(
        EffectCommandDecodeResult command,
        int commandCursor,
        int length,
        EffectVmControlState state)
    {
        var frame = IncrementTimer(state);
        if (frame >= (command.OperandBytes[0] & 0xFF))
        {
            state.ActorCommandTimer2B = 0;
            return EffectVmCommandExecutionResult.Advanced(commandCursor, commandCursor + length, length, continuesSameTick: false);
        }

        if ((frame & 0x01) != 0)
        {
            var step = (frame & 0x02) == 0 ? 2 : -2;
            state.CurrentActorPositionX24 = (state.CurrentActorPositionX24 + step) & 0xFFFF;
        }

        return EffectVmCommandExecutionResult.Waiting(commandCursor, length);
    }

    private static EffectVmCommandExecutionResult RunVerticalWobble(
        EffectCommandDecodeResult command,
        int commandCursor,
        int length,
        EffectVmControlState state)
    {
        var frame = IncrementTimer(state);
        if (frame >= (command.OperandBytes[0] & 0xFF))
        {
            state.ActorCommandTimer2B = 0;
            return EffectVmCommandExecutionResult.Advanced(commandCursor, commandCursor + length, length, continuesSameTick: false);
        }

        if ((frame & 0x02) != 0)
        {
            // 05:D7AF shifts the timer three times. Carry clear after the
            // third shift skips two INC instructions, then always DECs Y.
            var step = (frame & 0x04) == 0 ? -1 : 1;
            state.CurrentActorPositionY26 = (state.CurrentActorPositionY26 + step) & 0xFFFF;
        }

        return EffectVmCommandExecutionResult.Waiting(commandCursor, length);
    }

    private static int IncrementTimer(EffectVmControlState state)
    {
        state.ActorCommandTimer2B = (state.ActorCommandTimer2B + 1) & 0xFF;
        return state.ActorCommandTimer2B;
    }
}
