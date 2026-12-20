namespace DbzLotss.RemakeRuntime;

public static partial class PcFieldMenuRenderer
{
    public static byte[] ComposeShop(PcSession game, byte[] field, long frame)
    {
        var shop = game.ShopPresentation ?? throw new InvalidOperationException("No merchant menu is open.");
        var text = game.Data.BattleUi!;
        var farewell = game.State.Dialogue?.RetainedShop is not null;
        var page = farewell ? game.VisibleDialoguePage ?? game.CurrentDialoguePage! : game.ShopDialoguePage;
        // The translated BUY row ends in padding spaces over the right border.
        // Keep its indentation and row positions without painting that padding.
        page = page with { Text = string.Join("\n", page.Text.Split('\n').Select(line => line.TrimEnd())) };
        var output = PcDialogueRenderer.ComposePage(game, field, page,
            displayFrame: frame, revealing: farewell && game.DialogueTextRevealing, continuation: farewell || shop.Mode != PcShopMode.Menu && shop.Prompt != PcShopPrompt.Again && shop.Prompt != PcShopPrompt.None);
        var tiles = new ushort[1024];
        bool priceEdge = false;
        // Source01:D5DE: balance label/number are beneath the merchant portrait.
        if (text.Labels.TryGetValue(0x0F, out var money)) Put(tiles, 0x646, money);
        Put(tiles, 0x6C8, PcBattleUiNumbers.PackedGlyphs(game.State.Zeni, 2, leadingZeros: true));
        // D5DE writes the P suffix in its own red palette.
        tiles[0x6CE / 2] = 0x288B;
        if (!farewell && (shop.Mode == PcShopMode.Menu || shop.Prompt == PcShopPrompt.Again))
        {
            var cursor = shop.Mode == PcShopMode.Menu ? 0x630 + shop.Cursor * 0x80 : 0x628 + shop.Choice * 0x80;
            tiles[cursor / 2] = CursorWord(frame);
        }
        if (shop.Mode != PcShopMode.Menu)
        {
            var entries = shop.Mode == PcShopMode.Buy ? game.ShopStock : game.ShopInventory;
            // Source03:A6FD chooses window3B;01:B317 supplies the six names.
            DrawWindow(tiles, new(0x8C, 20, 8, 0));
            int[] names = [0x110, 0x122, 0x190, 0x1A2, 0x210, 0x222];
            var first = shop.Cursor / 6 * 6;
            for (var row = 0; row < Math.Min(6, entries.Count - first); row++)
                if (text.ItemLabels.TryGetValue(entries[first + row].Item, out var label)) Put(tiles, names[row], label);
            if (entries.Count > 0)
            {
                tiles[names[shop.Cursor % 6] / 2 - 1] = CursorWord(frame);
                if (first > 0) tiles[0x9E / 2] = 0x2926;
                if (first + 6 < entries.Count) tiles[0x25E / 2] = 0x2913;
                var entry = entries[shop.Cursor];
                // The price uses the same resolved two-row source digits as
                // the original item preview, at the shop caller's3D0 position.
                if (game.Data.FieldMenuArtwork!.BattleItems?.Items.TryGetValue(entry.Item, out var panel) == true)
                {
                    for (var y = 0; y < 2; y++)
                    for (var x = 0; x < 4; x++)
                        tiles[0x3D0 / 2 + y * 32 + x] = panel.Preview[0x228 / 2 + y * 32 + x];
                    if (shop.Rows?.Any(r => r.Item == entry.Item) == true || PcModCard.Custom(entry.Item))
                    {
                        DrawShopPrice(tiles,entry.Price);
                        priceEdge = entry.Price >= 100;
                    }
                    var sprite = panel.Portrait;
                    var shifted = sprite with { OriginX = sprite.OriginX - 96, OriginY = sprite.OriginY + 56 };
                    DrawBattleItemPortrait(shifted, output, new byte[256 * 239]);
                }
            }
        }
        PcBattleUiRenderer.Rasterize(text, tiles, output);
        // The original hundreds column only has bordered glyphs for 1 and 2.
        // Retain the left border when drawing any three-digit shop price.
        if (priceEdge)
            for (int y = 120; y < 134; y++)
                output.AsSpan((119*256+64)*4,4).CopyTo(output.AsSpan((y*256+64)*4,4));
        return output;
    }

    internal static void DrawShopPrice(ushort[] tiles,int price,int start = 0x3D0/2)
    {
        for (int i=0, divisor=100; i<3; i++, divisor/=10)
        {
            int digit = price/divisor%10;
            int top = price < divisor && i < 2 ? 0x3560+i : digit == 0 ? 0x3562 : 0x3563+digit;
            tiles[start+i] = (ushort)top;
            tiles[start+32+i] = (ushort)(top switch
            {
                0x3560 or 0x3561 or 0x3562 or 0x356B => top | 0x8000,
                0x3569 => 0xB562,
                _ => top + 0x10
            });
        }
    }
}
