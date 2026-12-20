using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

public sealed record OriginalShopItem(int Slot, byte Item, byte Attributes, int Price, bool CanSell);
public sealed record OriginalCampaignShop(int Zeni, IReadOnlyList<OriginalShopItem> Stock, IReadOnlyList<OriginalShopItem> Inventory);

internal sealed class OriginalShop(OriginalEffectData data, EffectVmMemory memory)
{
    internal static bool IsPending(EffectVmMemory state) => state.ReadByte(0x71B) >= 128 && state.ReadByte(0x72E) == 0x89;

    internal IReadOnlyList<OriginalShopItem> Stock()
    {
        var selector = memory.ReadByte(0x1BD); var index = -1;
        for (var i = 0; i < 34; i++) if (data.ReadByte(0x03982F + i) == selector) { index = i; break; }
        if (index < 0) throw new NotSupportedException("No original shop is mapped to this location.");
        var pointer = 0x030000 | data.ReadWord(0x039851 + index * 2); var items = new List<OriginalShopItem>();
        for (var i = 0; i < 32; i++)
        {
            var item = data.ReadByte(pointer + i); if (item == 255) return items.AsReadOnly();
            items.Add(Describe(i, item, data.ReadByte(0x01C584 + item)));
        }
        throw new InvalidDataException("Original shop inventory has no bounded terminator.");
    }

    private OriginalShopItem Describe(int slot, int item, int attributes) =>
        new(slot, (byte)item, (byte)attributes, data.ReadByte(0x01CB8B + item), (attributes & 4) == 0);

    internal OriginalCampaignShop View()
    {
        var count = memory.ReadByte(0x1B2);
        if (count > 24) throw new InvalidDataException("Inventory exceeds its original capacity.");
        return new(memory.ReadWord(0x1B4), Stock(), Array.AsReadOnly(Enumerable.Range(0, count)
            .Select(i => Describe(i, memory.ReadByte(0x100 + i * 2), memory.ReadByte(0x101 + i * 2))).ToArray()));
    }

    internal void Buy(int slot)
    {
        var stock = Stock();
        if ((uint)slot >= stock.Count) throw new ArgumentOutOfRangeException(nameof(slot));
        var count = memory.ReadByte(0x1B2); var item = stock[slot];
        if (count >= 24) throw new InvalidOperationException("Inventory is full.");
        if (memory.ReadWord(0x1B4) < item.Price) throw new InvalidOperationException("Not enough Zeni.");
        // 03:A95F..A992: debit and copy the complete stock record, without a gift-specific attribute override.
        memory.WriteByte(0x7B2, item.Price); memory.WriteWord(0x10, item.Price);
        memory.WriteWord(0x1B4, memory.ReadWord(0x1B4) - item.Price);
        memory.WriteWord(0x100 + count * 2, item.Item | item.Attributes << 8); memory.WriteByte(0x1B2, count + 1);
    }

    internal void Sell(int slot)
    {
        var count = memory.ReadByte(0x1B2);
        if ((uint)slot >= count || count > 24) throw new ArgumentOutOfRangeException(nameof(slot));
        var item = Describe(slot, memory.ReadByte(0x100 + slot * 2), memory.ReadByte(0x101 + slot * 2));
        if (!item.CanSell) throw new InvalidOperationException("This item cannot be sold.");
        // 03:A790 refunds the full table price; addition wraps before the 999 cap.
        memory.WriteByte(0x7B2, item.Price);
        memory.WriteWord(0x1B4, Math.Min((memory.ReadWord(0x1B4) + item.Price) & 65535, 999));
        memory.WriteByte(0x1B2, count - 1); memory.WriteByte(0x101 + slot * 2, 0); memory.WriteByte(0xD04, 0);
        // The original confirmation later compacts via 01:C639 and compensates its count decrement.
        OriginalInventory.CompactEmptySlots(memory);
    }
}
