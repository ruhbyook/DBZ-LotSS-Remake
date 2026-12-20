using DbzLotss.RemakeRuntime;
using Raylib_cs;
namespace DbzLotss.RemakePc;
internal sealed partial class PcGameHost
{
    private bool UpdateSaiyanContact(PcFieldMenuInput? injected=null)
    {
        if(!session.SaiyanAmbushActive)return false;
        var input=injected??new PcFieldMenuInput(Confirm:Key(KeyboardKey.H),Cancel:Key(KeyboardKey.G));
        if(input.Confirm)session.ConfirmSaiyanAmbush();else if(input.Cancel)session.ConfirmSaiyanAmbush(cancel:true);
        if(injected is null)
        {
            debt=Math.Min(debt+Math.Min(Raylib.GetFrameTime(),.1)*(Held(KeyboardKey.Tab)?tabSpeed:1),.15);
            for(int i=0;debt>=1.0/60&&i<9&&session.SaiyanAmbushActive;i++){debt-=1.0/60;session.TickMotionAudioRelease();session.TickSaiyanAmbush();}
            if(!session.SaiyanAmbushActive)debt=0;
        }
        notice="";return true; // A/B cannot also select an ordinary order or advance the following story.
    }
}
