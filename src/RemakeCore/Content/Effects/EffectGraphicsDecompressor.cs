namespace DbzLotss.RemakeCore.Content.Effects;

internal static class EffectGraphicsDecompressor
{
    // 00:C5ED and 00:C707. Actors and impact resources use the same retained scratch.
    public static byte[] Decode(Func<int, byte> read, int address, byte[] scratch, bool[]? known = null, EffectVmMemory? state = null, bool planar = true)
    {
        var length = read(address) | (read(address + 1) << 8);
        if (length > scratch.Length || length % 16 != 0 || known is not null && known.Length != scratch.Length)
            throw new InvalidDataException("Invalid original graphics block size or scratch memory.");
        if (state?.GraphicsWorkRequested is { } observe)
            observe(new(address, state.ReadLong(0x86), length, planar));
        var input = address + 2; var cursor = 0;
        while (cursor < length)
        {
            var flags = read(input++);
            state?.WriteByte(0x8B, flags); state?.WriteByte(0x8C, 8);
            for (var bit = 0; bit < 8 && cursor < length; bit++)
            {
                state?.WriteByte(0x8B, flags >> (bit + 1)); state?.WriteByte(0x8C, 7 - bit);
                if ((flags & (1 << bit)) != 0)
                {
                    scratch[cursor] = read(input++);
                    if (known is not null) known[cursor] = true;
                    cursor++; continue;
                }
                var token = read(input) | (read(input + 1) << 8); input += 2;
                var distance = token >> 4; var count = (token & 15) + 3;
                state?.WriteWord(0x8F, distance);
                if (cursor < distance) state?.WriteByte(0x8F, count <= distance - cursor ? distance - cursor - count : 255);
                if (cursor + count > length) throw new InvalidDataException("Original graphics LZ run exceeds its output size.");
                for (var i = 0; i < count; i++, cursor++)
                {
                    if (distance == 0 && known is not null && !known[cursor])
                        throw new InvalidDataException("Graphics require previous decompression memory.");
                    scratch[cursor] = cursor < distance ? (byte)0 : scratch[cursor - distance];
                    if (known is not null) known[cursor] = true;
                }
                if (!planar) state?.WriteByte(0x8D, 255);
            }
        }
        if (!planar) return scratch.AsSpan(0, length).ToArray();
        var result = new byte[length];
        for (var offset = 0; offset < length; offset += 16)
        for (var row = 0; row < 8; row++)
        {
            result[offset + row * 2] = scratch[offset + row];
            result[offset + row * 2 + 1] = scratch[offset + row + 8];
        }
        if (state is not null)
        {
            state.WriteWord(0x8D, (state.ReadWord(0x86) + length) & 65535);
            if (length != 0) for (var i = 0; i < 16; i++) state.WriteByte(0x95 + i, result[length - 16 + i]);
        }
        return result;
    }
}
