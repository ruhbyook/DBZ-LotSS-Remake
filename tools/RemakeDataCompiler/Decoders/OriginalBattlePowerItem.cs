using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

// 01:DF13 stages item05/06's target and boost flags before the BP animation.
internal static class OriginalBattlePowerItem
{
    internal static void Stage(EffectVmMemory memory)
    {
        var item = memory.ReadByte(0xD7C); var offset = memory.ReadWord(0x748);
        if (item is not (5 or 6) || memory.ReadByte(0x73C) != 0 || offset > 8 * 32 || (offset & 31) != 0)
            throw new ArgumentException("BP item staging requires its selected physical party record.");
        var actor = 0xB00 + offset;
        if ((memory.ReadByte(actor) & 0x20) != 0)
            throw new InvalidOperationException("This ally already has a BP-card boost.");
        memory.WriteByte(0, item == 5 ? 0 : 4);
        memory.WriteByte(actor, memory.ReadByte(actor) | memory.ReadByte(0) | 0x20);
        memory.WriteByte(2, memory.ReadByte(actor + 9)); memory.WriteByte(3, 0);
        memory.WriteWord(0, memory.ReadWord(actor + 7));
        var extra = memory.ReadLong(actor + 7) >> (item == 5 ? 2 : 1);
        memory.WriteWord(0, extra); memory.WriteWord(2, extra >> 16);
        var result = (memory.ReadLong(actor + 7) + extra) & 0xFFFFFF;
        memory.WriteWord(0x744, result); memory.WriteByte(0x746, result >> 16);
        // The original compares the high byte with98, rather than comparing
        // all24 bits with9,999,999. Keep its rounding/carry boundary exactly.
        if (memory.ReadByte(0x746) >= 0x98)
        { memory.WriteByte(0x746, 0x98); memory.WriteWord(0x744, 0x967F); }
        memory.WriteByte(0x73C, 1);
    }
}
