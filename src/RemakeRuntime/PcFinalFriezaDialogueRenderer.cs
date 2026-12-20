namespace DbzLotss.RemakeRuntime;

// The final conversation uses the original combat-stage background and source
// center-slot Goku pose without constructing a battle, enemy or reward owner.
public static class PcFinalFriezaDialogueRenderer
{
    public static bool Active(PcSession game) => game.State.Phase == PcPhase.Field &&
        game.State.Story?.FinalFrieza?.Phase == PcFinalFriezaPhase.Introduction;

    public static byte[] Render(PcSession game)
    {
        if(!Active(game))throw new InvalidOperationException("No final Frieza conversation is active.");
        var art=game.Data.BattleUi!;var result=new byte[256*239*4];
        if(art.PlanningBackgrounds?.TryDraw(game,result)!=true)
        {
            var map=game.Data.Map(game.State.Map);
            var background=game.CombatBackgroundIndex(map.TerrainAt(game.State.X,game.State.Y));
            game.Content.Pixels(game.Data.BattleArtwork!.Backgrounds[background]).CopyTo(result,0);
        }
        var id=game.State.Party[0].Id;
        if(!art.PlanningActors.TryGetValue(id,out var actor)||PcPlanningFormation.BodyPosition(art,id,0) is not{} position)
            throw new InvalidDataException("Missing final Goku planning sprite.");
        for(int y=0;y<actor.Height;y++)for(int x=0;x<actor.Width;x++)
        {
            var dx=position.X+x;var dy=position.Y+y;var at=(y*actor.Width+x)*4;
            if((uint)dx<256&&(uint)dy<175&&actor.Pixels[at+3]!=0)
                actor.Pixels.AsSpan(at,4).CopyTo(result.AsSpan((dy*256+dx)*4,4));
        }
        // Source dialogue mode1 owns the lower strip instead of field tiles.
        result.AsSpan(175*256*4).Clear();
        for(int i=175*256*4+3;i<result.Length;i+=4)result[i]=255;
        return result;
    }

    internal static PcDialogueWindow CaptionWindow(PcSession game)
    {
        var pixels=new byte[256*239*4];var tiles=new ushort[1024];
        // Original unscrolled combat caption: frame at columns6..25.
        // Retain the entire lower row: surrounding3D40 tiles supply the
        // original33/49/82 backdrop behind the side portrait, not black.
        // Rasterize applies the standard one-scanline crop (top at175).
        for(int row=22;row<30;row++)
            game.Data.BattleUi!.CombatTiles.AsSpan(row*32,32).CopyTo(tiles.AsSpan(row*32,32));
        for(int i=175*256*4+3;i<pixels.Length;i+=4)pixels[i]=255;
        PcBattleUiRenderer.Rasterize(game.Data.BattleUi!,tiles,pixels);
        return new(1,64,191,pixels);
    }
}
