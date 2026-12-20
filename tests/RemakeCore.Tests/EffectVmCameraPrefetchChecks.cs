using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeCore.Tests;

public static class EffectVmCameraPrefetchChecks
{
    public static object Run()
    {
        var checks = 0;
        void Check(bool condition, string message)
        {
            if (!condition)
                throw new InvalidDataException(message);
            checks++;
        }

        var memory = new EffectVmMemory();
        var bound = new EffectVmControlState(memory);
        var standalone = new EffectVmControlState();
        var expectedMemory = new byte[memory.Bytes.Length];
        var stream = new byte[] { 6, 0x0E, 0, 0x55, 0 };
        foreach (var flags in new[] { 0, 0x80, 0xFF })
        foreach (var side in new[] { 0, 1 })
        for (var effect = 0; effect < 125; effect++)
        for (var operand = 0; operand < 256; operand++)
        {
            stream[2] = (byte)operand;
            bound.State01E7 = standalone.State01E7 = flags;
            bound.PresentationSide14C2 = standalone.PresentationSide14C2 = side;
            bound.CurrentEffectIdB7 = standalone.CurrentEffectIdB7 = effect;
            bound.CameraMotionFlags14FF = standalone.CameraMotionFlags14FF = 0xA5;
            bound.CameraMotionStep1500 = standalone.CameraMotionStep1500 = 0xCB;
            bound.CameraMotionStepHigh1501 = standalone.CameraMotionStepHigh1501 = 0xDE;
            memory.WriteWord(0, 0x9000);
            memory.WriteByte(2, 0x1E);
            memory.WriteByte(3, 0xA5);
            memory.WriteByte(4, operand);
            memory.WriteByte(5, stream[3]);
            memory.WriteWord(6, 0xCBDE);
            memory.Bytes.Span.CopyTo(expectedMemory);

            var masked = (flags & 0x80) != 0 && effect < 0x20 && effect != 0x16;
            var request = masked ? operand & 0xF3 : operand;
            var cameraFlags = request;
            if ((request & 15) == 3)
            {
                var direction = side == 0 ? 2 : 1;
                cameraFlags = (request & 0x80) == 0 ? direction : direction ^ 3;
            }
            if (masked)
                expectedMemory[4] = (byte)request;
            expectedMemory[0x14FF] = (byte)cameraFlags;
            expectedMemory[0x1500] = stream[3];
            expectedMemory[0x1501] = 0;

            var result = EffectVmCameraCommandExecutor.Execute(stream, 1, bound);
            var standaloneResult = EffectVmCameraCommandExecutor.Execute(stream, 1, standalone);
            Check(memory.Bytes.Span.SequenceEqual(expectedMemory),
                "Camera command changes only source-confirmed DP04 and camera state.");
            Check(bound.CameraMotionFlags14FF == standalone.CameraMotionFlags14FF &&
                bound.CameraMotionStep1500 == standalone.CameraMotionStep1500 &&
                bound.CameraMotionStepHigh1501 == standalone.CameraMotionStepHigh1501,
                "Memory-free callers retain the same camera values.");
            var length = request == 0 ? 2 : 3;
            Check(result.EncodedLength == length && result.NextCursor == 1 + length && result.ContinuesSameTick &&
                standaloneResult.EncodedLength == result.EncodedLength && standaloneResult.NextCursor == result.NextCursor &&
                standaloneResult.Outcome == result.Outcome && standaloneResult.ContinuesSameTick == result.ContinuesSameTick,
                "Masking preserves short/long cursor and same-tick behavior for both state representations.");
        }

        // Outside the source masking branch, the executor must preserve even a
        // caller-provided scratch byte that differs from the decoded operand.
        foreach (var (effect, flags) in new[] { (0x20, 0x80), (0x16, 0x80), (0, 0) })
        {
            bound.CurrentEffectIdB7 = effect;
            bound.State01E7 = flags;
            memory.WriteByte(4, 0xA5);
            EffectVmCameraCommandExecutor.Execute(new byte[] { 0x0E, 4, 0x55 }, 0, bound);
            Check(memory.ReadByte(4) == 0xA5, "Unmasked commands retain the previous direct-call scratch behavior.");
        }
        return new { Passed = true, Checks = checks, OriginalCpuExecuted = false, NativeLibraryCalls = 0 };
    }
}
