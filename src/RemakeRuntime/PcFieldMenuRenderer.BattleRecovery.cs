namespace DbzLotss.RemakeRuntime;
public static partial class PcFieldMenuRenderer
{
    public static byte[] RenderBattleRecovery(PcSession game,PcBattleUiSelection parent)
    {
        var n=game.State.BattleRecovery??throw new InvalidOperationException("No battle item recovery is active.");
        if(n.Item is 5 or 6)return PcBattleUiRenderer.Render(game,parent with{Mode=PcBattleUiMode.Commands,Player=n.Target,EnemyInfo=false,PartyMenu=null});
        if(game.RenderBattleRecoveryGraphics() is{} native)return native;
        var index=n.Targets[n.Cursor];
        var frame=PcBattleUiRenderer.Render(game,parent with{Mode=PcBattleUiMode.Commands,Player=index,EnemyInfo=false,PartyMenu=null});
        var rows=Enumerable.Range(0,game.State.Party.Count).Where(i=>game.State.Party[i] is{Hp:>0,Unavailable:false,BattlePresent:true}).ToArray();
        return ComposeUseTarget(game,frame,index,cursor:false,itemSlot:n.Slot,battleItem:true,displayTargets:rows);
    }
}
