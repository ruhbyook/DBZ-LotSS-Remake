namespace DbzLotss.RemakePc;

internal sealed partial class PcGameHost
{
    private void UpdateNamekStoryWaitInput(bool confirm,double elapsed,bool fastForward,bool cancel=false)
    {
        if(!session.NamekStoryConfirmation)throw new InvalidOperationException("No story page awaits input.");
        if(elapsed<0)throw new ArgumentOutOfRangeException(nameof(elapsed));
        if(session.NamekStoryWaitAnimating)
        {
            debt=Math.Min(debt+Math.Min(elapsed,.1)*(fastForward?tabSpeed:1),.15);
            for(var i=0;debt>=1.0/60&&i<9&&session.NamekStoryWaitAnimating;i++)
            {debt-=1.0/60;session.TickNamekStoryWait();}
        }
        else debt=0;
        if(confirm||cancel&&session.NamekStoryCancelCanConfirm){session.ContinueNamekStoryPage();debt=0;}
        notice="";
    }
}
