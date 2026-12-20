using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

internal static class OriginalInventory
{
    // 01:C535 refreshes item usability for field/battle context. Empty inventory still visits slot zero.
    internal static void RefreshContextAttributes(OriginalEffectData data, EffectVmMemory memory)
    {
        memory.WriteByte(0, memory.ReadByte(0x1B2) - 1); var slot = 0;
        do
        {
            var item = memory.ReadByte(0x100 + slot * 2);
            var attributes = item == 0x1A && memory.ReadByte(0xEA3) == 5 ? 0x84 : data.ReadByte(0x01C584 + item);
            memory.WriteByte(0x101 + slot * 2, attributes);
            memory.WriteByte(0x10, memory.ReadByte(0x61) == 0 ? 0x80 : 0x40);
            if ((attributes & 0xC0) == memory.ReadByte(0x10)) memory.WriteByte(0x101 + slot * 2, attributes | 1);
            slot++; memory.WriteByte(0, memory.ReadByte(0) - 1);
        } while (memory.ReadByte(0) < 128);
    }

    // 01:8B77's forced-discard exclusions and 01:8BAB's item-attribute gate.
    public static bool CanDiscardForGift(int item, int attributes) =>
        item is not (0x16 or 0x17 or 0x18 or 0x1A) && item is not (>= 0x21 and < 0x28) && (attributes & 4) == 0;

    public static void AppendGift(OriginalEffectData data, EffectVmMemory memory)
    {
        var count = memory.ReadByte(0x1B2);
        if (count >= 24) throw new InvalidOperationException("There is no room for the new item.");
        var item = memory.ReadByte(0x1640); var offset = count * 2;
        memory.WriteByte(0x100 + offset, item);
        var attributes = item == 0x1A && memory.ReadByte(0xEA3) == 5 ? 0x84 : data.ReadByte(0x01C584 + item);
        memory.WriteByte(0x101 + offset, attributes); memory.WriteByte(0x1B2, count + 1);
    }

    public static void DiscardForGift(EffectVmMemory memory, int slot)
    {
        if ((uint)slot >= memory.ReadByte(0x1B2) || slot >= 24) throw new ArgumentOutOfRangeException(nameof(slot));
        if (!CanDiscardForGift(memory.ReadByte(0x100 + slot * 2), memory.ReadByte(0x101 + slot * 2)))
            throw new InvalidOperationException("This item cannot be discarded.");
        memory.WriteWord(0x100 + slot * 2, 0);
        CompactEmptySlots(memory);
        var count = (memory.ReadByte(0x1B2) - 1) & 255;
        memory.WriteByte(0x1B2, count >= 128 ? 0 : count);
    }

    internal static void CompactEmptySlots(EffectVmMemory memory)
    {
        // 01:C639 shifts each empty record once, including its parallel metadata and end sentinel.
        for (var i = 0; i < 48; i += 2)
            if (memory.ReadByte(0x101 + i) == 0)
            {
                memory.WriteWord(0x100 + i, memory.ReadWord(0x102 + i)); memory.WriteWord(0x102 + i, 0);
                memory.WriteWord(0x2BA0 + i, memory.ReadWord(0x2BA2 + i)); memory.WriteWord(0x2BA2 + i, 0);
            }
    }
}
