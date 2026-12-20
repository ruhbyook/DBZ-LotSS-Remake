using System.Text.Json;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

internal static class PcActorPalettePulseChecks
{
    internal static string Run(byte[] rom)
    {
        var data = new OriginalEffectData(rom);
        var expectedDeltas = new[] { 0x001F, 0x001F, 0x01EF, 0x03FF, 0x3DEF, 0x7FFF };
        for (var index = 0; index < expectedDeltas.Length; index++)
        {
            if (data.ReadWord(0x05C1BC + index * 2) != expectedDeltas[index])
                throw new InvalidDataException("Actor palette delta words differ from the qualified source.");
        }

        // One backing allocation and one pure translated reference are reused throughout.
        var memory = new EffectVmMemory(new byte[0x20000]);
        var source = new OriginalActorPalettePulse(data, memory);
        long colourComparisons = 0;
        long sourceTicks = 0;
        var clockChecks = 0;

        for (var kind = 1; kind <= 3; kind++)
        for (var initialPhase = 0; initialPhase < 8; initialPhase++)
        for (var firstColour = 0; firstColour < 0x8000; firstColour += 16)
        {
            var oppositeKind = kind % 3 + 1;
            var initialClock = 0xFFF8 + initialPhase;
            memory.WriteByte(0x153B, 0x80 | kind);
            memory.WriteByte(0x153C, 0x80 | oppositeKind);
            memory.WriteByte(0x715, 255);
            memory.WriteWord(0x51, 0xA57C);
            for (var index = 0; index < 16; index++)
            {
                SeedColour(memory, 0, index, firstColour + index);
                SeedColour(memory, 1, index, 0x7FFF - firstColour - index);
            }

            var expectedDirty = 255;
            var bright = false;
            for (var frame = 0; frame < 16; frame++)
            {
                var clock = (initialClock + frame) & 0xFFFF;
                var phase = clock & 7;
                memory.WriteWord(0x4F, clock);
                if (phase < 4) bright = false;
                if (phase == 4) bright = true;
                if (PcActorPalettePulse.IsBright(initialPhase, frame) != bright)
                    throw new InvalidOperationException($"Native pulse warm-start phase differs at {initialPhase}/{frame}.");

                var updates = source.ExecuteTick();
                sourceTicks++;
                var expectedUpdates = phase <= 4 ? 2 : 0;
                expectedDirty = (expectedDirty + expectedUpdates) & 255;
                if (updates != expectedUpdates || memory.ReadByte(0x715) != expectedDirty ||
                    memory.ReadWord(0x4F) != clock || memory.ReadWord(0x51) != 0xA57C ||
                    memory.ReadByte(0x153B) != (0x80 | kind) ||
                    memory.ReadByte(0x153C) != (0x80 | oppositeKind))
                    throw new InvalidOperationException("Pulse updates, controls or independent clocks differ from source.");
                clockChecks++;

                for (var lane = 0; lane < 2; lane++)
                for (var index = 0; index < 16; index++)
                {
                    var baseColour = lane == 0 ? firstColour + index : 0x7FFF - firstColour - index;
                    var laneKind = (byte)(lane == 0 ? kind : oppositeKind);
                    var expected = memory.ReadWord(0x320 + lane * 32 + index * 2);
                    var actual = PcActorPalettePulse.Color((ushort)baseColour, laneKind, initialPhase, frame);
                    if (actual != expected)
                        throw new InvalidOperationException($"RGB555 pulse differs for kind {laneKind}, phase {initialPhase}, frame {frame}, lane {lane}, colour {baseColour:X4}. Expected {expected:X4}, actual {actual:X4}.");
                    if (memory.ReadWord(0x1701 + lane * 32 + index * 2) != baseColour)
                        throw new InvalidOperationException("Pulse changed its source base palette.");
                    colourComparisons++;
                }
            }
        }

        var controlChecks = CheckControls(memory, source);
        var pixelComparisons = CheckPixels();
        return JsonSerializer.Serialize(new
        {
            Passed = true,
            Rgb555Colours = 32768,
            Kinds = 3,
            InitialPhases = 8,
            TicksPerSequence = 16,
            Lanes = 2,
            ColourComparisons = colourComparisons,
            SourceTicks = sourceTicks,
            ClockChecks = clockChecks,
            ControlChecks = controlChecks,
            PixelComparisons = pixelComparisons,
            SourceMemoryInstances = 1,
            SourceMemoryBackingBytes = 0x20000,
            InitialHoldPhases567 = true,
            ClockWrapCovered = true,
            OriginalCpuExecuted = false
        });
    }

    private static void SeedColour(EffectVmMemory memory, int lane, int index, int colour)
    {
        memory.WriteWord(0x1701 + lane * 32 + index * 2, colour);
        memory.WriteWord(0x320 + lane * 32 + index * 2, colour);
    }

