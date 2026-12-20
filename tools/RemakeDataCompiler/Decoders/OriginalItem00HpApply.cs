using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

// Item 00 / Kami state 1 at 01:DD2A. This only models the selected-record HP step.
internal static class OriginalItem00HpApply
{
    internal static void Step(EffectVmMemory memory)
    {
        ArgumentNullException.ThrowIfNull(memory);
        var offset = memory.ReadWord(0x748);
        if (memory.ReadByte(0x73C) != 1 ||
            offset > 8 * 32 || (offset & 31) != 0)
            throw new NotSupportedException("Item 00 HP apply requires its selected state-one record and completed presentation gate.");

        var hpAddress = 0xB03 + offset;
        var hp = (memory.ReadWord(hpAddress) + 11) & 0xFFFF;
        var cap = memory.ReadWord(0x740);
        memory.WriteByte(0x73D, memory.ReadByte(0x73D) + 1);
        memory.WriteWord(hpAddress, hp < cap ? hp : cap);
        if (hp >= cap)
        {
            memory.WriteByte(0x73C, 2);
            memory.WriteWord(0x73D, 0);
        }
    }
}
