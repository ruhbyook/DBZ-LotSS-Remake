namespace DbzLotss.RemakeRuntime;
public static partial class PcFieldMenuRenderer
{
    internal static void OverlayRetainedFieldLayers(PcSession game,byte[] field,int width,int height)
    {
        if(!Available(game)||!PcFieldPresentation.Portraits(game))return;
        var layer=new byte[256*239*4];DrawPortraits(game,game.Data.FieldMenuArtwork!,layer);
        if(PcFieldPresentation.Escape(game))DrawRetainedEscapeCard(game,layer);
        for(int y=0;y<Math.Min(height,239);y++)for(int x=0;x<Math.Min(width,256);x++)
        {
            var src=(y*256+x)*4;if(layer[src+3]==0)continue;
            layer.AsSpan(src,4).CopyTo(field.AsSpan((y*width+x)*4,4));
        }
    }
    private static void DrawRetainedEscapeCard(PcSession game,byte[] layer)
    {
        var art=game.Data.FieldMenuArtwork!;
        if(!art.Windows.TryGetValue(0x16,out var window)||art.BattleItems?.Items.TryGetValue(22,out var panel)!=true)return;
        // EBA1 consumes/compacts the record without clearing its already
        // prepared window16 (D66=16hex,D02=30C8 in retained source frames).
        // Script48 field reconstruction removes this lower used-card area.
        var tiles=new ushort[1024];DrawWindow(tiles,window);
        for(int y=0;y<6;y++)for(int x=0;x<4;x++)
        {
            var word=panel.Preview[0x128/2+y*32+x];if(word!=0)tiles[0x5C8/2+y*32+x]=word;
        }
        var priorities=new byte[256*239];PcBattleUiRenderer.Rasterize(game.Data.BattleUi!,tiles,layer,pixelPriorities:priorities);
        DrawBattleItemPortrait(panel.Portrait,layer,priorities,anchorX:48,anchorY:199);
    }
}
