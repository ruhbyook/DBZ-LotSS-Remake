namespace DbzLotss.RemakeRuntime;

public static partial class PcFieldMenuRenderer
{
    // A PC save confirmation using the existing original bitmap font and border.
    // This is transient UI, never a dialogue/story owner or part of the saved game.
    public static byte[] ComposeSaveConfirmation(PcSession game, byte[] picture)
    {
        if (!Available(game) || picture.Length != 256 * 239 * 4) return picture;
        var tiles = new ushort[1024];
        DrawWindow(tiles, new PcBattleUiWindow((8 * 32 + 7) * 2, 18, 5, 0));
        const string text = "Game saved.";
        var glyphs = text.Select(c => checked((byte)game.Data.BattleUi!.Glyphs[c.ToString()])).ToArray();
        Put(tiles, (10 * 32 + 10) * 2, glyphs);
        var result = picture.ToArray();
        PcBattleUiRenderer.Rasterize(game.Data.BattleUi!, tiles, result);
        return result;
    }
}
