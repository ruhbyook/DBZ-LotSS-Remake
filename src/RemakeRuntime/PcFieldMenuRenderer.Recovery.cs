namespace DbzLotss.RemakeRuntime;

public static partial class PcFieldMenuRenderer
{
    public static bool RecoveryAvailable(PcSession game) => Available(game) &&
        game.Data.FieldMenuArtwork!.RecoveryTemplate is { Length: 1024 } &&
        game.Data.FieldMenuArtwork.Windows.ContainsKey(0x15);

    private static byte[] ComposeRecovery(PcSession game, byte[] field)
    {
        var owner = game.State.Story?.Recovery ?? throw new InvalidOperationException("No saved field recovery is active.");
        var target = owner.Targets[owner.Cursor];
        // Group Shenron recovery retains its original physical-record sequence.
        var rows=owner.Item==14?null:Enumerable.Range(0,game.State.Party.Count).Where(i=>game.State.Party[i] is{Hp:>0,Unavailable:false,BattlePresent:true}).ToArray();
        return ComposeUseTarget(game, field, target.Index, cursor: false, itemSlot: owner.Slot, gift:game.FullBagGiftUsing,displayTargets:rows);
    }

    // 01:AA18 roster + the target panel prepared by the retained field-use
    // schedule. Live values are read from the saved recovery's physical rows.
    private static byte[] ComposeUseTarget(PcSession game, byte[] field, int target, bool cursor, int itemSlot = -1, bool battleItem = false, bool gift = false, long? giftFrame = null, IReadOnlyList<int>? displayTargets = null)
    {
        var art = game.Data.FieldMenuArtwork!;
        var text = game.Data.BattleUi!;
        if (art.RecoveryTemplate is not { Length: 1024 })
            throw new InvalidDataException("Original item target artwork is unavailable.");
        var hasItem = itemSlot >= 0 && itemSlot < game.State.Inventory.Count &&
            art.Windows.ContainsKey(0x16) && art.BattleItems?.Items.ContainsKey(game.State.Inventory[itemSlot].Id) == true;
        var result = hasItem && !battleItem && !gift ? Compose(game, field, new(PcFieldMenuPage.Commands)
            { RootCursor = game.FieldCommands.ToList().IndexOf(PcFieldCommand.Items) }, game.FrameCounter) : field.ToArray();
        var tiles = new ushort[1024];
        PcBattleUiSprite? itemPortrait = null;
        if (hasItem)
        {
            itemPortrait = MergeItemPanels(game, itemSlot, tiles);
            DrawWindow(tiles, art.Windows[0x16]);
            // Original command16 relocates the native4x6 item/price area
            // from0128 to05C8. The source object anchorB030 becomes30C8.
            var preview = art.BattleItems!.Items[game.State.Inventory[itemSlot].Id].Preview;
            for (var y = 0; y < 6; y++)
            for (var x = 0; x < 4; x++)
            {
                var word = preview[0x128 / 2 + y * 32 + x];
                if (word != 0) tiles[0x5C8 / 2 + y * 32 + x] = word;
            }
        }
        // Selection rows are compact, while their identities remain physical
        // party indexes for item effects, portraits and saved battle orders.
        var rows=displayTargets?.ToArray()??Enumerable.Range(0,game.State.Party.Count).ToArray();
        if(rows.Length==0||rows.Distinct().Count()!=rows.Length||rows.Any(i=>(uint)i>=game.State.Party.Count)||
            !rows.Contains(target))throw new InvalidDataException("Invalid displayed item target roster.");
        int offset = game.CustomParty ? 2 : 0;
        var roster = art.Windows[0x14];
        DrawWindow(tiles, roster with { Destination = roster.Destination - offset, Width = roster.Width + offset / 2 }, rows.Length * 2 + 2);
        DrawWindow(tiles, art.Windows[0x15]);
        Merge(tiles, art.RecoveryTemplate);
        if (text.Labels.TryGetValue(0x17, out var heading)) Put(tiles, 0xD6, heading);
        for (var index = 0; index < rows.Length; index++)
        {
            var member = game.State.Party[rows[index]];
            var row = 0x108 + index * 0x80;
            if (text.Labels.TryGetValue(member.ToRecord(game.Data).OriginalRosterIndex, out var label))
                Put(tiles, row - offset, label);
            SourceNumber(tiles, unchecked((ushort)member.Hp), row + 0x0E);
            SourceNumber(tiles, unchecked((ushort)member.Ki), row + 0x18);
        }
        if ((uint)target >= game.State.Party.Count) throw new InvalidDataException("Invalid item target row.");
        var actor = game.State.Party[target];
        if (cursor) tiles[(roster.Cursor - offset + Array.IndexOf(rows,target) * 0x80) / 2] = CursorWord(giftFrame??game.FrameCounter);
        tiles[0x12C / 2] = (ushort)(0x2480 | actor.Level / 10);
        tiles[0x12E / 2] = (ushort)(0x2480 | actor.Level % 10);
        SourceNumber(tiles, unchecked((ushort)actor.Hp), 0x1EC);
        tiles[0x22C / 2] = 0x248F;
        SourceNumber(tiles, unchecked((ushort)actor.MaxHp), 0x22E);
        SourceNumber(tiles, unchecked((ushort)actor.Ki), 0x2AC);
        var slash = 0x2AC + (actor.Ki < 10 ? 1 : actor.Ki < 100 ? 2 : actor.Ki < 1000 ? 3 : 4) * 2;
        tiles[slash / 2] = 0x248F;
        SourceNumber(tiles, unchecked((ushort)actor.MaxKi), slash + 2);
        // 01:C02F reads all three BP bytes and calls the packed BP formatter.
        if (game.Content.ModStory != null && actor.Bp > 9999999)
            DrawText(text, tiles, PcBattleUiNumbers.CompactPower(actor.Bp), 0x32C);
        else PartyPackedNumber(tiles, actor.Bp, 0x32C, 6, false);
        DrawUsePortrait(game, art, target, result);
        var priorities = new byte[256 * 239];
        PcBattleUiRenderer.Rasterize(text, tiles, result, pixelPriorities: priorities);
        if (hasItem) DrawBattleItemPortrait(itemPortrait, result, priorities, anchorX: 48, anchorY: 199);
        return result;
    }

