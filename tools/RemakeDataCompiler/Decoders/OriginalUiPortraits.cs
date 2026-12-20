using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

/// <summary>Original UI-object palette/OAM pass and normal portrait resource requests.</summary>
internal sealed class OriginalUiPortraits(OriginalEffectData data, EffectVmMemory memory)
{
    // 00:993D waits for other transfers before calling the destructive 01:C987 request loader.
    public bool TryRefreshRequested() => B(0x800) < 128 && RefreshRequested();

    public bool RefreshRequested()
    {
        if (B(0xD75) < 128) return false;
        var request = B(0xD75); var slot = request & 15;
        var itemResource = request == 0x90;
        if ((request & 0x60) == 0 && !itemResource)
            throw new NotSupportedException("This UI resource request needs the other 01:C987 resource families.");
        var destination = W(0xD7A); var layout = ((destination & 0xF00) >> 8) + ((destination & 128) != 0 ? 1 : 0);
        var identity = B(0xD01 + slot * 4);
        W(0x12, identity); W(0, destination); B(0x10, (destination & 128) != 0 ? 1 : 0); B(0xD40 + slot, layout);
        var pointerTable = itemResource ? 0x02A4EF : 0x02A3B4;
        var pointer = data.ReadWord(pointerTable + identity * 3) |
            data.ReadByte(pointerTable + identity * 3 + 2) << 16;
        W(0xD77, pointer); B(0xD79, pointer >> 16);
        W(0x10, data.ReadWord((itemResource ? 0x02A58F : 0x02A57C) + identity / 8));
        B(0x14, data.ReadByte(0x039B9B + (identity & 7)));
        B(3, (B(0x10) & B(0x14)) != 0 ? 1 : 0);
        B(0x800, 0); B(0x808, 0);
        new OriginalGraphicsResourceLoader(data, memory).LoadPlanar(pointer, 0x9000);
        W(0xD77, B(3) != 0 ? 0x9100 : 0x9000); Queue(0x800);
        W(0xD77, W(0xD77) + 0x200); W(0, W(0) + 0x100); Queue(0x808); B(0xD75, 0);
        return true;
    }

    // 00:98D5 visits eight four-byte UI records, preserving prior field OAM.
    public int AppendObjects()
    {
        var start = W(0x55); var writer = new OriginalSpriteLayoutWriter(data, memory);
        for (var slot = 0; slot < 8; slot++)
        {
            var record = 0xD00 + slot * 4; var flags = B(record); if (flags < 128) continue;
            B(4, B(record + 1));
            B(3, (B(0x61) == 0 && B(0xD86) < 128 ? B(0xD85) * 2 : flags) & 15);
            var table = (flags & 0x60) != 0 ? 0xA284 : (flags & 0x10) != 0 ? 0xA356 : 0xA398;
            W(0, data.ReadWord(0x020000 + table + B(4) * 2)); B(2, 9);
            var palette = 0x300 + (B(3) & 14) * 16;
            for (var i = 0; i < 32; i += 2) W(palette + i, data.ReadWord(0x090000 + W(0) + i));
            B(0x715, B(0x715) + 1);
            var layout = B(0xD40 + slot);
            if (layout >= 16) throw new InvalidDataException("UI object layout exceeds the original table.");
            W(0, data.ReadWord(0x02A264 + layout * 2)); B(2, 2);
            B(0xA, B(record + 2) - 1); B(0xC, B(record + 3)); B(0x10, flags & 1); B(0x12, 0);
            writer.AppendFieldLayout();
        }
        return (W(0x55) - start) / 4;
    }

    private void Queue(int slot)
    {
        B(slot, 128); W(slot + 1, W(0)); W(slot + 3, W(0xD77)); W(slot + 6, 0x100); B(slot + 5, 0x7E);
    }
    private int B(int a) => memory.ReadByte(a);
    private void B(int a, int v) => memory.WriteByte(a, v);
    private int W(int a) => memory.ReadWord(a);
    private void W(int a, int v) => memory.WriteWord(a, v);
}
