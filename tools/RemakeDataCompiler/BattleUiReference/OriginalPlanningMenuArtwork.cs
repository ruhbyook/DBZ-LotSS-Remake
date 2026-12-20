using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

// Shared bank-one planning labels, party rows and five-card hand; not a replacement battle engine.
internal sealed class OriginalPlanningMenuArtwork(OriginalEffectData data, EffectVmMemory memory)
{
    private int B(int a) => memory.ReadByte(a);
    private void B(int a, int v) => memory.WriteByte(a, v);
    private int W(int a) => memory.ReadWord(a);
    private void W(int a, int v) => memory.WriteWord(a, v);

    // 01:BC0B, with the original two-line glyph accent conversion at 01:BC88.
    internal void Label(int id, int destination)
    {
        B(4, 0); B(2, 2); W(3, id * 2); W(0, 0xAB66); W(0, data.ReadWord(0x02AB66 + W(3)));
        B(4, data.ReadByte(0x020000 | W(0))); var pointer = 0x020000 | W(0); var offset = 1;
        do
        {
            int glyph = data.ReadByte(pointer + offset++); if (glyph >= 0xA0) glyph = Accent(glyph, destination);
            W(0x3000 + destination, 0x2400 | glyph); destination = (destination + 2) & 65535; B(4, B(4) - 1);
        } while (B(4) != 0);
    }

    // 01:BC46 selects the enemy-name pointer table before the shared BC22 glyph loop.
    internal void EnemyLabel(int id, int destination)
    {
        B(3, id); B(4, 0); B(2, 2); W(3, id * 2);
        W(0, 0xACE8); W(0, data.ReadWord(0x02ACE8 + W(3)));
        B(4, data.ReadByte(0x020000 | W(0))); var pointer = 0x020000 | W(0); var offset = 1;
        do
        {
            int glyph = data.ReadByte(pointer + offset++); if (glyph >= 0xA0) glyph = Accent(glyph, destination);
            W(0x3000 + destination, 0x2400 | glyph); destination = (destination + 2) & 65535; B(4, B(4) - 1);
        } while (B(4) != 0);
    }

    // 01:C517 -> BC22 uses the item-name table and returns the next tile.
    internal int ItemLabel(int id, int destination)
    {
        B(4, 0); B(2, 2); W(3, id * 2); W(0, data.ReadWord(0x02B0D9 + W(3)));
        var pointer = 0x020000 | W(0); var offset = 1;
        B(4, data.ReadByte(pointer));
        do
        {
            int glyph = data.ReadByte(pointer + offset++); if (glyph >= 0xA0) glyph = Accent(glyph, destination);
            W(0x3000 + destination, 0x2400 | glyph); destination = (destination + 2) & 65535; B(4, B(4) - 1);
        } while (B(4) != 0);
        return destination;
    }

    // 03:86F3 -> 01:BC22: action-list labels use bank-two's $AEA6 table.
    internal void ActionLabel(int id, int destination)
    {
        if (id == 0) id = 0x44;
        B(3, id); B(4, 0); B(2, 2); W(3, id * 2);
        W(0, 0xAEA6); W(0, data.ReadWord(0x02AEA6 + W(3)));
        var pointer = 0x020000 | W(0); var offset = 1;
        B(4, data.ReadByte(pointer));
        do
        {
            int glyph = data.ReadByte(pointer + offset++); if (glyph >= 0xA0) glyph = Accent(glyph, destination);
            W(0x3000 + destination, 0x2400 | glyph); destination = (destination + 2) & 65535; B(4, B(4) - 1);
        } while (B(4) != 0);
    }

    private int Accent(int glyph, int destination)
    {
        if (glyph >= 0xE8) return glyph;
        B(0x12, glyph < 0xB9 ? glyph - 0x97 : glyph < 0xD2 ? glyph - 0x70 : glyph < 0xD7 ? glyph - 0xB5 : glyph - 0x7A);
        B(0x10, glyph < 0xD2 ? 0x40 : 0x41); B(0x11, 0x24);
        W(0x3000 + ((destination - 0x40) & 65535), W(0x10)); return B(0x12);
    }

    // 00:9C67/9C91: fixed-layout text uses a two-tile-row stride, unlike card artwork.
    internal void Template(int id)
    {
        B(0, id * 2); B(1, 0); W(3, 0xDA16 + W(0)); B(2, 2); B(5, 2);
        W(0, data.ReadWord(0x020000 | W(3))); var pointer = 0x020000 | W(0);
        W(5, data.ReadWord(pointer)); W(7, W(5)); W(3, data.ReadWord(pointer + 2)); var offset = 4;
        do
        {
            var destination = W(3);
            do
            {
                int glyph = data.ReadByte(pointer + offset++); if (glyph >= 0xA0) glyph = Accent(glyph, destination);
                W(0x3000 + destination, 0x2400 | glyph); destination = (destination + 2) & 65535; B(7, B(7) - 1);
            } while (B(7) < 128);
            B(7, B(5)); W(3, W(3) + 128); B(8, B(8) - 1);
        } while (B(8) < 128);
    }

