namespace DbzLotss.RemakeRuntime;

public static partial class PcFieldMenuRenderer
{
    private static bool TryComposeItems(PcSession game, byte[] field, PcFieldMenuView view,
        long frame, out byte[] output)
    {
        output = field;
        if (view.Page is not (PcFieldMenuPage.Items or PcFieldMenuPage.ItemDetail or
            PcFieldMenuPage.ItemTarget or PcFieldMenuPage.ItemDrop)) return false;
        if (view.Page == PcFieldMenuPage.ItemTarget && !game.ItemTargetsHand(view.Item) && RecoveryAvailable(game))
        {
            output = ComposeUseTarget(game, field, view.Targets[view.Cursor], cursor: true, itemSlot: view.Item, gift:view.Gift, giftFrame:frame, displayTargets:view.Targets);
            return true;
        }
        var art = game.Data.FieldMenuArtwork!;
        var text = game.Data.BattleUi!;
        output = view.Gift?field.ToArray():Compose(game, field, view with { Page = PcFieldMenuPage.Commands }, frame);
        var tiles = new ushort[1024];
        var first = view.Item / 8 * 8;
        var count = Math.Min(8, game.State.Inventory.Count - first);
        DrawWindow(tiles, art.Windows[11], Math.Max(4, count * 2 + 2));
        for (var row = 0; row < count; row++)
        {
            var item = game.State.Inventory[first + row];
            if (text.ItemLabels.TryGetValue(item.Id, out var label)) Put(tiles, 0x108 + row * 0x80, label);
        }
        if (count > 0)
        {
            var destination = art.Windows[11].Cursor + (view.Item - first) * 0x80;
            tiles[destination / 2] = CursorWord(frame);
        }
        var itemPortrait = count > 0 ? MergeItemPanels(game, view.Item, tiles) : null;
        var priorities = new byte[256 * 239];
        if (view.Page != PcFieldMenuPage.Items)
        {
            DrawWindow(tiles, art.Windows[14]);
            Merge(tiles, art.Templates[14]);
            var cursor = view.Page == PcFieldMenuPage.ItemDetail ? view.Cursor : view.Page == PcFieldMenuPage.ItemDrop ? 1 : 0;
            tiles[(art.Windows[14].Cursor + cursor * 0x80) / 2] = CursorWord(frame);
        }
        if (view.Page == PcFieldMenuPage.ItemTarget)
        {
            if (game.ItemTargetsHand(view.Item))
            {
                PcBattleUiRenderer.Rasterize(text, tiles, output, pixelPriorities: priorities);
                DrawBattleItemPortrait(itemPortrait, output, priorities);
                DrawCards(game, output);
                var card = view.Targets[view.Cursor];
                var cursor = new ushort[1024];
                cursor[(0x596 + card * 8) / 2] = (ushort)((frame & 8) == 0 ? 0x2D10 : 0x2D11);
                PcBattleUiRenderer.Rasterize(text, cursor, output);
                return true;
            }
            DrawWindow(tiles, art.Windows[20], view.Targets.Length * 2 + 3);
            for (var row = 0; row < view.Targets.Length; row++)
            {
                var index = view.Targets[row];
                if (index >= 0 && text.Labels.TryGetValue(game.State.Party[index].ToRecord(game.Data).OriginalRosterIndex, out var label))
                    Put(tiles, 0x108 + row * 0x80, label);
            }
            tiles[(art.Windows[20].Cursor + view.Cursor * 0x80) / 2] = CursorWord(frame);
        }
        if (view.Page == PcFieldMenuPage.ItemDrop)
        {
            // Script07 selects kind19; older intermediate art has its
            // byte-identical common window under kind06.
            var window = art.Windows.GetValueOrDefault(0x19, art.Windows[6]);
            DrawWindow(tiles, window);
            if (text.Labels.TryGetValue(0x20, out var question)) Put(tiles, 0x5E4, question);
            else DrawText(text, tiles, "Drop item?", 0x5E4);
            DrawText(text, tiles, "Yes", 0x672);
            DrawText(text, tiles, "No", 0x6F2);
            tiles[(window.Cursor + view.Cursor * 0x80) / 2] = CursorWord(frame);
        }
        PcBattleUiRenderer.Rasterize(text, tiles, output, pixelPriorities: priorities);
        DrawBattleItemPortrait(itemPortrait, output, priorities);
        return true;
    }

    private static byte[] ComposeCards(PcSession game, byte[] field, PcFieldMenuView view, long frame)
    {
        var output = Compose(game, field, view with { Page = PcFieldMenuPage.General,
            Cursor = view.GeneralCursor }, frame);
        DrawCards(game, output, view.CardsRevealed);
        return output;
    }

    private static void DrawCards(PcSession game, byte[] output, int faces = 5)
    {
        var bank = game.Data.BattleArtwork ?? throw new InvalidDataException("Original hand card artwork is unavailable.");
        var backs = new ushort[1024];
        for (var index = 0; index < game.State.Hand.Count; index++)
        {
            if (index >= faces && game.Data.BattleUi!.Resources.TryGetValue(0xFF29, out var back))
            {
                // 01:C163 lays out source cards at5D4, stepping8 bytes.
                for (var y = 0; y < back.Rows; y++)
                for (var x = 0; x < back.Columns; x++)
                    backs[(0x5D4 + index * 8) / 2 + y * 32 + x] = back.Words[y * back.Columns + x];
                continue;
            }
            var card = game.State.Hand[index];
            var id = bank.Cards[PcBattleArtwork.CardIndex(card.Attack, card.Defense, card.Style)];
            var pixels = game.Content.Pixels(id);
            for (var y = 0; y < bank.CardHeight; y++)
            for (var x = 0; x < bank.CardWidth; x++)
            {
                var left = 80 + index * 32 + x;
                var top = 183 + y;
                var at = (y * bank.CardWidth + x) * 4;
                if ((uint)left < 256 && (uint)top < 239 && pixels[at + 3] != 0)
                    pixels.AsSpan(at, 4).CopyTo(output.AsSpan((top * 256 + left) * 4, 4));
            }
        }
        PcBattleUiRenderer.Rasterize(game.Data.BattleUi!, backs, output);
    }

    private static ushort CursorWord(long frame) => (ushort)((frame & 8) == 0 ? 0x2927 : 0x2928);

    private static void Merge(ushort[] destination, ushort[] source)
    {
        for (var index = 0; index < destination.Length; index++)
            if (source[index] != 0) destination[index] = source[index];
    }

    private static void DrawText(PcBattleUiData art, ushort[] tiles, string text, int destination)
    {
        foreach (var ch in text)
        {
            var glyph = art.Glyphs.GetValueOrDefault(ch.ToString(), art.Glyphs["?"]);
            Put(tiles, destination, new[] { checked((byte)glyph) });
            destination += 2;
        }
    }
}
