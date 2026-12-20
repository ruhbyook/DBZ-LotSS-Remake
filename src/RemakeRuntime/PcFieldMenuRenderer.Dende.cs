namespace DbzLotss.RemakeRuntime;

public static partial class PcFieldMenuRenderer
{
    public static byte[] ComposeDendeRecovery(PcSession game, byte[] frame, int caster, int target, bool cursor)
    {
        var rows=cursor?game.DendeRecoveryTargets(caster).ToArray():Enumerable.Range(0,game.State.Party.Count).Where(i=>game.State.Party[i] is{Hp:>0,Unavailable:false,BattlePresent:true}).ToArray();
        var result = ComposeUseTarget(game, frame, target, cursor, displayTargets:rows);
        var art = game.Data.FieldMenuArtwork!;
        var text = game.Data.BattleUi!;
        var tiles = new ushort[1024];
        // Source schedule06 (02:E394) draws14/15/16. The lower message
        // window36 remains, with the prompt cleared during target selection.
        DrawWindow(tiles, art.Windows[0x36]);
        DrawWindow(tiles, art.Windows[0x16]);
        for (var y = 0; y < 4; y++)
        for (var x = 0; x < 4; x++) tiles[(0x5C8 + y * 64 + x * 2) / 2] = 0x2400;
        var fighter = game.State.Party[caster];
        // 01:A0D1 requests the selected caster's card at06C8, style06CA.
        Stamp(0xFF2C, 0x6C8);
        Stamp(0xFF20 + fighter.ToRecord(game.Data).FavoriteCardStyle, 0x6CA);
        PcBattleUiRenderer.Rasterize(text, tiles, result);
        var portrait = text.Portraits[fighter.Id];
        var left = 48 + portrait.OriginX;
        var top = 199 + portrait.OriginY;
        for (var y = 0; y < portrait.Height; y++)
        for (var x = 0; x < portrait.Width; x++)
        {
            var source = (y * portrait.Width + x) * 4;
            var px = left + x; var py = top + y;
            if (portrait.Pixels[source + 3] == 0 || (uint)px >= 256 || (uint)py >= 239) continue;
            portrait.Pixels.AsSpan(source, 4).CopyTo(result.AsSpan((py * 256 + px) * 4, 4));
        }
        return result;

        void Stamp(int id, int destination)
        {
            var resource = text.Resources[id];
            for (var y = 0; y < resource.Rows; y++)
            for (var x = 0; x < resource.Columns; x++)
                tiles[(destination + y * 64 + x * 2) / 2] = resource.Words[y * resource.Columns + x];
        }
    }
}