    // 00:9CDE uses the same table but writes fixed attributes at the caller's destination.
    internal void AttributeTemplate(int id, int destination)
    {
        W(0x10, destination); B(0x20, 0); B(0, id * 2); B(1, 0); W(3, 0xDA16 + W(0));
        B(2, 2); B(5, 2); W(0, data.ReadWord(0x020000 | W(3)));
        var pointer = 0x020000 | W(0); W(5, data.ReadWord(pointer)); W(7, W(5));
        var rows = B(8) + 1; var columns = B(7) + 1;
        for (var row = 0; row < rows; row++)
        {
            for (var column = 0; column < columns; column++)
                W(0x3000 + W(0x10) + column * 2, 0x2400 | data.ReadByte(pointer + 4 + row * columns + column));
            B(7, B(5)); W(0x10, W(0x10) + 0x40); B(8, B(8) - 1);
        }
    }

    // 01:ABF2, retaining its three physical party-row limit and special-mode menu choice.
    internal void PartyAndCards()
    {
        Label(0x17, 0xD6); Label(0x1C, 0xEA); W(0x20, 0x108);
        for (var slot = 0; slot < 3; slot++)
        {
            var actor = 0xB00 + slot * 32;
            if (B(actor) != 0)
            {
                Label(B(actor + 0x1C), W(0x20));
                Number16(W(actor + 3), W(0x20) + 14); Number16(W(actor + 5), W(0x20) + 24);
                W(0, W(actor + 7)); B(2, B(actor + 9)); W(3, 0); W(5, 0);
                new OriginalBattleResultNumber(memory).FormatDigits(memory.ReadLong(0));
                B(0x1F, 0); Digits(6, W(0x20) + 0x22);
                if (B(actor + 0x1C) == 0)
                {
                    if (B(0xC37) >= 128) W(0x3000 + W(0x20) + 8, 0x2153);
                    if (B(0xC36) >= 128) W(0x3000 + W(0x20) + 10, 0x2152);
                }
                if (B(actor + 0x19) >= 128) W(0x3000 + W(0x20) + 12, 0x2130);
                if ((B(actor) & 32) != 0) W(0x3000 + W(0x20) + 0x30, 0x2132);
            }
            W(0x20, W(0x20) + 128);
        }
        int menu;
        if ((B(0x1D6) & 64) != 0) menu = 0x4E;
        else if (B(0xC42) != 0 && (B(0xC42) & 0x60) != 0x60)
        {
            if (B(0xC41) >= 128) menu = 0x3A;
            else { menu = 0x38; B(0xD60, menu); }
        }
        else menu = B(0xC41) >= 128 ? 0x37 : 0x22;
        B(0xD66, menu); if (B(0xC3A) == 0) W(0x141, 0x5D4);
        DrawHand();
    }

    internal void DrawHand()
    {
        var hud = new OriginalBattleHud(data, memory);
        for (var slot = 0; slot < 5; slot++)
        {
            var index = slot * 6; hud.DrawCard(index);
            if (slot != 4) W(0x141 + index + 6, W(0x141 + index) + 8);
        }
    }

    internal void Number16(int value, int destination)
    {
        W(3, 0);
        if (value == 0) { W(0x3000 + destination, 0x2480); return; }
        W(0, value); B(0x1F, 0);
        // 06:E9DB's packed counters may wrap and terminate a subtraction loop early.
        while (true)
        {
            B(7, B(0) - 0xE8); if (W(0) < 1000) break;
            W(0, W(0) - 1000); B(4, B(4) + 16); if (B(4) == 0) break;
        }
        while (true)
        {
            B(7, B(0) - 100); if (W(0) < 100) break;
            W(0, W(0) - 100); B(4, B(4) + 1); if (B(4) == 0) break;
        }
        while (B(0) >= 10) { B(0, B(0) - 10); B(3, B(3) + 16); if (B(3) == 0) break; }
        B(3, B(3) | B(0));
        for (var i = 0; i < 2; i++) { B(0xD6C + i * 2, (B(3 + i) & 15) | 128); B(0xD6D + i * 2, (B(3 + i) >> 4) | 128); }
        Digits(3, destination);
    }

    // 01:AA18..AAAD: script $14's physical party rows.
    internal void DrawUseRoster(int rows = 2)
    {
        Label(0x17, 0x00D6);
        for (var row = 0; row < rows; row++)
        {
            var actor = 0x0B00 + row * 0x20;
            var destination = 0x0108 + row * 0x80;
            Label(B(actor + 0x1C), destination);
            Number16(W(actor + 3), destination + 0x0E);
            Number16(W(actor + 5), destination + 0x18);
        }
    }