    private static int CheckControls(EffectVmMemory memory, OriginalActorPalettePulse source)
    {
        var controls = new[] { 0, 0x80, 0x81, 0x82, 0x83 };
        var colours = new[] { 0, 1, 0x7FFF, 0x001F, 0x03E0, 0x7C00, 0x1234, 0x4210 };
        var expected = new ushort[32];
        var checks = 0;
        foreach (var leftControl in controls)
        foreach (var rightControl in controls)
        for (var initialPhase = 0; initialPhase < 8; initialPhase++)
        {
            memory.WriteByte(0x153B, leftControl);
            memory.WriteByte(0x153C, rightControl);
            for (var lane = 0; lane < 2; lane++)
            for (var index = 0; index < 16; index++)
            {
                var colour = colours[(index + lane) % colours.Length];
                SeedColour(memory, lane, index, colour);
                var control = lane == 0 ? leftControl : rightControl;
                expected[lane * 16 + index] = (ushort)(control is 0 or 0x80 ? 0x2108 : colour);
                memory.WriteWord(0x320 + lane * 32 + index * 2, expected[lane * 16 + index]);
            }

            for (var frame = 0; frame < 16; frame++)
            {
                memory.WriteWord(0x4F, 248 + initialPhase + frame);
                source.ExecuteTick();
                for (var lane = 0; lane < 2; lane++)
                {
                    var originalControl = lane == 0 ? leftControl : rightControl;
                    var expectedControl = originalControl == 0x80 ? 0 : originalControl;
                    if (memory.ReadByte(0x153B + lane) != expectedControl)
                        throw new InvalidOperationException("Disabled/restore-once control did not remain lane-local.");

                    for (var index = 0; index < 16; index++)
                    {
                        var colour = (ushort)colours[(index + lane) % colours.Length];
                        if (originalControl == 0x80 && frame == 0)
                            expected[lane * 16 + index] = colour;
                        else if (originalControl > 0x80)
                            expected[lane * 16 + index] = PcActorPalettePulse.Color(colour, (byte)(originalControl & 0x7F), initialPhase, frame);
                        if (memory.ReadWord(0x320 + lane * 32 + index * 2) != expected[lane * 16 + index])
                            throw new InvalidOperationException("Disabled, restore-once or independently enabled lane differs from source.");
                        if (PcActorPalettePulse.Color(colour, 0, initialPhase, frame) != colour)
                            throw new InvalidOperationException("Native disabled pulse changes the base colour.");
                        checks++;
                    }

                    // A cleared 80 must stop copying the base on subsequent ticks.
                    if (originalControl == 0x80 && frame == 0)
                    {
                        for (var index = 0; index < 16; index++)
                        {
                            expected[lane * 16 + index] = 0x4210;
                            memory.WriteWord(0x320 + lane * 32 + index * 2, 0x4210);
                        }
                    }
                }
            }
        }
        return checks;
    }

    private static int CheckPixels()
    {
        Span<byte> source = stackalloc byte[4];
        Span<byte> destination = stackalloc byte[4];
        var checks = 0;
        for (var colour = 0; colour < 0x8000; colour++)
        {
            WritePixel(source, colour, 255);
            for (byte kind = 0; kind <= 3; kind++)
            {
                PcActorPalettePulse.CopyPixel(source, destination, kind, true);
                var expected = PcActorPalettePulse.Color((ushort)colour, kind, 4, 0);
                if (!PixelEquals(destination, expected, 255))
                    throw new InvalidOperationException($"Renderer pulse differs from RGB555 source math for {colour:X4}/{kind}.");
                checks++;

                PcActorPalettePulse.CopyPixel(source, destination, kind, false);
                if (!source.SequenceEqual(destination))
                    throw new InvalidOperationException("Dim native body changes base pixels.");
                checks++;

                source[3] = 0;
                PcActorPalettePulse.CopyPixel(source, destination, kind, true);
                if (!source.SequenceEqual(destination))
                    throw new InvalidOperationException("Pulse recolours transparent body pixels.");
                source[3] = 255;
                checks++;
            }
        }

        // Partial alpha must also survive the renderer's opaque-colour transform.
        foreach (var alpha in new byte[] { 1, 64, 128, 254 })
        for (byte kind = 1; kind <= 3; kind++)
        {
            WritePixel(source, 0x1234, alpha);
            PcActorPalettePulse.CopyPixel(source, destination, kind, true);
            if (!PixelEquals(destination, PcActorPalettePulse.Color(0x1234, kind, 4, 0), alpha))
                throw new InvalidOperationException("Pulse changes body alpha.");
            checks++;
        }
        return checks;
    }

    private static void WritePixel(Span<byte> pixel, int colour, byte alpha)
    {
        pixel[0] = Expand(colour & 31);
        pixel[1] = Expand((colour >> 5) & 31);
        pixel[2] = Expand((colour >> 10) & 31);
        pixel[3] = alpha;
    }

    private static bool PixelEquals(ReadOnlySpan<byte> pixel, int colour, byte alpha) =>
        pixel[0] == Expand(colour & 31) &&
        pixel[1] == Expand((colour >> 5) & 31) &&
        pixel[2] == Expand((colour >> 10) & 31) && pixel[3] == alpha;

    private static byte Expand(int component) => (byte)((component << 3) | (component >> 2));
}