    private static void DrawUsePortrait(PcSession game, PcFieldMenuArtwork art, int target, byte[] result)
    {
        var actor = game.State.Party[target];
        if (game.DrawModPortrait(result, target, 208, 15)) return;
        var pixels = art.PortraitIndices[actor.Id];
        var style = (actor.ToRecord(game.Data).SlotFlags & 2) != 0 ? 15 : actor.Curve ?? 0;
        var palette = art.PortraitStyles[style] >> 10 & 7;
        var colors = palette == 5 ? art.ActorPalettes[actor.Id] : art.PortraitPalette;
        var offset = palette == 5 ? 0 : (palette - 6) * 16;
        for (var y = 0; y < 32; y++)
        for (var x = 0; x < 32; x++)
        {
            var color = pixels[y * 32 + x];
            if (color == 0) continue;
            var rgb = colors[offset + color];
            var at = ((15 + y) * 256 + 208 + x) * 4;
            for (var channel = 0; channel < 3; channel++)
            {
                var value = rgb >> (channel * 5) & 31;
                result[at + channel] = (byte)(value << 3 | value >> 2);
            }
            result[at + 3] = 255;
        }
    }

    // Same byte-counter wrapping as OriginalPlanningMenuArtwork.Number16.
    // Diagnostic high stats therefore use the source formatter as well.
    private static void SourceNumber(ushort[] tiles, ushort value, int destination)
    {
        if (value == 0) { tiles[destination / 2] = 0x2480; return; }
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
    }
}
