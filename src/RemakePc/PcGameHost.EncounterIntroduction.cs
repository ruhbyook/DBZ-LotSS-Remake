using Raylib_cs;
namespace DbzLotss.RemakePc;
internal sealed partial class PcGameHost
{
    private bool UpdateEncounterIntroduction(bool? confirm=null,bool? cancel=null)
    {
        if(!session.EncounterIntroductionActive)return false;
        if(confirm is null&&cancel is null)
            AdvanceEncounterIntroductionClock(Raylib.GetFrameTime(),Held(KeyboardKey.Tab)?tabSpeed:1);
        // Both source A and B advance a completed caption. A reveal press
        // accelerates only that page and cannot confirm its end as well.
        if(session.EncounterIntroductionActive&&((confirm??Key(KeyboardKey.H))||(cancel??Key(KeyboardKey.G))))
        {var acknowledged=session.EncounterIntroductionReady;session.ConfirmEncounterIntroduction();if(acknowledged&&confirm is null&&cancel is null)AudioBattleMenu(2);}
        return true;
    }
    private void AdvanceEncounterIntroductionClock(double elapsed,double speed)
    {
        debt=Math.Min(debt+Math.Min(elapsed,.1)*speed,.15);
        for(var i=0;debt>=1.0/60&&i<9&&session.EncounterIntroductionActive;i++)
        {debt-=1.0/60;session.TickMotionAudioRelease();session.TickEncounterIntroduction();}
    }
}
