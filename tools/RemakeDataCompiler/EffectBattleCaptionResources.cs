using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeDataCompiler;

// Offline closure over decoded caption requests. No source execution is needed.
public static class EffectBattleCaptionResources
{
    public static ushort[] Collect(IEffectGraphicsData data, EffectGraphicsProgramData programs)
        => Collect(data, programs, Array.Empty<ushort>());

    public static ushort[] Collect(IEffectGraphicsData data, EffectGraphicsProgramData programs,
        IEnumerable<ushort> additionalMessages)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(programs);
        var messages = programs.Commands.Where(command => command.Opcode == 0x4F)
            .Select(command => command.Operands.Length == 2
                ? checked((ushort)(command.Operands[0] | command.Operands[1] << 8))
                : throw new InvalidDataException("Invalid decoded caption request."))
            .ToHashSet();
        messages.UnionWith(additionalMessages);
        if (programs.Commands.Any(command => command.Opcode == 0x65))
        {
            messages.Add(0x137);
            messages.Add(0x138);
        }

        void Span(int address, int count)
        {
            for (var offset = 0; offset < count; offset++) data.ReadByte(address + offset);
        }
        // Selected battle scripts execute D001/visual/FFFF from mirrored WRAM.
        Span(0x07D79E, 2);
        Span(0x078F16, 24);
        Span(0x01CCB4, 16);
        Span(0x01D42E, 8);
        Span(0x01CD09, 3);
        Span(0x01D097, 10);
        Span(0x01D0AC, 12);
        Span(0x059366, 10);
        Span(0x05AA0B, 8);
        Span(0x02E0F2, 0x2A * 4);

        var textTable = data.ReadWord(0x078F19) | data.ReadByte(0x078F1B) << 16;
        foreach (var message in messages.Order())
        {
            var pointer = (textTable & 0xFF0000) |
                data.ReadWord(textTable + ((message << 1) & 65535));
            CollectText(data, pointer);
        }
        for (var token = 0; token < 8; token++)
        {
            var pointer = 0x070000 | data.ReadWord(0x07939E + token * 2);
            CollectTerminated(data, pointer);
        }
        // Inserted actor/action/item names use a byte-wrapped doubled index.
        // Collect the exact 128 possible pointers and their length-prefixed data.
        foreach (var table in new[] { 0x02ACE8, 0x02B0D9, 0x02AEA6, 0x02B204 })
        for (var index = 0; index < 128; index++)
        {
            var pointer = 0x020000 | data.ReadWord(table + index * 2);
            // Unused wrapped indices can contain unmapped low addresses.
            // Private WRAM names are read from the owned visual buffers.
            if ((pointer & 65535) < 0x8000) continue;
            var length = data.ReadByte(pointer);
            Span(pointer + 1, length is >= 1 and <= 129 ? length : 1);
        }
        foreach (var id in new[] { 0x2E, 0x38 })
        {
            var pointer = 0x020000 | data.ReadWord(0x02DA16 + id * 2);
            var width = data.ReadByte(pointer);
            var height = data.ReadByte(pointer + 1);
            var columns = width <= 0x80 ? width + 1 : 1;
            var rows = height <= 0x80 ? height + 1 : 1;
            Span(pointer, checked(4 + columns * rows * 2));
        }
        // Font/palette are reused by the optional transparent caption layer.
        var scratch = new EffectVmMemory(new byte[0x20000]);
        new EffectGraphicsResourceLoader(data, scratch).LoadPlanar(0x088000, 0x9000);
        Span(0x08DD44, 64);
        return messages.Order().ToArray();
    }

    private static void CollectText(IEffectGraphicsData data, int pointer)
    {
        var afterTimedEnd = false;
        for (var offset = 0; offset < 65536; offset++)
        {
            var token = data.ReadByte(pointer + offset);
            if (token == 0xF4)
            {
                data.ReadByte(pointer + ++offset);
                // Selected battle captions have family1's extra portrait-side byte.
                data.ReadByte(pointer + ++offset);
                continue;
            }
            if (token == 0xFD) afterTimedEnd = true;
            if (token != 0xFF) continue;
            var next = data.ReadByte(pointer + offset + 1);
            // Immediate pacing consumes through FF after FD before observing phase3.
            if (afterTimedEnd || next == 0xFF) return;
        }
        throw new InvalidDataException("Selected battle caption has no terminator.");
    }

    private static void CollectTerminated(IEffectGraphicsData data, int pointer)
    {
        for (var offset = 0; offset < 65536; offset++)
            if (data.ReadByte(pointer + offset) == 0xFF) return;
        throw new InvalidDataException("Canned caption fragment has no terminator.");
    }
}
