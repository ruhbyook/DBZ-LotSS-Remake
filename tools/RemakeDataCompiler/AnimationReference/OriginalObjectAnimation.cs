using DbzLotss.RemakeCore.Battle.Power;
using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

public sealed class OriginalObjectAnimation
{
    private readonly OriginalEffectData data;
    private readonly EffectVmMemory memory;
    private readonly OriginalSpriteLayoutWriter sprites;

    public OriginalObjectAnimation(OriginalEffectData data, EffectVmMemory memory)
    {
        this.data = data ?? throw new ArgumentNullException(nameof(data));
        this.memory = memory ?? throw new ArgumentNullException(nameof(memory));
        sprites = new(data, memory);
    }

    // 1D:875F. Effect 95 owns all three groups and only runs from group zero.
    public int ExecuteTick(int groupOffset)
    {
        ValidateGroup(groupOffset);
        if (memory.ReadByte(0x1540) != 0x95) return DrawGroup(groupOffset);
        if (groupOffset != 0 || memory.ReadByte(0x1558) < 0x80) return 0;
        RandomizeGroup(8);
        var count = DrawGroup(8);
        RandomizeGroup(16);
        count += DrawGroup(16);
        return count + DrawGroup(0);
    }

    // 1D:878A. The layout key is latched before the lifetime clears its high bit.
    private int DrawGroup(int offset)
    {
        var address = 0x1558 + offset;
        var code = memory.ReadByte(address);
        if (code < 0x80) return 0;
        memory.WriteByte(0x1F, code);
        memory.WriteByte(0x1E, memory.ReadByte(address + 7));
        var delay = memory.ReadByte(address + 1);
        if (delay != 0)
        {
            memory.WriteByte(address + 1, delay - 1);
            if (delay == 1) memory.WriteByte(address, code & 0x7F);
        }
        memory.WriteWord(0x0A, memory.ReadWord(address + 2));
        memory.WriteWord(0x0C, memory.ReadWord(address + 4));
        var flags = memory.ReadByte(address + 6);
        memory.WriteByte(3, (flags & 0xC0) | (memory.ReadByte(address) >= 0xA8 ? 0x0C : 0x0E));
        memory.WriteByte(9, flags & 0x3F);
        memory.WriteByte(0x0E, 0xA8);
        var index = (code << 1) & 0xFF;
        var bank = index < 0x50 ? 0x1B : 0x17;
        var table = index < 0x50 ? 0x1B8000 : 0x17BA09;
        if (index >= 0x50) memory.WriteByte(0x1E, 0);
        memory.WriteWord(0, data.ReadWord(table + index));
        memory.WriteByte(2, bank);
        return sprites.Append(memory.ReadByte(0x1E) == 0);
    }

    // 1D:8807 calls 00:82A3, 82B5, 82A3, 82B5 in that order.
    internal void RandomizeGroup(int offset)
    {
        ValidateGroup(offset);
        var address = 0x1558 + offset;
        if (memory.ReadByte(address + 1) != 0) return;
        memory.WriteByte(address, (Advance(0x2F) & 3) + 0xA0);
        memory.WriteByte(address + 1, (Advance(0x31) & 7) + 1);
        memory.WriteWord(address + 4, (Advance(0x2F) & 0x2F) + 0x68);
        memory.WriteWord(address + 2, (Advance(0x31) & 0x2F) + 0x48);
    }

    private byte Advance(int address)
    {
        var next = CardSetupGenerator.AdvanceRng((ushort)memory.ReadWord(address));
        memory.WriteWord(address, next);
        return (byte)next;
    }

    private static void ValidateGroup(int offset)
    {
        if (offset is not (0 or 8 or 16)) throw new ArgumentOutOfRangeException(nameof(offset));
    }
}
