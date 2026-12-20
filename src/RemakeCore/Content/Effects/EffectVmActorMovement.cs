namespace DbzLotss.RemakeCore.Content.Effects;

public enum EffectVmActorMovementDirection
{
    CurrentFlags,
    MirroredFlags,
    ForcedClear,
    ForcedSet
}

public static class EffectVmActorMovement
{
    public static bool RunTimedVectorGate(
        int vectorIndex,
        int completionThreshold,
        EffectVmControlState state,
        EffectVmActorMovementDirection direction = EffectVmActorMovementDirection.CurrentFlags,
        bool applyFixedYPreStep = false)
    {
        ArgumentNullException.ThrowIfNull(state);

        if (applyFixedYPreStep)
        {
            ScaleRawVector(0x0100, state);
            SubtractYDelta(state);
        }

        ScaleRawVector((vectorIndex & 0xFF) << 4, state);
        ApplyXDelta(state, MovementFlags(state, direction));

        return RunThresholdGateUsingCurrentDelta(completionThreshold, state);
    }

    public static bool RunThresholdGateUsingCurrentDelta(int completionThreshold, EffectVmControlState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        state.ActorCommandTimer2B = (state.ActorCommandTimer2B + 1) & 0xFF;
        var product = MultiplyWithScratch(state.ScaledVectorDeltaWord14C9, state.ActorCommandTimer2B, state);
        if (!ThresholdReached(product, completionThreshold))
        {
            return false;
        }

        state.ActorCommandTimer2B = 0;
        return true;
    }

    public static void ScaleRawVector(int rawVectorIndex, EffectVmControlState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        var product = MultiplyWithScratch(rawVectorIndex, state.MovementScale14C8, state);
        var scaled = (product >> 4) & 0xFFFFFF;
        // DFF3 shifts the low scratch word in place but retains the unshifted high product byte at 02.
        state.Memory?.WriteWord(0, scaled);
        state.ScaledVectorDelta14C9 = scaled & 0xFF;
        state.ScaledVectorDelta14CA = (scaled >> 8) & 0xFF;
        state.ScaledVectorDelta14CB = (scaled >> 16) & 0xFF;
    }

    public static void AddXDelta(EffectVmControlState state)
    {
        AddDelta(
            state.CurrentActorSubpixelX2E,
            state.CurrentActorPositionX24,
            state.ScaledVectorDelta14C9,
            state.ScaledVectorDeltaWord14CA,
            out var subpixel,
            out var position);
        state.CurrentActorSubpixelX2E = subpixel;
        state.CurrentActorPositionX24 = position;
    }

    public static void SubtractXDelta(EffectVmControlState state)
    {
        SubtractDelta(
            state.CurrentActorSubpixelX2E,
            state.CurrentActorPositionX24,
            state.ScaledVectorDelta14C9,
            state.ScaledVectorDeltaWord14CA,
            out var subpixel,
            out var position);
        state.CurrentActorSubpixelX2E = subpixel;
        state.CurrentActorPositionX24 = position;
    }

    public static void AddYDelta(EffectVmControlState state)
    {
        AddDelta(
            state.CurrentActorSubpixelY2F,
            state.CurrentActorPositionY26,
            state.ScaledVectorDelta14C9,
            state.ScaledVectorDeltaWord14CA,
            out var subpixel,
            out var position);
        state.CurrentActorSubpixelY2F = subpixel;
        state.CurrentActorPositionY26 = position;
    }

    public static void SubtractYDelta(EffectVmControlState state)
    {
        SubtractDelta(
            state.CurrentActorSubpixelY2F,
            state.CurrentActorPositionY26,
            state.ScaledVectorDelta14C9,
            state.ScaledVectorDeltaWord14CA,
            out var subpixel,
            out var position);
        state.CurrentActorSubpixelY2F = subpixel;
        state.CurrentActorPositionY26 = position;
    }

    public static bool MultiplyThresholdReached(int scaledVectorWord, int frameCounter, int threshold)
    {
        return ThresholdReached(Multiply24(scaledVectorWord, frameCounter), threshold);
    }

    private static bool ThresholdReached(int product, int threshold)
        => (product >> 16) != 0 || ((product >> 8) & 255) >= (threshold & 255);

    // 00:86FC uses the PPU's signed 16-by-8 multiplier, then reads its 24-bit result into 00..02.
    private static int Multiply24(int left, int right)
        => (unchecked((short)left) * unchecked((sbyte)right)) & 0xFFFFFF;

    internal static int MultiplyWithScratch(int left, int right, EffectVmControlState state)
    {
        state.Mode7Multiplication?.Invoke(left & 65535, right & 255);
        var product = Multiply24(left, right);
        state.Memory?.WriteWord(0, product); state.Memory?.WriteByte(2, product >> 16);
        return product;
    }

    private static int MovementFlags(EffectVmControlState state, EffectVmActorMovementDirection direction)
    {
        var flags = state.CurrentActorFlags32 & 0xFF;
        return direction switch
        {
            EffectVmActorMovementDirection.MirroredFlags => flags ^ 0x40,
            EffectVmActorMovementDirection.ForcedClear => flags & ~0x40,
            EffectVmActorMovementDirection.ForcedSet => flags | 0x40,
            _ => flags
        };
    }

    private static void ApplyXDelta(EffectVmControlState state, int flags)
    {
        if ((flags & 0x40) == 0)
        {
            AddXDelta(state);
            return;
        }

        SubtractXDelta(state);
    }

    private static void AddDelta(
        int currentSubpixel,
        int currentPosition,
        int deltaSubpixel,
        int deltaPosition,
        out int newSubpixel,
        out int newPosition)
    {
        var subpixelSum = (currentSubpixel & 0xFF) + (deltaSubpixel & 0xFF);
        var carry = subpixelSum > 0xFF ? 1 : 0;
        newSubpixel = subpixelSum & 0xFF;
        newPosition = ((currentPosition & 0xFFFF) + (deltaPosition & 0xFFFF) + carry) & 0xFFFF;
    }

    private static void SubtractDelta(
        int currentSubpixel,
        int currentPosition,
        int deltaSubpixel,
        int deltaPosition,
        out int newSubpixel,
        out int newPosition)
    {
        var borrow = (currentSubpixel & 0xFF) < (deltaSubpixel & 0xFF) ? 1 : 0;
        newSubpixel = ((currentSubpixel & 0xFF) - (deltaSubpixel & 0xFF)) & 0xFF;
        newPosition = ((currentPosition & 0xFFFF) - (deltaPosition & 0xFFFF) - borrow) & 0xFFFF;
    }
}
