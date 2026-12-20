namespace DbzLotss.RemakeRuntime;
public static partial class PcBattleUiRenderer
{
    private static void SaiyanContactCaption(PcSession game,ushort[] tiles)
    {
        var n=game.State.Story!.Saiyan!.Contact!;var page=game.Data.BattleUi!.SaiyanContact!;
        for(int i=0;i<tiles.Length;i++)if(page.Border[i]!=0)tiles[i]=page.Border[i];
        foreach(var step in page.Steps.Take(n.Closing?0:n.Cursor))foreach(var write in step.Writes)tiles[write.Tile]=write.Word;
        if(game.SaiyanAmbushCaptionReady)tiles[page.Continuation/2]=(ushort)((game.State.Ticks&8)==0?0x2929:0x292A);
    }
}
