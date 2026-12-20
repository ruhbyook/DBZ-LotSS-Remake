using System.Globalization;

namespace DbzLotss.RemakeRuntime;

public static partial class PcFieldMenuRenderer
{
    private static bool TryComposeParty(PcSession game, byte[] field, PcFieldMenuView view,
        long frame, out byte[] output)
    {
        output = field;
        if (view.Page is not (PcFieldMenuPage.StatusList or PcFieldMenuPage.StatusDetail or
            PcFieldMenuPage.OrderList or PcFieldMenuPage.OrderConfirm or PcFieldMenuPage.Text)) return false;
        var art = game.Data.FieldMenuArtwork!;
        var party = art.Party ?? throw new InvalidDataException("Missing original party menu artwork.");
        var text = game.Data.BattleUi!;
        if (view.Page is PcFieldMenuPage.StatusList or PcFieldMenuPage.StatusDetail)
        {
            // Scene03 Status enables BG1/BG3 only. The field BG2 plane
            // is absent, and its backdrop colour is cleared by00:9107.
            output = new byte[field.Length];
            for (var alpha = 3; alpha < output.Length; alpha += 4) output[alpha] = 255;
            var statusUi = party.Palette is null ? text : new PcBattleUiData { Font = text.Font, Palette = party.Palette };
            var tiles = view.Page == PcFieldMenuPage.StatusList ? party.Grid.ToArray() : party.Detail.ToArray();
            if (view.Page == PcFieldMenuPage.StatusList)
            {
                if (game.CustomParty)
                {
                    CustomStatusList(game, statusUi, text, view.Cursor, frame, output);
                    return true;
                }
                for (var index = 0; index < 9; index++)
                {
                    var ready = index < game.State.Party.Count &&
                        game.State.Party[index].ToRecord(game.Data).SlotFlags >= 192;
                    if (ready) PartyStats(game,tiles, game.State.Party[index], party.Numbers[index]);
                    // 01:90E8 redraws template13 after each cell's numbers.
                    // Vacant cells retain the source portrait-shaped black area.
                    var head = (party.Numbers[index] - 0x38) / 2;
                    for (var row = 0; row < 4; row++)
                    for (var column = 0; column < 4; column++)
                        tiles[head + row * 32 + column] = 0x2400;
                    // 01:90E8 uses template30/resource31 only for an occupied
                    // record with80 set and40 clear; a vacant cell is not KO.
                    if (index < game.State.Party.Count &&
                        (game.State.Party[index].ToRecord(game.Data).SlotFlags & 0xC0) == 0x80)
                        Merge(tiles, party.EmptyCells[index]);
                }
                tiles[party.GridCursors[view.Cursor] / 2] = CursorWord(frame);
                for (var index = 0; index < game.State.Party.Count; index++)
                    DrawPartyHead(game, index, output, party.Heads[index]);
                PcBattleUiRenderer.Rasterize(statusUi, tiles, output);
                return true;
            }
            var member = game.State.Party[view.Actor];
            var record = member.ToRecord(game.Data);
            if (record.SlotFlags >= 192) PartyStats(game,tiles, member, 0xCC);
            var title = text.Labels[record.OriginalRosterIndex];
            Put(tiles, 0x120, title);
            // 01:A976 appends241C after the actual roster-name byte count.
            tiles[(0x120 + title.Length * 2) / 2] = 0x241C;
            PartyByteNumber(tiles, record.PriorityValue, 0x310);
            PartyPackedNumber(tiles, member.Experience, 0x38C, 6, true);
            var next = game.CharacterTestInfo.Single(info => info.PartyIndex == view.Actor).NextLevelExperience;
            var remaining = next is not null && (record.OriginalRosterIndex < 8 || record.OriginalRosterIndex == 11 || record.OriginalRosterIndex >= 128)
                ? (next.Value - member.Experience) & 0xFFFFFF : 0;
            // 01:A88C/A934 always writes seven glyphs, including the zero
            // value when the original roster cannot advance another level.
            PartyPackedNumber(tiles, remaining, 0x48C, 6, true);
            if (record.StatusCounter >= 128) tiles[0xD6 / 2] = 0x2130;
            if ((record.SlotFlags & 32) != 0) tiles[0xD8 / 2] = 0x2132;
            Merge(tiles, party.Favorite[record.FavoriteCardStyle]);
            var skills = game.StatusSkills(view.Actor).ToArray();
            for (var index = 0; index < skills.Length; index++)
            {
                if (game.ModHero(view.Actor) != null)
                    Put(tiles, 0x3A2 + index * 0x80, game.SkillName(view.Actor, 0, index + 1)
                        .Select(c => (byte)text.Glyphs.GetValueOrDefault(c.ToString(), text.Glyphs["?"])).ToArray());
                else if (text.ActionLabels.TryGetValue(skills[index].Selector, out var label))
                    Put(tiles, 0x3A2 + index * 0x80, label);
            }
            if (skills.Length > 0)
            {
                var selected = Math.Clamp(view.Cursor, 0, skills.Length - 1);
                PartyDecimal(tiles, game.ModHero(view.Actor) != null ? game.SkillCost(view.Actor, 0, selected + 1) : game.Data.Combat.RawSelectorCosts[skills[selected].Selector], 0x2B4, 3);
                tiles[(party.SkillCursor + selected * 0x80) / 2] = CursorWord(frame);
            }
            DrawPartyHead(game, view.Actor, output, 0x58C);
            PcBattleUiRenderer.Rasterize(statusUi, tiles, output);
            return true;
        }

        output = view.Battle ? field.ToArray() :
            Compose(game, field, view with { Page = PcFieldMenuPage.General, Cursor = view.GeneralCursor }, frame);
        var overlay = new ushort[1024];
        if (view.Page == PcFieldMenuPage.Text)
        {
            DrawWindow(overlay, art.Windows[5]);
            Merge(overlay, art.Templates[5]);
            overlay[(art.Windows[5].Cursor + view.Cursor * 4) / 2] =
                (ushort)((frame & 8) == 0 ? 0x2929 : 0x292A);
        }
        else
        {
            DrawWindow(overlay, art.Windows[2], game.State.Party.Count * 2 + 2);
            DrawWindow(overlay, art.Windows[3], game.State.Party.Count * 2 + 2);
            for (var index = 0; index < game.State.Party.Count; index++)
            {
                if (!view.Order.Contains(index))
                    Put(overlay, 0x108 + index * 0x80, text.Labels[game.State.Party[index].ToRecord(game.Data).OriginalRosterIndex]);
                overlay[(0x12A + index * 0x80) / 2] = (ushort)(0x2481 + index);
            }
            var displayOrder = view.DisplayOrder ?? view.Order;
            for (var index = 0; index < displayOrder.Length; index++)
                Put(overlay, 0x12C + index * 0x80,
                    text.Labels[game.State.Party[displayOrder[index]].ToRecord(game.Data).OriginalRosterIndex]);
            foreach (var row in view.ErasedOrderInitials)
            {
                if ((uint)row >= displayOrder.Length) continue;
                overlay[(0x12C + row * 0x80) / 2] = 0x2401;
                overlay[(0x0EC + row * 0x80) / 2] = 0x2401;
            }
            if (view.Page == PcFieldMenuPage.OrderConfirm)
            {
                Merge(overlay, party.OrderConfirmation);
                overlay[(art.Windows[4].Cursor + view.Cursor * 0x80) / 2] = CursorWord(frame);
            }
            else overlay[(art.Windows[2].Cursor + view.Cursor * 0x80) / 2] = CursorWord(frame);
        }
        PcBattleUiRenderer.Rasterize(text, overlay, output);
        return true;
    }

