namespace DbzLotss.RemakeCore.Content.Effects;

public sealed class EffectActorPalette
{
    private readonly IEffectGraphicsData data;
    private readonly EffectVmMemory memory;

    public EffectActorPalette(IEffectGraphicsData data, EffectVmMemory memory)
    {
        this.data = data ?? throw new ArgumentNullException(nameof(data));
        this.memory = memory ?? throw new ArgumentNullException(nameof(memory));
    }

    // C0A0/C07B. Palette pointers can name private visual memory aliases.
    public void LoadPalette(int actor, bool incrementDirty = true)
    {
        memory.WriteWord(0x10, actor);
        var index = (memory.ReadByte(actor + 0x20) & 0x7F) * 4;
        memory.WriteWord(0, data.ReadWord(0x1ECB06 + index));
        if (index == 0x24 && (memory.ReadByte(0xB7) == 0x5C || (memory.ReadByte(actor + 0x21) & 0x7F) == 0x1E))
            memory.WriteWord(0, 0xCE4E);
        memory.WriteByte(2, data.ReadByte(0x1ECB08 + index));
        memory.WriteByte(actor + 0x34, data.ReadByte(0x1ECB09 + index));
        var start = (memory.ReadByte(actor + 0x22) & 14) * 16;
        for (var offset = 0; offset < 32; offset += 2)
        {
            var source = (memory.ReadByte(2) << 16) + memory.ReadWord(0) + offset;
            var value = ReadByte(source) | ReadByte(source + 1) << 8;
            memory.WriteWord(0x300 + start + offset, value);
            if (start + offset is >= 0x20 and < 0x60)
                memory.WriteWord(0x16E1 + start + offset, value);
        }
        if (incrementDirty) memory.WriteByte(0x715, memory.ReadByte(0x715) + 1);
    }

    private int ReadByte(int address)
    {
        address &= 0xFFFFFF;
        var bank = address >> 16;
        var offset = address & 65535;
        if (bank is 0x7E or 0x7F) return memory.ReadByte((bank - 0x7E) * 65536 + offset);
        if ((bank & 0x7F) < 0x40 && offset < 0x2000) return memory.ReadByte(offset);
        return data.ReadByte(address);
    }
}
