namespace DbzLotss.RemakeRuntime;

public readonly record struct PcSlotRow(string Summary, string Time, string Status);

public static partial class PcFieldMenuRenderer
{
    // Tile coordinates are shared with the host for mouse input.
    public const int SlotListTop = 4, SlotRowHeight = 4, SlotPromptTop = 24;

    public static byte[] RenderSlots(PcSession game, IReadOnlyList<PcSlotRow> rows, int selected,
        bool saving, bool confirming, bool accept, string hint, bool? campaignEndings = null)
    {
        var art = game.Data.BattleUi!;
        var pixels = new byte[256 * 239 * 4];
        for (int i = 0; i < pixels.Length; i += 4)
        {
            pixels[i] = 33; pixels[i + 1] = 49; pixels[i + 2] = 82; pixels[i + 3] = 255;
        }
        var tiles = new ushort[1024];
        void Window(int y, int height) => DrawWindow(tiles, new((32 * y + 1) * 2, 30, height, 0));
        void Label(int x, int y, string text, int limit)
        {
            var glyphs = text.Take(limit).Select(c => (byte)art.Glyphs.GetValueOrDefault(c.ToString(), 1)).ToArray();
            Put(tiles, (y * 32 + x) * 2, glyphs);
        }
        Window(1, 3);
        if (campaignEndings != null) Label(5, 2, campaignEndings.Value ? "Original game   END" : "Load mod save", 23);
        else Label(11, 2, saving ? "Save game" : "Load game", 10);
        for (int i = 0; i < rows.Count; i++)
        {
            int y = SlotListTop + i * SlotRowHeight;
            Window(y, SlotRowHeight);
            if (i == selected) tiles[(y + 1) * 32 + 3] = CursorWord(0);
            Label(4, y + 1, $"Slot {i + 1}", 6);
            Label(12, y + 1, rows[i].Summary, 17);
            Label(4, y + 2, rows[i].Time, 16);
            Label(21, y + 2, rows[i].Status, 8);
        }
        Window(SlotPromptTop, 5);
        if (confirming)
        {
            Label(4, 25, saving ? $"Overwrite slot {selected + 1}?" : $"Load slot {selected + 1} and lose", 25);
            if (!saving) Label(4, 26, "unsaved progress?", 25);
            Label(8, 27, "Cancel", 6);
            Label(20, 27, saving ? "Save" : "Load", 4);
            tiles[27 * 32 + (accept ? 19 : 7)] = CursorWord(0);
        }
        else
        {
            Label(4, 25, hint, 25);
            if (campaignEndings != null) Label(4, 27, campaignEndings.Value ? "Left or Right   Mod saves" : "Left or Right   END saves", 25);
            else Label(4, 27, saving ? "Shift F5  Export copy" : "Shift F9  Open file", 25);
        }
        PcBattleUiRenderer.Rasterize(art, tiles, pixels);
        return pixels;
    }
}
