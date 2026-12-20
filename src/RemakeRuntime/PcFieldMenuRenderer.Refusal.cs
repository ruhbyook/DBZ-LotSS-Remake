namespace DbzLotss.RemakeRuntime;

public static partial class PcFieldMenuRenderer
{
    public static bool RefusalAvailable(PcSession game, int template)
    {
        if (!Available(game)) return false;
        var art = game.Data.FieldMenuArtwork!;
        if (template == 0x2C) return art.Windows.ContainsKey(0x2C) &&
            new[] { 0x21, 0x22, 0x23 }.All(game.Data.BattleUi!.Labels.ContainsKey);
        return template is 0x32 or 0x33 or 0x34 && art.Templates.ContainsKey(template) &&
            art.Windows.ContainsKey(template is 0x32 or 0x33 ? 0x1A : 0x1B);
    }

    public static byte[] Compose(PcSession game, byte[] field, PcFieldMenuView view, long displayFrame) =>
        ComposeRefusal(game, ComposeCore(game, field, view with { RefusalTemplate = null }, displayFrame), view.RefusalTemplate);

    public static byte[] ComposeBattleItems(PcSession game, byte[] frame, PcBattleItemMenuView view) =>
        ComposeRefusal(game, ComposeBattleItemsCore(game, frame, view with { RefusalTemplate = null }), view.RefusalTemplate, view.Target);

    private static byte[] ComposeRefusal(PcSession game, byte[] frame, int? template, int target = -1)
    {
        if (template is not { } selected || !RefusalAvailable(game, selected)) return frame;
        var art = game.Data.FieldMenuArtwork!;
        var tiles = selected == 0x2C ? new ushort[1024] : art.Templates[selected];
        if (selected == 0x2C)
        {
            if ((uint)target >= game.State.Party.Count)
                throw new InvalidDataException("Invalid repeated BP-card refusal target.");
            DrawWindow(tiles, art.Windows[0x2C]);
            // 01:B0A0 appends labels22, selected physical-row roster name,
            // then23 at04A0, followed by fixed label21 at052C.
            var labels = game.Data.BattleUi!.Labels;
            var name = game.State.Party[target].ToRecord(game.Data).OriginalRosterIndex;
            var destination = 0x04A0;
            foreach (var id in new[] { 0x22, (int)name, 0x23 })
            {
                Put(tiles, destination, labels[id]);
                destination += labels[id].Length * 2;
            }
            Put(tiles, 0x052C, labels[0x21]);
        }
        // Original source windows/glyphs; no replacement English or changes
        // to the menu beneath the modal. Acknowledgement retains its cursor.
        var result = frame.ToArray();
        PcBattleUiRenderer.Rasterize(game.Data.BattleUi!, tiles, result);
        return result;
    }
}
