using DbzLotss.RemakeRuntime;
using Raylib_cs;
namespace DbzLotss.RemakePc;
internal sealed partial class PcGameHost
{
    private bool UpdateHandChange()
    {
        if(session.State.HandChange is not{} owner)return false;
        debt=Math.Min(debt+Math.Min(Raylib.GetFrameTime(),.1)*(Held(KeyboardKey.Tab)?tabSpeed:1),.15);
        for(var i=0;debt>=1.0/60&&i<9&&session.HandChangeActive;i++)
        {debt-=1.0/60;session.TickHandChange();}
        if(!session.HandChangeActive)
        {
            debt=0;ResumeHandChangeParent(owner);
        }
        notice="";return true;
    }
    private void ResumeHandChangeParent(PcHandChange owner)
    {
            if(owner.PorungaWish&&session.CanUsePorunga(owner.Slot))
            {
                originalBattleItems=new(session,owner.Slot,resetClock:false);originalBattleItems.ResumePorungaWishes();
                battleItemsOpen=true;
            }
    }
    private void DrawHandChange()
    {
        var frame=session.State.Phase==PcPhase.Field?PcFieldRenderer.RenderMenu(session):
            PcBattleUiRenderer.Render(session,OriginalBattleSelection());
        DrawGameScreen(PcFieldMenuRenderer.ComposeHandChange(session,frame));
    }
}
