using DbzLotss.RemakeRuntime;
using Raylib_cs;
namespace DbzLotss.RemakePc;
internal sealed partial class PcGameHost
{
    private bool UpdateOriginalGameOver()
    {
        if(!TryBeginOriginalGameOver())return false;
        if(Key(KeyboardKey.H))HandleGameOverKey(KeyboardKey.H);
        else if(Key(KeyboardKey.G))HandleGameOverKey(KeyboardKey.G);
        debt=Math.Min(debt+Math.Min(Raylib.GetFrameTime(),.1)*(Held(KeyboardKey.Tab)?tabSpeed:1),.15);
        for(var i=0;debt>=1.0/60&&i<9;i++){debt-=1.0/60;session.TickGameOver();}
        notice="";return true;
    }
    private bool TryBeginOriginalGameOver()
    {
        if(session.CanBeginGameOver){session.BeginGameOver();debt=battleClockDebt=0;}
        return session.GameOverActive;
    }
    private void ReturnToTitleFromGameOver()
    {
        if(title||!session.GameOverActive)return;
        title=true;paused=false;debt=battleClockDebt=0;
        ResetOrders();ResetAudio();controllerInput.Suspend();
        notice="F9: Load a saved game. The defeated game remains available for Save.";
    }
    private void HandleGameOverKey(KeyboardKey key)
    {
        // Source A7B9 has no A/B/Start exit. PC Title, Save and Load remain
        // explicit controls in the outer bar and their existing shortcuts.
        if(key==KeyboardKey.H)session.ConfirmGameOverWarning();
        else if(key==KeyboardKey.G)session.ConfirmGameOverWarning(cancel:true);
    }
    private void DrawOriginalGameOver()=>DrawGameScreen(session.RenderGameOver(OriginalBattleUiAvailable&&session.State.Battle is not null?OriginalBattleSelection():null));
}
