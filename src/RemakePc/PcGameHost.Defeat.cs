using DbzLotss.RemakeRuntime;
using Raylib_cs;

namespace DbzLotss.RemakePc;

internal sealed partial class PcGameHost
{
    internal static bool DefeatRecoveryReady(PcSession current)=>current.State.Phase==PcPhase.Defeat&&
        current.State.Dialogue is null&&current.State.Battle is{} battle&&
        battle.EventCursor==battle.Events.Count&&battle.Presentation is null&&battle.RewardReceipt is null&&battle.ScouterScan is null&&
        !current.DendeRecoveryActive&&!current.CanCompletePiccoloTraining&&!current.CanCompleteGravityAttempt&&!current.CanCompleteKingKaiAttempt&&
        !current.ModLoss&&!current.CanReturnFromNailLoss&&!current.CanReturnFromSaiyanContactLoss&&!current.CanReturnFromTrainingLoss;
    private bool DefeatRecoveryAvailable=>!title&&!paused&&!session.GameOverActive&&DefeatRecoveryReady(session);
    private void UpdateDefeatRecovery()
    {
        if(!DefeatRecoveryAvailable)return;
        debt=battleClockDebt=0;
        notice="Defeated. H / Enter or G: Title. Controller A / B: Title. F5: Save. F9: Load.";
        if(Key(KeyboardKey.H)||Key(KeyboardKey.Enter)||Key(KeyboardKey.G))ReturnToTitleFromDefeat();
    }
    private void ReturnToTitleFromDefeat()
    {
        if(!DefeatRecoveryAvailable)return;
        // Navigation preserves the loss and its resources. Only an explicit
        // New Game or successful Load replaces the current session.
        title=true;paused=false;debt=battleClockDebt=0;
        ResetOrders();ResetAudio();controllerInput.Suspend();
        notice="Enter: New Game. Load continues a saved game. The defeated game can still be saved.";
    }
    private void DrawDefeatRecovery()
    {
        if(Button("Title",70,650,220))ReturnToTitleFromDefeat();
        Text("H / Enter / G or controller A / B: Title",70,697,18);
        Text("F5: Save   F9: Load",70,725,15);
    }
}
