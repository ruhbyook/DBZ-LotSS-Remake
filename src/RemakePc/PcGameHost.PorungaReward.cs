namespace DbzLotss.RemakePc;

internal sealed partial class PcGameHost
{
    private void UpdatePorungaRewardInput(bool move,bool confirm)
    {
        if(!session.PorungaRewardChoosing)throw new InvalidOperationException("No Porunga choice is active.");
        if(move)session.SelectPorungaReward(session.PorungaRewardItem==15?20:15);
        if(confirm)session.ContinueNamekStoryPage();
        debt=0;notice=$"Extra wish: {(session.PorungaRewardItem==15?"Porunga card":"Moon / Tail card")}. Up / Down: choose. H: confirm.";
    }
}
