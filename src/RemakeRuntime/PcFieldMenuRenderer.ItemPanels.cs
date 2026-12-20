namespace DbzLotss.RemakeRuntime;

public static partial class PcFieldMenuRenderer
{
    private static PcBattleUiSprite? MergeItemPanels(PcSession game, int slot, ushort[] tiles)
    {
        var art = game.Data.FieldMenuArtwork!.BattleItems;
        if (art is null) return null;
        var item = game.State.Inventory[slot].Id;
        if (!art.Items.TryGetValue(item, out var panel)) return null;
        // Source list02 draws0D/18 after the inventory and description window.
        // Keep the original parent planning words outside these new panels.
        Merge(tiles, panel.Description);
        Merge(tiles, panel.Preview);
        // SourceC535 has one ordinary battle item-attribute override.
        // Category markers otherwise use the actual carried record.
        var attributes = item == 0x1A && game.State.Battle?.Encounter == 5
            ? 0x84 : game.State.Inventory[slot].Attributes;
        // 01:C5AC independently tests each use-context bit, not80 as a gate.
        int[] categoryBits = [0x80, 0x40, 0x20];
        for (var index = 0; index < Math.Min(3, art.CategoryCursors.Length); index++)
            if ((attributes & categoryBits[index]) != 0) tiles[art.CategoryCursors[index] / 2] = 0x2927;
        Merge(tiles, art.Zeni);
        var glyphs = PcBattleUiNumbers.WordGlyphs(game.State.Zeni);
        for (var index = 0; index < 3; index++)
        {
            var digit = glyphs.Length - 3 + index;
            tiles[(0x4EA + index * 2) / 2] = (ushort)(0x2400 | (digit < 0 ? 0x80 : glyphs[digit]));
        }
        return panel.Portrait;
    }

    private static void DrawBattleItemPortrait(PcBattleUiSprite? portrait, byte[] pixels, byte[] priorities, int anchorX = 176, int anchorY = 47)
    {
        if (portrait is null) return;
        // Source0x90 loads item-family graphics. Actor portraits use another
        // pointer/palette table and cannot stand in for these source objects.
        var left = anchorX + portrait.OriginX;
        var top = anchorY + portrait.OriginY;
        for (var y = 0; y < portrait.Height; y++)
        for (var x = 0; x < portrait.Width; x++)
        {
            var source = y * portrait.Width + x;
            if (portrait.Pixels[source * 4 + 3] == 0 || (uint)(left + x) >= 256 || (uint)(top + y) >= 239) continue;
            var priority = portrait.Priority![source] switch { 3 => 2, 6 => 3, 9 => 6, 12 => 9, _ => 0 };
            var destination = (top + y) * 256 + left + x;
            if (priority <= priorities[destination]) continue;
            portrait.Pixels.AsSpan(source * 4, 4).CopyTo(pixels.AsSpan(destination * 4, 4));
            priorities[destination] = (byte)priority;
        }
    }
}
