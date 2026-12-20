using Raylib_cs;
namespace DbzLotss.RemakePc;
internal sealed partial class PcGameHost
{
    private unsafe void OpenPartyStatus()
    {
        debt=0;
        if(title||!session.CanOpenPartyStatus){notice="Party status is available while walking or choosing battle orders (P).";return;}
        AudioMenuOpen();using var dialog=new PcPartyStatusDialog(session);dialog.ShowDialog(new WindowOwner((IntPtr)Raylib.GetWindowHandle()));
        debt=0;battleClockDebt=0;
        if(dialog.OrderApplied){ResetOrders();notice="Party order updated.";}else notice="Party status closed.";
    }
}
