using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;

namespace DbzLotss.RemakeDataCompiler;

// Unchanged pure method bodies from current OriginalRaditzPlanning.
// This source oracle is separate from the metadata producer implementation.
internal sealed class OriginalItemPreviewGolden(OriginalEffectData data, EffectVmMemory memory)
{
    private EffectVmMemory Memory => memory;
    internal void DrawSelectedItemPreview()
    {
        var m = Memory;
        m.WriteByte(0xC3F, m.ReadByte(0xD62));
        var artwork = new OriginalPlanningMenuArtwork(data, m);
        m.WriteByte(0, 7); artwork.Template(7);
        var index = (m.ReadByte(0xD63) * 8 + m.ReadByte(0xD62)) * 2;
        var attributes = m.ReadByte(0x101 + index);
        if ((attributes & 0x80) != 0)
        {
            var command = m.ReadByte(0xD66); var row = m.ReadByte(0xD62);
            m.WriteByte(0xD66, 0x0C); m.WriteByte(0xD62, 0);
            m.WriteByte(0, 0x27); new OriginalItemCursorGolden(data, m).DrawCursor();
            // The ROM also paints the second detail row for $08/$10 attributes.
            if ((attributes & 0x18) != 0)
            { m.WriteByte(0xD62, 1); m.WriteByte(0, 0x27); new OriginalItemCursorGolden(data, m).DrawCursor(); }
            m.WriteByte(0xD62, row); m.WriteByte(0xD66, command);
        }
        m.WriteByte(4, index);
        var identity = m.ReadByte(0x100 + index);
        m.WriteByte(0xD7C, identity); m.WriteByte(0x724, 0); m.WriteByte(0x733, 0);
        m.WriteByte(0xD01, identity);
        for (var row = 0; row < 6; row++)
            for (var column = 0; column < 16; column++)
                m.WriteWord(0x3000 + 0x598 + row * 0x40 + column * 2, 0x2401);
        m.WriteByte(0x21, 7);
        m.WriteByte(0x0E, 16); m.WriteByte(0x0F, 0);
        m.WriteByte(0x71B, 0xC0); m.WriteByte(0x725, 7);
        m.WriteByte(0xD75, 0x90);
        m.WriteWord(0xD7A, m.ReadByte(0x61) == 0 ? 0x0E80 : 0x1000);
        m.WriteWord(0x10, 0x228); m.WriteWord(0x22, 0x228);
        m.WriteByte(0, 0x2D); OriginalHudResource.Draw(data, m, 0x2D, 0x228, null);
        // 01:CACB calls 01:C18B before indexing the price table for identity 0F.
        // The generated ordinary inventory state produces zero at that branch.
        var price = identity == 0x0F ? (byte)0 : data.ReadByte(0x01CB8B + identity);
        if (price == 255)
        { m.WriteWord(0x10, m.ReadWord(0x22)); OriginalHudResource.Draw(data, m, 0x2F, m.ReadWord(0x22), null); }
        else
        {
            var scratch2 = m.ReadByte(2); var scratch5 = m.ReadWord(5);
            var scratch8 = m.ReadByte(8);
            m.WriteByte(0, price); m.WriteByte(1, 0); m.WriteWord(3, 0);
            new OriginalBattleResultNumber(m).FormatDigits(price);
            m.WriteByte(2, scratch2); m.WriteWord(5, scratch5); m.WriteByte(8, scratch8);
            var hundreds = m.ReadByte(0xD6E) & 15;
            var tens = m.ReadByte(0xD6D) & 15;
            var ones = m.ReadByte(0xD6C) & 15;
            var destination = m.ReadWord(0x22);
            if (hundreds == 0) destination += 2;
            else
            {
                m.WriteByte(0, hundreds); m.WriteWord(3, 0x356C);
                WritePriceDigit(m, destination, 0x356C + hundreds);
                destination += 2;
            }
            m.WriteByte(0, tens);
            if (tens == 0 && hundreds == 0) destination += 2;
            else
            {
                m.WriteWord(3, tens == 0 ? 0x3562 : 0x3563);
                WritePriceDigit(m, destination, m.ReadWord(3) + tens);
                destination += 2;
            }
            m.WriteByte(0, ones); m.WriteWord(3, ones == 0 ? 0x3562 : 0x3563);
            WritePriceDigit(m, destination, m.ReadWord(3) + ones);
            m.WriteWord(0x22, destination + 2);
        }
    }

    private static void WritePriceDigit(EffectVmMemory memory, int destination, int tile)
    {
        memory.WriteWord(0x3000 + destination, tile);
        // 01:CB77/01:B3CB selects reused flipped lower glyphs for 0, 6 and 8.
        memory.WriteWord(0x3000 + destination + 0x40,
            tile == 0x3562 || tile == 0x3569 ? 0xB562 :
            tile == 0x356B ? 0xB56B : tile + 0x10);
        memory.WriteWord(0, tile);
    }
}
