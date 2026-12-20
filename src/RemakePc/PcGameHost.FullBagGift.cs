using DbzLotss.RemakeRuntime;
using Raylib_cs;
namespace DbzLotss.RemakePc;
internal sealed partial class PcGameHost
{
    private bool UpdateFullBagGift(PcFieldMenuInput? injected=null,bool decline=false)
    {
        if(!session.FullBagGiftActive)return false;
        // Existing effect owners retain their A/animation clocks. Once they
        // finish, restore and commit the original pending gift exactly once.
        if(session.FullBagGiftUsing)return session.CompleteGiftItemUse();
        if(injected is null)
        {
            debt=Math.Min(debt+Math.Min(Raylib.GetFrameTime(),.1)*(Held(KeyboardKey.Tab)?tabSpeed:1),.15);
            for(var i=0;debt>=1.0/60&&i<9;i++){debt-=1.0/60;session.TickMotionAudioRelease();session.TickFullBagGift();}
        }
        var input=injected??new PcFieldMenuInput(Up:Key(KeyboardKey.Up)||Key(KeyboardKey.W),Down:Key(KeyboardKey.Down)||Key(KeyboardKey.S),
            Left:Key(KeyboardKey.Left)||Key(KeyboardKey.A),Right:Key(KeyboardKey.Right)||Key(KeyboardKey.D),Confirm:Key(KeyboardKey.H),Cancel:Key(KeyboardKey.G));
        var shortcut=decline||injected is null&&Key(KeyboardKey.I);
        var saved=session.Save();session.UpdateFullBagGift(input,shortcut);
        if(injected is null&&session.Save()!=saved)
        {if(input.Confirm||input.Cancel)AudioBattleMenu(2);else if(input.Up||input.Down||input.Left||input.Right)AudioBattleMenu(1);}
        return true; // Never pass gift acknowledgement into resumed dialogue.
    }
}
