namespace DbzLotss.RemakeCore.Content.Effects;

public static class EffectVmCameraMotion
{
    public static EffectVmCameraScrollUpdate? ExecuteTick(EffectVmControlState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        var flags = state.CameraMotionFlags14FF & 255;
        if ((state.PresentationState01D6 & 0x80) != 0) return null;
        var step = (state.CameraMotionStep1500 & 255) | ((state.CameraMotionStepHigh1501 & 255) << 8);
        // The original shifts only DP10's low byte, leaving DP11 intact.
        var halfStep = (step & 0xFF00) | ((step & 255) >> 1);
        state.Memory?.WriteWord(0x10,halfStep);
        if (flags == 0) return null;
        var lowEffect = (state.CurrentEffectIdB7 & 255) < 0x20 && (state.CurrentEffectIdB7 & 255) != 0x16;
        var direction = (flags & 1) != 0 ? -1 : (flags & 2) != 0 ? 1 : 0;
        if (direction != 0)
        {
            if ((state.ImpactTier1540 & 255) < 2)
                state.MotionAccumulator17DB = (state.MotionAccumulator17DB + direction * step) & 0xFFFF;
            if (((state.CameraLaneGate1507 | state.CameraLaneGate1517) & 255) == 0)
                state.SecondaryMotion17DF = (state.SecondaryMotion17DF + direction * step) & 0xFFFF;
            state.DepthMotion17E3 = (state.DepthMotion17E3 + direction * halfStep) & 0xFFFF;
        }

        if ((flags & 8) != 0)
        {
            if ((flags & 0x20) != 0) state.DirectVertical17E1 = (state.DirectVertical17E1 - step) & 0xFFFF;
            else
            {
                var before = state.RangeValue17E5 & 0xFFFF;
                var after = (before - step) & 0xFFFF;
                state.Memory?.WriteWord(0x10, after); // 10:80AB leaves the vertical subtraction in DP10/11.
                if (lowEffect)
                {
                    state.EffectPhaseB0 &= 0xFB;
                    if (before < step)
                    {
                        state.CameraMotionFlags14FF = 0;
                        // BRA at 90:80D4 skips LDA DP11 and stores A=0 into the high range byte too.
                        after = 0;
                        state.Memory?.WriteByte(0x10, 0); // The byte STA clears only DP10, preserving the subtraction's high byte.
                    }
                }
                state.RangeValue17E5 = after;
            }
        }
        else if ((flags & 4) != 0)
        {
            if ((flags & 0x20) != 0) state.DirectVertical17E1 = (state.DirectVertical17E1 + step) & 0xFFFF;
            else
            {
                var after = (state.RangeValue17E5 + step) & 0xFFFF;
                state.Memory?.WriteWord(0x10, after);
                if (after >= 0x158 && lowEffect)
                {
                    state.CameraMotionFlags14FF = 0;
                    state.EffectPhaseB0 = (state.EffectPhaseB0 | 4) & 255;
                    after = 0x158;
                    state.Memory?.WriteWord(0x10, after);
                }
                state.RangeValue17E5 = after;
            }
        }

        flags = state.CameraMotionFlags14FF & 255;
        if ((flags & 0xC0) != 0)
        {
            if ((flags & 15) == 0)
            {
                state.CameraMotionStep1500 = (state.CameraMotionStep1500 - 1) & 255;
                if (state.CameraMotionStep1500 == 0) state.CameraMotionFlags14FF = 0;
            }
            if ((state.FramePhase4F & 3) == 0)
            {
                if ((flags & 0x80) != 0)
                {
                    var delta = (state.FramePhase4F & 4) == 0 ? 2 : -2;
                    state.DirectVertical17E1 = (state.DirectVertical17E1 + delta) & 0xFFFF;
                    if (lowEffect) state.RangeValue17E5 = (state.RangeValue17E5 + delta) & 0xFFFF;
                }
                else
                {
                    var delta = (state.FramePhase4F & 4) == 0 ? 4 : 0xFFFC;
                    state.MotionAccumulator17DB = (state.MotionAccumulator17DB + delta) & 0xFFFF;
                    // LSR is logical, so FFFC becomes 7FFE, not a signed -2.
                    var halfDelta = delta >> 1;
                    state.SecondaryMotion17DF = (state.SecondaryMotion17DF + halfDelta) & 0xFFFF;
                    if (lowEffect) state.DepthMotion17E3 = (state.DepthMotion17E3 + halfDelta) & 0xFFFF;
                }
            }
        }

        if ((state.PresentationMarker14FE & 255) == 0 || (state.CameraMotionFlags14FF & 12) == 0 ||
            (state.RangeValue17E5 & 0xFFFF) < 0x112) return null;
        var rangeDelta = (state.RangeValue17E5 & 0xFFFF) - 0x112;
        state.DirectVertical17E1 = (rangeDelta + (rangeDelta >> 2) - 0x58) & 0xFFFF;
        state.EffectPhaseB0 = (state.EffectPhaseB0 | 4) & 255;
        // 1C:8004 uploads these four words to BG3/BG4 scroll registers.
        return new EffectVmCameraScrollUpdate(state.SecondaryMotion17DF & 0xFFFF, state.DirectVertical17E1,
            state.DepthMotion17E3 & 0xFFFF, state.RangeValue17E5 & 0xFFFF);
    }
}

public sealed record EffectVmCameraScrollUpdate(int Bg3X, int Bg3Y, int Bg4X, int Bg4Y);
