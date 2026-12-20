using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

public sealed class OriginalBattleHud
{
    private readonly OriginalEffectData data;
    private readonly EffectVmMemory memory;

    public OriginalBattleHud(OriginalEffectData data, EffectVmMemory memory)
    {
        this.data = data ?? throw new ArgumentNullException(nameof(data));
        this.memory = memory ?? throw new ArgumentNullException(nameof(memory));
        if (memory.Bytes.Length != 0x20000) throw new ArgumentException("Battle HUD requires full WRAM.", nameof(memory));
    }

    // 1D:82B3. Tilemap changes precede queue arbitration, scrolling and card redraws.
    public OriginalBattleHudTick ExecuteTick()
    {
        var number = memory.ReadByte(0x1700) >= 0x80;
        if (number)
        {
            WriteEffectNumber();
            if ((memory.ReadByte(0x1700) & 1) != 0) WriteMarker(0x3002);
            if ((memory.ReadByte(0x1700) & 2) != 0) WriteMarker(0x3038);
        }

        var queued = memory.ReadByte(0xAB) is not (1 or 2) && memory.ReadByte(0x800) < 0x80;
        if (queued)
        {
            Queue(0x800, 0x3C00, 0x3000);
            Queue(0x808, 0x3EC0, 0x3580);
            memory.WriteByte(0x810, 0);
        }

        var mode = memory.ReadByte(0xB6) & 15;
        memory.WriteWord(0x17D9, mode < 2 ? 0x58 : 8);
        var windows = mode switch { 3 => 0xA600, 4 => 0x00A8, 5 => 0, _ => 0xA6A8 };
        memory.WriteByte(0xD04, windows); memory.WriteByte(0xD00, windows >> 8);
        var cards = 0; var tiles = 0;
        if (memory.ReadByte(0x143) != 0)
        {
            var first = (memory.ReadByte(0x14C2) & 1) == 0 ? 6 : 0;
            var drawn = DrawCard(first); cards += drawn.Cards; tiles += drawn.Tiles;
            drawn = DrawCard(6 - first); cards += drawn.Cards; tiles += drawn.Tiles;
        }
        return new(number, queued ? 2 : 0, cards, tiles);
    }

    private void WriteEffectNumber()
    {
        var value = memory.ReadByte(0xB7);
        // The original packed-decimal conversion expands eight digits into 0D6C..73.
        for (var i = 0; i < 8; i++)
        {
            memory.WriteByte(0xD6C + i, 0x80 | value % 10); value /= 10;
        }
        var last = 7;
        while (last > 0 && memory.ReadByte(0xD6C + last) == 0x80) last--;
        var column = 0;
        for (var i = last; i >= 0; i--) memory.WriteWord(0x300C + column++ * 2, 0x400 | memory.ReadByte(0xD6C + i));
        while (column < 7) memory.WriteWord(0x300C + column++ * 2, 1);
    }

    private void WriteMarker(int address)
    {
        memory.WriteWord(address, 0x24); memory.WriteWord(address + 2, 0x16); memory.WriteWord(address + 4, 0xA);
    }

    private void Queue(int address, int destination, int source)
    {
        memory.WriteByte(address, 0x80); memory.WriteWord(address + 1, destination);
        memory.WriteWord(address + 3, source); memory.WriteByte(address + 5, 0x7E); memory.WriteWord(address + 6, 0x280);
    }

    // 1D:83D0 orders the two 01:C18A card calls according to the attacking side.
    internal (int Cards, int Tiles) DrawCard(int offset)
    {
        var origin = memory.ReadWord(0x141 + offset);
        memory.WriteWord(0x10, origin); memory.WriteWord(0x12, origin);
        memory.WriteWord(0x14, memory.ReadWord(0x143 + offset));
        memory.WriteByte(0x16, memory.ReadByte(0x145 + offset));
        var flags = memory.ReadByte(0x140 + offset);
        if (flags >= 0x80)
            return (1, DrawResource(memory.ReadByte(0x61) == 0 ? 0x28 : 0x38, origin,
                memory.ReadByte(0x61) == 0 ? 0 : 0x19));
        if ((flags & 0x40) != 0) return (1, DrawResource(0x29, origin, null));
        if ((flags & 0x20) != 0) return (0, 0);
        var tiles = DrawResource(0x27, origin, 8);
        tiles += DrawResource((memory.ReadByte(0x143 + offset) + 0xF) & 255, origin, 8);
        var cardClass = memory.ReadByte(0x145 + offset);
        memory.WriteByte(0xF, 0);
        tiles += DrawResource(cardClass == 7 ? 0x43 : (cardClass + 0x20) & 255, (origin + 0x82) & 0xFFFF, null);
        tiles += DrawResource((memory.ReadByte(0x144 + offset) + 0x17) & 255, (origin + 0x104) & 0xFFFF, 8);
        return (1, tiles);
    }

    // 00:9CD8/9CDE share dimensions and row stepping; only the attribute source differs.
    private int DrawResource(int id, int destination, int? attribute)
        => OriginalHudResource.Draw(data, memory, id, destination, attribute);
}

internal static class OriginalHudResource
{
    internal static int Draw(OriginalEffectData data, EffectVmMemory memory, int id, int destination, int? attribute)
    {
        var entry = 0xDA16 + ((id * 2) & 255);
        var pointer = 0x020000 | data.ReadWord(0x020000 | entry);
        var width = data.ReadByte(pointer); var height = data.ReadByte(pointer + 1);
        memory.WriteWord(0, pointer); memory.WriteByte(2, 2); memory.WriteWord(3, entry);
        memory.WriteWord(5, width | (height << 8)); memory.WriteWord(7, width | (height << 8));
        memory.WriteByte(0x20, attribute is null ? 0x80 : 0);
        if (attribute is { } color) memory.WriteByte(0xF, color);
        var columns = width <= 0x80 ? width + 1 : 1;
        var rows = height <= 0x80 ? height + 1 : 1;
        var source = pointer + 4;
        for (var row = 0; row < rows; row++)
        {
            var x = destination;
            for (var column = 0; column < columns; column++)
            {
                memory.WriteByte(0x3000 + x, data.ReadByte(source++)); x = (x + 1) & 0xFFFF;
                memory.WriteByte(0x3000 + x, attribute is { } a ? 0x24 + a : data.ReadByte(source++)); x = (x + 1) & 0xFFFF;
            }
            destination = (destination + 0x40) & 0xFFFF;
        }
        memory.WriteByte(8, height - rows); memory.WriteWord(0x10, destination);
        return rows * columns;
    }
}

public sealed record OriginalBattleHudTick(bool NumberUpdated, int QueuedTransfers, int CardsDrawn, int TilesDrawn);
