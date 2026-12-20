namespace DbzLotss.RemakeCore.Content.Effects;

public static class EffectVmCameraCommandExecutor
{
    public static EffectVmCommandExecutionResult Execute(ReadOnlySpan<byte> stream, int cursor, EffectVmControlState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        var command = EffectCommandDecoder.Decode(stream, cursor);
        if (command.Category != EffectCommandCategory.Camera)
            throw new NotSupportedException($"Effect command ${command.CommandId:X2} is not a camera command.");
        var length = command.EncodedLength ?? 0;
        switch (command.CommandId)
        {
            case 0x0B:
                if (command.OperandBytes[0] == 0) state.RangeValue17E5 = (state.RangeValue17E5 ^ 0x100) & 0xFFFF;
                else if ((state.CameraMotionFlags14FF & 0x0C) == 0)
                {
                    state.SecondaryMotion17DF = (state.SecondaryMotion17DF + 0x60) & 0xFFFF;
                    state.DepthMotion17E3 = (state.DepthMotion17E3 + 0x60) & 0xFFFF;
                }
                break;
            case 0x0E:
                // CA90 preloads an operand word even when D9A6 consumes only its low byte.
                // Masking the request can also shorten the instruction at runtime.
                if (stream.Length - cursor < 3)
                    throw new ArgumentException("Camera request needs the following byte for the original word preload.", nameof(stream));
                var request = (int)stream[cursor + 1];
                var effect = state.CurrentEffectIdB7 & 255;
                if ((state.State01E7 & 0x80) != 0 && effect < 0x20 && effect != 0x16)
                {
                    request &= 0xF3;
                    // 85:D9B9 stores the masked prefetch operand back to DP04.
                    state.Memory?.WriteByte(4, request);
                }
                state.CameraMotionFlags14FF = request;
                state.CameraMotionStep1500 = stream[cursor + 2];
                state.CameraMotionStepHigh1501 = 0;
                length = request == 0 ? 2 : 3;
                if ((request & 15) == 3)
                {
                    var direction = (state.PresentationSide14C2 & 1) != 0 ? 1 : 2;
                    state.CameraMotionFlags14FF = (request & 0x80) != 0 ? direction ^ 3 : direction;
                }
                break;
            case 0x43:
                state.CameraMotionFlags14FF = 0;
                state.MotionAccumulator17DB = state.ImpactSweep17DD = state.SecondaryMotion17DF = 0;
                state.DirectVertical17E1 = state.DepthMotion17E3 = state.RangeValue17E5 = 0;
                break;
        }
        return EffectVmCommandExecutionResult.Advanced(cursor, cursor + length, length);
    }
}
