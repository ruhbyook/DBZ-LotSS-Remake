using DbzLotss.RemakeRuntime;
using Raylib_cs;
namespace DbzLotss.RemakePc;
internal sealed partial class PcGameHost
{
    private bool UpdateRaditzDialogue(OriginalBattleInput? injected=null)
    {
        if(!session.RaditzDialogueActive)return false;
        if(injected?.Confirm??Key(KeyboardKey.H))session.ConfirmRaditzDialogue();
        else if(injected?.Cancel??Key(KeyboardKey.G))session.ConfirmRaditzDialogue(cancel:true);
        debt=Math.Min(debt+(injected is null?Math.Min(Raylib.GetFrameTime(),.1)*(Held(KeyboardKey.Tab)?tabSpeed:1):1.0/60),.15);
        for(var i=0;debt>=1.0/60&&i<9&&session.RaditzDialogueActive;i++)
        {debt-=1.0/60;session.TickRaditzDialogue();}
        if(!session.RaditzDialogueActive){debt=0;ResetOriginalBattleUi();ResetOrders();}
        notice="";return true;
    }
}
