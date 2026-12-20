namespace DbzLotss.RemakeCore.Content.Effects;

public sealed class EffectGraphicsResourceLoader(IEffectGraphicsData data, EffectVmMemory memory)
{
    // 05:96ED / the impact loader: retained scratch followed by planar conversion to 7F:0000.
    public EffectVideoWrite Load(int pointer)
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
        var result = EffectGraphicsDecompressor.Decode(data.ReadByte, pointer, scratch, state: memory);
        if (destination == 0x9000) ApplyFontReplacement(data, pointer, result);
        for (var i = 0; i < length; i++)
        {
            memory.WriteByte(0x9000 + i, scratch[i]); memory.WriteByte(destination + i, result[i]);
        }
    }

    // Raw LZ resources: 00:C559 into 7E:9000 or 00:C5ED into retained 7F tile maps.
    internal void LoadRaw(int pointer, int destination = 0x9000)
    {
        if (destination is not (0x9000 or 0x10000) &&
            (destination < 0x1C000 || destination > 0x1E800 || (destination & 0x7FF) != 0))
            throw new ArgumentOutOfRangeException(nameof(destination));
        var length = data.ReadWord(pointer);
        if (length > (destination == 0x9000 ? 0x7000 : 0x800) || length % 16 != 0) throw new InvalidDataException("Invalid original raw resource size.");
        memory.WriteWord(0x83, pointer); memory.WriteByte(0x85, pointer >> 16);
        memory.WriteWord(0x86, destination); memory.WriteByte(0x88, destination == 0x9000 ? 0x7E : 0x7F); memory.WriteWord(0x89, length);
        var scratch = memory.Bytes.Slice(0x9000, length).ToArray();
        var result = EffectGraphicsDecompressor.Decode(data.ReadByte, pointer, scratch, state: memory, planar: false);
        for (var i = 0; i < result.Length; i++)
        { memory.WriteByte(0x9000 + i, result[i]); memory.WriteByte(destination + i, result[i]); }
    }

    internal static void ApplyFontReplacement(IEffectGraphicsData data, int pointer, Span<byte> graphics)
    {
        var replacement = data.PlanarReplacement(pointer);
        if (replacement is null) return;
        if (replacement.Value.Length > graphics.Length)
            throw new InvalidDataException("The converted graphics replacement exceeds its resource.");
        replacement.Value.Span.CopyTo(graphics);
    }
}