    private static void CustomStatusList(PcSession game, PcBattleUiData palette, PcBattleUiData text,
        int cursor, long frame, byte[] output)
    {
        var party = game.State.Party;
        var tiles = new ushort[1024];
        int top = (29 - (party.Count + 2) / 3 * 7 - 6) / 2;
        int left = (32 - Math.Min(3, party.Count) * 10) / 2;
        int At(int x, int y) => 2 * ((y + top) * 32 + x);
        int Cell(int i) => At(left + i % 3 * 10, i / 3 * 7);
        for (int i = 0; i < party.Count; i++)
        {
            var member = party[i];
            int cell = Cell(i);
            DrawWindow(tiles, new(cell, 10, 7, 0));
            if (cursor == i) tiles[(cell + 0x42) / 2] = CursorWord(frame);
            var name = text.Labels[member.ToRecord(game.Data).OriginalRosterIndex];
            Put(tiles, cell + 0x44, name.AsSpan(0, Math.Min(7, name.Length)));
            DrawText(text, tiles, "Lv" + member.Level, cell + 0x8A);
            DrawText(text, tiles, "HP", cell + 0x10A);
            DrawText(text, tiles, member.Hp == 0 ? "KO" : member.Hp.ToString(CultureInfo.InvariantCulture), cell + 0x14A);
        }

        // Full values fit here, including powers that need eight or more digits.
        var selected = party[Math.Clamp(cursor, 0, party.Count - 1)];
        int info = At(1, (party.Count + 2) / 3 * 7);
        DrawWindow(tiles, new(info, 30, 6, 0));
        Put(tiles, info + 0x84, text.Labels[selected.ToRecord(game.Data).OriginalRosterIndex]);
        DrawText(text, tiles, $"BP {selected.Bp}", info + 0x9E);
        DrawText(text, tiles, $"HP {selected.Hp}/{selected.MaxHp}", info + 0x104);
        DrawText(text, tiles, $"KI {selected.Ki}/{selected.MaxKi}", info + 0x11E);
        PcBattleUiRenderer.Rasterize(palette, tiles, output);
        for (int i = 0; i < party.Count; i++) DrawPartyHead(game, i, output, Cell(i) + 0x82);
    }

