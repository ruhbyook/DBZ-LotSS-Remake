using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

internal sealed class OriginalGraphicsResourceLoader(OriginalEffectData data, EffectVmMemory memory)
{
    // 05:96ED / the impact loader: retained scratch followed by planar conversion to 7F:0000.
    public OriginalPpuWrite Load(int pointer)
    {
        LoadPlanar(pointer, 0x10000);
        return new(0x2115, 0x80);
    }

    public void LoadPlanar(int pointer, int destination)
    {
        if (destination is not (0x9000 or 0x10000 or 0x18000 or 0x1A000)) throw new ArgumentOutOfRangeException(nameof(destination));
        var length = data.ReadWord(pointer);
        // Map tiles also use 7E:9000 and exceed the impact loader's 8 KiB allocation in 7F.
        var capacity = destination == 0x9000 ? 0x7000 : 0x2000;
        if (length > capacity || length % 16 != 0) throw new InvalidDataException("Invalid original resource graphics size.");
        memory.WriteWord(0x89, length);
        memory.WriteWord(0x83, pointer); memory.WriteByte(0x85, pointer >> 16);
        memory.WriteWord(0x86, destination); memory.WriteByte(0x88, destination == 0x9000 ? 0x7E : 0x7F);
        var scratch = memory.Bytes.Slice(0x9000, length).ToArray();
        var result = OriginalGraphicsDecompressor.Decode(data.ReadByte, pointer, scratch, state: memory);
        if (destination == 0x9000) ApplyFontReplacement(data, pointer, result);
        for (var i = 0; i < length; i++)
        {
            memory.WriteByte(0x9000 + i, scratch[i]); memory.WriteByte(destination + i, result[i]);
        }
    }

    // Raw LZ resources: 00:C559 into 7E:9000 or 00:C5ED into retained 7F tile maps.
    internal void LoadRaw(int pointer, int destination = 0x9000)
    {
        if (destination != 0x9000 && (destination < 0x1C000 || destination > 0x1E800 || (destination & 0x7FF) != 0))
            throw new ArgumentOutOfRangeException(nameof(destination));
        var length = data.ReadWord(pointer);
        if (length > (destination == 0x9000 ? 0x7000 : 0x800) || length % 16 != 0) throw new InvalidDataException("Invalid original raw resource size.");
        memory.WriteWord(0x83, pointer); memory.WriteByte(0x85, pointer >> 16);
        memory.WriteWord(0x86, destination); memory.WriteByte(0x88, destination == 0x9000 ? 0x7E : 0x7F); memory.WriteWord(0x89, length);
        var scratch = memory.Bytes.Slice(0x9000, length).ToArray();
        var result = OriginalGraphicsDecompressor.Decode(data.ReadByte, pointer, scratch, state: memory, planar: false);
        for (var i = 0; i < result.Length; i++)
        { memory.WriteByte(0x9000 + i, result[i]); memory.WriteByte(destination + i, result[i]); }
    }

    internal static void ApplyFontReplacement(OriginalEffectData data, int pointer, Span<byte> graphics)
    {
        // The English ROM redirects 00:C68C's epilogue through 00:F400 -> 10:A000.
        // The 7F conversion at 00:C707 has no such hook.
        if (pointer != 0x088000) return;
        if (Matches(data, 0x00C704, [0xAB, 0x28, 0x6B])) return;
        if (!Matches(data, 0x00C704, [0x4C, 0x00, 0xF4]) || !Matches(data, 0x00F400, [0x22, 0x00, 0xA0, 0x10, 0xAB, 0x28, 0x6B]) ||
            !Matches(data, 0x10A000, [0xE2,0x20,0xA5,0x85,0xC9,0x08,0xD0,0x0C,0xC2,0x20,0xA5,0x83,0xC9,0x00,0x80,0xD0,
                0x03,0x20,0x15,0xA0,0x6B,0x5A,0xDA,0xA2,0x00,0x00,0xE2,0x20,0xBF,0x36,0x80,0x11,0x9B,0x97,0x86,
                0xE8,0xE0,0x00,0x18,0x90,0xF3,0xFA,0x7A,0x60]))
            throw new NotSupportedException("Unrecognized original font replacement hook.");
        if (graphics.Length < 0x1800) throw new InvalidDataException("The replacement font exceeds its graphics block.");
        for (var i = 0; i < 0x1800; i++) graphics[i] = data.ReadByte(0x118036 + i);
    }

    private static bool Matches(OriginalEffectData data, int address, ReadOnlySpan<byte> bytes)
    {
        for (var i = 0; i < bytes.Length; i++) if (data.ReadByte(address + i) != bytes[i]) return false;
        return true;
    }
}