    // 01:8D58/BF8B..C02F: selected party record in the Use target redraw.
    internal void DrawUseTargetStats(int partyOffset = 0)
    {
        var actor = 0x0B00 + partyOffset;
        var level = B(actor + 2);
        W(0x312C, 0x2480 | level / 10);
        W(0x312E, 0x2480 | level % 10);
        Number16(W(actor + 3), 0x01EC);
        W(0x322C, 0x248F);
        Number16(W(actor + 0x0A), 0x022E);
        var currentKi = W(actor + 5);
        Number16(currentKi, 0x02AC);
        var slash = 0x02AC + (currentKi < 10 ? 1 : currentKi < 100 ? 2 :
            currentKi < 1000 ? 3 : 4) * 2;
        W(0x3000 + slash, 0x248F);
        Number16(W(actor + 0x0C), slash + 2);
        // 01:C02F uses the 24-bit path, not the HP/KI word formatter.
        W(0, W(actor + 7)); B(2, B(actor + 9)); W(3, 0); W(5, 0);
        new OriginalBattleResultNumber(memory).FormatDigits(memory.ReadLong(0));
        B(0x1F, 0); Digits(6, 0x032C);
    }

    // Controller 07 state zero's first active party row. Destination is the ROM's row table entry.
    internal void DrawTrainingPanelStats(int partyOffset, int destination)
    {
        var actor = 0xB00 + partyOffset;
        var level = B(actor + 2);
        W(0x3000 + destination, 0x2480 | level / 10);
        W(0x3000 + destination + 2, 0x2480 | level % 10);
        Number16(W(actor + 3), destination + 0x80);
        W(0x3000 + destination + 0xC0, 0x248F);
        if (W(actor + 0xA) != 0) Number16(W(actor + 0xA), destination + 0xC2);
        var ki = W(actor + 5);
        Number16(ki, destination + 0x140);
        var slash = destination + 0x140 + (ki < 10 ? 1 : ki < 100 ? 2 : ki < 1000 ? 3 : 4) * 2;
        W(0x3000 + slash, 0x248F);
        if (W(actor + 0xC) != 0) Number16(W(actor + 0xC), slash + 2);
        W(0, W(actor + 7)); B(2, B(actor + 9)); W(3, 0); W(5, 0);
        new OriginalBattleResultNumber(memory).FormatDigits(memory.ReadLong(0));
        B(0x1F, 0); Digits(6, destination + 0x180);
    }

    // 01:ADCA / AA4E, one physical roster row in command26.
    internal void DrawBattleRosterRow(int offset, int destination)
    {
        var actor = 0xB00 + offset;
        if (B(actor + 0x18) >= 128) W(0x3000 + destination - 2, 0x252F);
        if (B(actor + 0x1C) == 0)
        {
            if (B(0xC37) >= 128) W(0x3000 + destination + 8, 0x2153);
            if (B(0xC36) >= 128) W(0x3000 + destination + 10, 0x2152);
        }
        Label(B(actor + 0x1C), destination);
        Number16(W(actor + 3), destination + 14); Number16(W(actor + 5), destination + 24);
    }

    // 01:9A53's BF8B/BFA9/BFEB/BFFB/C01F/C02F numeric calls.
    internal void DrawBattleSelectedStats(int offset)
    {
        var actor = 0xB00 + offset;
        W(0x20, 0x196); B(0, B(actor + 2)); B(3, 0); B(0x1F, 1);
        var packed = 0;
        while (B(0) >= 10)
        {
            B(0, B(0) - 10); packed = (packed + 16) & 255;
            if (packed == 0) break; // 06:EA0E terminates on packed-byte wrap.
        }
        B(3, packed | B(0)); B(0xD6C, 0x80 | (B(3) & 15)); B(0xD6D, 0x80 | (B(3) >> 4));
        Digits(1, 0x196);
        W(0x20, 0x128); var end = Stat16(W(actor + 3), 0x128, true);
        W(0x3000 + end, 0x248F); W(0x20, end + 2); Stat16(W(actor + 10), end + 2, false);
        W(0x20, 0x1A8); end = Stat16(W(actor + 5), 0x1A8, true);
        W(0x3000 + end, 0x248F); W(0x20, end + 2); Stat16(W(actor + 12), end + 2, false);
        W(0x20, 0x228); W(0, W(actor + 7)); B(2, B(actor + 9)); W(3, 0);
        new OriginalBattleResultNumber(memory).FormatDigits(memory.ReadLong(0));
        B(0x1F, 0); Digits(6, 0x228);
    }

    private int Stat16(int value, int destination, bool zeroDigit)
    {
        if (value != 0) { Number16(value, destination); return destination + B(0x1F) * 2; }
        if (zeroDigit) { W(0x3000 + destination, 0x2480); return destination + 2; }
        // Max-HP/Ki routines format zero without the current-value shortcut.
        W(0, 0); W(3, 0); B(7, 0x9C); B(0x1F, 0);
        for (var i = 0; i < 4; i++) B(0xD6C + i, 0x80);
        Digits(3, destination); return destination;
    }

    private void Digits(int digit, int destination)
    {
        for (; digit >= 0; digit--)
        {
            B(0, B(0x1F) == 0 ? 0x80 : 0x7F);
            var value = B(0xD6C + digit); if (value == B(0)) continue;
            B(0x1F, B(0x1F) + 1); W(0x3000 + destination, 0x2400 | value); destination += 2;
            if ((digit & 1) != 0) B(0, 0x7F);
        }
    }
}
