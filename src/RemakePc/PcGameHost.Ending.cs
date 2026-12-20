using DbzLotss.RemakeRuntime;
using Raylib_cs;

namespace DbzLotss.RemakePc;

internal sealed partial class PcGameHost
{
    private bool EndCardRecoveryAvailable=>!title&&session.State.Phase==PcPhase.Field&&
        session.State.Battle is null&&session.State.Dialogue is null&&session.ActiveEnding is{Phase:PcEndingPhase.EndCard};
    private bool UpdateEndingRecovery()
    {
        if(!EndCardRecoveryAvailable)return false;
        debt=0;if(session.State.MotionAudioRelease is null)battleClockDebt=0;notice="H / Enter or G: Title. Controller A / B: Title. F5: Save. F9: Load.";
        if (session.CanContinueAfterNamek)
        {
            notice = "H / Enter to continue the story. G for title.";
            if (Key(KeyboardKey.H) || Key(KeyboardKey.Enter)) ContinueStoryMod();
            else if (Key(KeyboardKey.G)) ReturnToTitleFromEndCard();
        }
        else if(Key(KeyboardKey.H)||Key(KeyboardKey.Enter)||Key(KeyboardKey.G))ReturnToTitleFromEndCard();
        return true;
    }
    private void ContinueStoryMod()
    {
        session.ContinueAfterNamek();
        ResetOrders();
        ResetAudio();
        controllerInput.Suspend();
        notice = "";
    }
    private void ReturnToTitleFromEndCard()
    {
        if(!EndCardRecoveryAvailable)return;
        // Keep the completed session intact for the existing Save/Load buttons.
        // Only the title's explicit New Game action creates a fresh session.
        title=true;paused=false;debt=battleClockDebt=0;
        ResetOrders();ResetAudio();controllerInput.Suspend();
        notice="Enter: New Game. Load continues a saved game. The completed game can still be saved.";
    }
    private void DrawEndingRecovery()
    {
        if (session.CanContinueAfterNamek)
        {
            if (Button("Continue",940,596,220)) ContinueStoryMod();
            if (Button("Title",940,650,220)) ReturnToTitleFromEndCard();
            Text("H / Enter to continue, G for title",940,695,14);
            return;
        }
        if(Button("Title",940,650,220))ReturnToTitleFromEndCard();
        Text("H / Enter / G or controller A / B",940,695,14);
        Text("F5: Save   F9: Load",940,718,14);
    }
}