    private static void PartyStats(PcSession game,ushort[] tiles, PcFighter actor, int destination)
    {
        PartyByteNumber(tiles, unchecked((byte)actor.Level), destination);
        PartyWordNumber(tiles, unchecked((ushort)actor.Hp), destination + 0x80);
        tiles[(destination + 0xC0) / 2] = 0x248F;
        if (actor.MaxHp != 0) PartyWordNumber(tiles, unchecked((ushort)actor.MaxHp), destination + 0xC2);
        var ki = unchecked((ushort)actor.Ki);
        PartyWordNumber(tiles, ki, destination + 0x140);
        // Source01:92FB uses the numeric magnitude even when Number16's
        // packed counters wrap to fewer visible glyphs.
        var digits = ki < 10 ? 1 : ki < 100 ? 2 : ki < 1000 ? 3 : 4;
        var slash = destination + 0x140 + digits * 2;
        tiles[slash / 2] = 0x248F;
        if (actor.MaxKi != 0) PartyWordNumber(tiles, unchecked((ushort)actor.MaxKi), slash + 2);
        if(game.Content.ModStory!=null && actor.Bp>9999999)
            Put(tiles,destination+0x180,PcBattleUiNumbers.CompactPower(actor.Bp).Select(c=>(byte)game.Data.BattleUi!.Glyphs[c.ToString()]).ToArray());
        else PartyPackedNumber(tiles, actor.Bp, destination + 0x180, 6, false);
    }

    // Number16's byte counters wrap even for retained diagnostic high stats.
    private static int PartyWordNumber(ushort[] tiles, ushort value, int destination)
    {
        if (value == 0) { tiles[destination / 2] = 0x2480; return destination + 2; }
        byte high = 0;
        byte low = 0;
        while (value >= 1000)
        {
            value -= 1000;
            high = unchecked((byte)(high + 16));
            if (high == 0) break;
        }
        while (value >= 100)
        {
            value -= 100;
            high = unchecked((byte)(high + 1));
            if (high == 0) break;
        }
        var remainder = (byte)value;
        while (remainder >= 10)
        {
            remainder -= 10;
            low = unchecked((byte)(low + 16));
            if (low == 0) break;
        }
        low |= remainder;
        int[] digits = [high >> 4, high & 15, low >> 4, low & 15];
        var started = false;
        foreach (var digit in digits)
        {
            if (!started && digit == 0) continue;
            started = true;
            tiles[destination / 2] = (ushort)(0x2480 | digit);
            destination += 2;
        }
        return destination;
    }

    private static void PartyByteNumber(ushort[] tiles,byte value,int destination)
    {
        foreach(var glyph in PcBattleUiNumbers.ByteGlyphs(value))
        {tiles[destination/2]=(ushort)(0x2400|glyph);destination+=2;}
    }

    private static void PartyPackedNumber(ushort[] tiles,long value,int destination,int lastDigit,bool leadingZeros)
    {
        foreach(var glyph in PcBattleUiNumbers.PackedGlyphs(unchecked((int)value),lastDigit,leadingZeros))
        {tiles[destination/2]=(ushort)(0x2400|glyph);destination+=2;}
    }

    private static void PartyDecimal(ushort[] tiles, long value, int destination, int digits = 0)
    {
        foreach (var digit in value.ToString(CultureInfo.InvariantCulture).PadLeft(digits, '0'))
        {
            tiles[destination / 2] = (ushort)(0x2480 | digit - '0');
            destination += 2;
        }
    }

    private static void DrawPartyHead(PcSession game, int index, byte[] output, int destination)
    {
        var art = game.Data.FieldMenuArtwork!;
        var actor = game.State.Party[index];
        if (game.DrawModPortrait(output, index, destination / 2 % 32 * 8, destination / 64 * 8 - 1)) return;
        var pixels = art.PortraitIndices[actor.Id];
        var flags = actor.ToRecord(game.Data).SlotFlags;
        var style = art.PortraitStyles[(flags & 2) != 0 ? 15 : actor.Curve ?? 0] >> 10 & 7;
        var custom = style == 5 ? art.ActorPalettes[actor.Id] : null;
        var left = destination / 2 % 32 * 8;
        var top = destination / 2 / 32 * 8 - 1;
        for (var y = 0; y < 32; y++)
        for (var x = 0; x < 32; x++)
        {
            var color = pixels[y * 32 + x];
            if (color == 0) continue;
            var rgb = custom is null ? art.PortraitPalette[(style - 6) * 16 + color] : custom[color];
            var at = ((top + y) * 256 + left + x) * 4;
            for (var channel = 0; channel < 3; channel++)
            {
                var value = rgb >> (channel * 5) & 31;
                output[at + channel] = (byte)(value << 3 | value >> 2);
            }
            output[at + 3] = 255;
        }
    }
}
