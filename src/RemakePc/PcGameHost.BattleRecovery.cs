using DbzLotss.RemakeRuntime;
using Raylib_cs;
namespace DbzLotss.RemakePc;
internal sealed partial class PcGameHost
{
    private bool UpdateBattleRecovery()
    {
        if(!session.BattleRecoveryActive)return false;
        if(session.BattlePowerItemWaiting)
        {
            foreach(var key in new[]{KeyboardKey.H,KeyboardKey.G,KeyboardKey.T,KeyboardKey.Y,KeyboardKey.Up,KeyboardKey.Down,KeyboardKey.Left,KeyboardKey.Right,KeyboardKey.W,KeyboardKey.A,KeyboardKey.S,KeyboardKey.D})
                if(Key(key)){HandleBattleRecoveryKey(key);break;}
        }
        else if(Key(KeyboardKey.H))HandleBattleRecoveryKey(KeyboardKey.H);
        else if(Key(KeyboardKey.G))HandleBattleRecoveryKey(KeyboardKey.G);
        debt=Math.Min(debt+Math.Min(Raylib.GetFrameTime(),.1)*(Held(KeyboardKey.Tab)?tabSpeed:1),.15);
        for(var i=0;debt>=1.0/60&&i<9&&session.BattleRecoveryActive;i++)
        {
            debt-=1.0/60;session.TickBattleRecovery();
        }
        if(!session.BattleRecoveryActive)debt=0;
        notice="";return true;
    }
    private void HandleBattleRecoveryKey(KeyboardKey key)
    {
        if(session.BattlePowerItemWaiting)session.ConfirmBattleRecovery();
        else if(key==KeyboardKey.H)session.ConfirmBattleRecovery();
        else if(key==KeyboardKey.G)session.ConfirmBattleRecovery(cancel:true);
    }
    private void DrawBattleRecovery()=>DrawGameScreen(PcFieldMenuRenderer.RenderBattleRecovery(session,OriginalBattleSelection()));
}
