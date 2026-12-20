using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeCore.Tests;

public static class EffectVmObjectCommand7778Checks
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
        Check(EffectCommandDecoder.GetCategory(0x77) == EffectCommandCategory.Impact &&
            EffectCommandDecoder.GetCategory(0x78) == EffectCommandCategory.Impact, "Both commands use the impact/object executor.");
        Check(EffectCommandDecoder.Decode(new byte[] { 0x77, 0, 2 }).EncodedLength == 3,
            "Command77 consumes a slot and threshold.");
        Check(EffectCommandDecoder.Decode(new byte[] { 0x78, 0, 2, 3 }).EncodedLength == 4,
            "Command78 consumes command74's slot, vector and duration.");

        // Reuse one memory buffer. Include unaligned and high-bit slot aliases,
        // every low timer/threshold, and an independently retained high byte.
        var memory = new EffectVmMemory();
        var state = new EffectVmControlState(memory) { CurrentActorSlotPointer = 0x1400 };
        var decrement = new byte[] { 0x77, 0, 0 };
        foreach (var slot in new[] { 0, 1, 0x10, 0x7F })
        foreach (var highBit in new[] { 0, 0x80 })
        {
            var row = 0x1507 + slot;
            decrement[1] = (byte)(slot | highBit);
            for (var threshold = 0; threshold < 256; threshold++)
            for (var initial = 0; initial < 256; initial++)
            {
                decrement[2] = (byte)threshold;
                memory.WriteByte(4, decrement[1]);
                memory.WriteByte(5, threshold);
                memory.WriteWord(6, 0xCB99);
                memory.WriteWord(row + 6, 0xA500 | initial);
                var result = EffectVmObjectSlotCommandExecutor.Execute(decrement, 0, state);
                var after = (initial - 2) & 255;
                var complete = (after & 0xFE) == threshold;
                Check(memory.ReadWord(row + 6) == (0xA500 | after), "77 wraps only the low byte.");
                Check(memory.ReadWord(6) == 0xCB02 && memory.ReadByte(5) == threshold,
                    "77 retains the unmodified threshold and publishes the two-byte advance operand.");
                Check(result.EncodedLength == 3 && result.NextCursor == (complete ? 3 : 0) &&
                    result.ContinuesSameTick == complete, "77 compares the masked timer with the unmasked threshold.");
            }
        }

        // The primary unconditionally branches from78 to74. Compare the whole
        // memory/result with74 after independently applying its byte decrement.
        foreach (var slot in new[] { 0, 0x10 })
        foreach (var direction in new[] { 0, 0x40, 0x80 })
        foreach (var position in new[] { 0, 0x8101, 65535 })
        foreach (var initialTimer in new[] { 0, 1, 3, 4, 255 })
        foreach (var vector in new[] { 0, 1, 15 })
        foreach (var duration in new[] { 0, 1, 255 })
        foreach (var initialCounter in new[] { 0, 255 })
        {
            var row = 0x1507 + slot;
            var actualMemory = new EffectVmMemory();
            var actual = new EffectVmControlState(actualMemory)
            {
                CurrentActorSlotPointer = 0x1440,
                MovementScale14C8 = 0x10,
                ActorCommandTimer2B = 87
            };
            actualMemory.WriteWord(row + 4, position);
            actualMemory.WriteWord(row + 6, 0xA500 | initialTimer);
            actualMemory.WriteByte(row + 8, direction);
            actualMemory.WriteByte(row + 11, initialCounter);
            actualMemory.WriteByte(4, slot);
            actualMemory.WriteByte(5, vector);
            actualMemory.WriteWord(6, 0xCB00 | duration);
            var expectedMemory = new EffectVmMemory(actualMemory.Bytes.Span);
            var expected = new EffectVmControlState(expectedMemory) { CurrentActorSlotPointer = 0x1440 };
            expectedMemory.WriteByte(row + 6, initialTimer - 4);
            var expectedResult = EffectVmObjectSlotCommandExecutor.Execute(
                new byte[] { 0x74, (byte)slot, (byte)vector, (byte)duration }, 0, expected);
            var actualResult = EffectVmObjectSlotCommandExecutor.Execute(
                new byte[] { 0x78, (byte)slot, (byte)vector, (byte)duration }, 0, actual);
            Check(actualMemory.Bytes.Span.SequenceEqual(expectedMemory.Bytes.Span),
                "78 is byte decrement4 followed by74, including all shared aliases and movement.");
            Check(actualResult.Outcome == expectedResult.Outcome && actualResult.NextCursor == expectedResult.NextCursor &&
                actualResult.EncodedLength == 4 && actualResult.ContinuesSameTick == expectedResult.ContinuesSameTick,
                "78 inherits74's duration gate and return timing.");
        }

        // CEFF admits any index&7F. These unaligned cases use a zero vector and
        // zero duration to independently assert the reached74 initialization.
        foreach (var slot in new[] { 1, 3, 0x7F })
        foreach (var highBit in new[] { 0, 0x80 })
        foreach (var direction in new[] { 0, 0x40 })
        {
            var row = 0x1507 + slot;
            var m = new EffectVmMemory();
            var s = new EffectVmControlState(m)
            {
                CurrentActorSlotPointer = 0x1400,
                MovementScale14C8 = 0x10,
                ActorCommandTimer2B = 87
            };
            m.WriteWord(row + 4, 0x8101);
            m.WriteWord(row + 6, 0xA501);
            m.WriteByte(row + 8, direction);
            m.WriteByte(row + 11, 255);
            var result = EffectVmObjectSlotCommandExecutor.Execute(new byte[] { 0x78, (byte)(slot | highBit), 0, 0 }, 0, s);
            Check(m.ReadWord(row + 6) == 0xA5FD, "78 preserves the high byte through underflow at an unaligned slot.");
            Check(m.ReadWord(row + 4) == (direction == 0 ? 0xFF40 : 0x00C0) && m.ReadByte(row + 11) == 0 &&
                s.ActorCommandTimer2B == 0, "78 uses74's mirrored initialization and zero-duration completion.");
            Check(result.NextCursor == 4 && !result.ContinuesSameTick, "78 returns after advancing all four bytes.");
        }

        var schedulerMemory = new EffectVmMemory();
        var schedulerState = new EffectVmControlState(schedulerMemory)
        {
            CurrentActorSlotPointer = 0x1400,
            ActorCommandTimer2B = 55
        };
        schedulerMemory.WriteByte(5, 2);
        schedulerMemory.WriteWord(0x151D, 0xA504);
        var tick = EffectVmScheduler.ExecuteTick(new byte[] { 0x77, 0x90, 2, 0 }, schedulerState);
        Check(tick.Trace.Count == 2 && tick.Trace[0].CommandId == 0x77 && tick.Trace[1].CommandId == 0 &&
            schedulerState.ActorCommandTimer2B == 0, "77 advances and dispatches the next command in the same actor tick.");
        Check(EffectGraphicsProgramGraph.Successors(new(0x9000, 0x77, [0, 2], 0x0200, 0), 0).SequenceEqual(new ushort[] { 0x9003 }) &&
            EffectGraphicsProgramGraph.Successors(new(0x9000, 0x78, [0, 2, 3], 0x0200, 3), 0).SequenceEqual(new ushort[] { 0x9004 }),
            "The packaged program exporter follows both new instruction widths.");
        return new { Passed = true, Checks = checks, OriginalCpuExecuted = false, NativeLibraryCalls = 0 };
    }
}
