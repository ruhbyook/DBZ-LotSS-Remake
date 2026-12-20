using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

public sealed class OriginalTimedObjectAnimation
{
    private readonly OriginalEffectData data;
    private readonly EffectVmMemory memory;
    private readonly OriginalSpriteLayoutWriter sprites;

    public OriginalTimedObjectAnimation(OriginalEffectData data, EffectVmMemory memory)
    {
        this.data = data ?? throw new ArgumentNullException(nameof(data));
        this.memory = memory ?? throw new ArgumentNullException(nameof(memory));
        sprites = new(data, memory);
    }

    // 1D:89D1 copies the root and 21 five-byte records, not the adjacent sound latch.
    public void InitializeTemplate()
    {
        for (var offset = 105; offset >= 0; offset--)
            memory.WriteByte(0x1570 + offset, data.ReadByte(0x1D8A0D + offset));
    }

    // 1D:8843 through 8905, including the 8906 layout helper.
    public int ExecuteTick()
    {
        if (memory.ReadByte(0x1570) < 0x80) return 0;
        var count = 0;
        for (var index = 0; index < 21; index++)
        {
            var record = 0x1571 + index * 5;
            var timer = memory.ReadByte(record);
            if (timer == 0xFF) continue;
            if (timer is > 0 and < 0xFE)
            {
                memory.WriteByte(record, timer - 1);
                if (index >= 11) continue;
            }
            if (timer == 0)
            {
                var deltaY = Scale(data.ReadWord(0x1D8969 + index * 5));
                var deltaX = Scale(data.ReadWord(0x1D896B + index * 5));
                memory.WriteWord(record + 1, memory.ReadWord(record + 1) + deltaY);
                memory.WriteWord(record + 3, memory.ReadWord(record + 3) + deltaX);
            }
            memory.WriteWord(0x0A, memory.ReadWord(record + 1));
            memory.WriteWord(0x0C, memory.ReadWord(record + 3));
            count += Draw(data.ReadByte(0x1D8968 + index * 5));
        }
        return count;
    }

    private int Scale(int word)
    {
        if ((memory.ReadByte(0x1D6) & 0x60) != 0x60) return word;
        var effect = memory.ReadByte(0x14CC);
        if (effect < 0x15) return (short)word >> 1;
        if (effect < 0x23) return word;
        if (effect < 0x31) return unchecked((short)(word * 3)) >> 1;
        return (word * 2) & 0xFFFF;
    }

    private int Draw(int layoutIndex)
    {
        memory.WriteWord(0, data.ReadWord(0x1092B1 + layoutIndex));
        memory.WriteByte(2, 0x10);
        var flags = 1;
        if ((memory.ReadByte(0x1D6) & 0x60) != 0x60)
        {
            flags = 0;
            if ((memory.ReadByte(0x14C2) & 1) != 0)
            {
                // The original negates each byte independently, not the combined word.
                memory.WriteByte(0x0C, -memory.ReadByte(0x0C));
                memory.WriteByte(0x0D, -memory.ReadByte(0x0D));
                flags = 0x41;
            }
        }
        memory.WriteByte(3, flags | 0x0E);
        memory.WriteByte(9, flags & 1);
        memory.WriteByte(0x0E, 0xA8);
        // Both high bytes are compared, but only the second comparison controls BEQ.
        if (memory.ReadByte(0x0D) == 0x80)
        {
            memory.WriteByte(0x1570, 0);
            return 0;
        }
        var camera = memory.ReadWord(0x33);
        memory.WriteWord(0x33, memory.ReadWord(0x17DB));
        try { return sprites.Append(true); }
        finally { memory.WriteWord(0x33, camera); }
    }
}
