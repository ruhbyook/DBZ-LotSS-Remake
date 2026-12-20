using DbzLotss.RemakeRuntime;
using Raylib_cs;
namespace DbzLotss.RemakePc;
internal sealed partial class PcGameHost
{
    private bool UpdateItemActivation()
    {
        if(!session.ItemActivationActive)return false;
        debt=Math.Min(debt+Math.Min(Raylib.GetFrameTime(),.1)*(Held(KeyboardKey.Tab)?tabSpeed:1),.15);
        for(var i=0;debt>=1.0/60&&i<9;i++){debt-=1.0/60;session.TickItemActivation();}
        if(Key(KeyboardKey.H))session.ConfirmItemActivation();
        else if(Key(KeyboardKey.G))session.CancelItemActivation();
        notice="";return true;
    }
    private void DrawItemActivation()
    {
        var frame=session.State.Phase==PcPhase.Field?PcFieldRenderer.RenderMenu(session):
            PcBattleUiRenderer.Render(session,OriginalBattleSelection());
        DrawGameScreen(PcFieldMenuRenderer.ComposeItemActivation(session,frame));
    }
}
