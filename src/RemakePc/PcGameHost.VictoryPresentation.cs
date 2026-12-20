using DbzLotss.RemakeRuntime;
using Raylib_cs;

namespace DbzLotss.RemakePc;

internal sealed partial class PcGameHost
{
    private void AcknowledgeTrainingOutcome()
    {
        if(!session.BeginVictoryPresentation())
        {
            if(session.CanCompletePiccoloTraining)session.CompletePiccoloTraining();
            else if(session.CanCompleteGravityAttempt)session.CompleteGravityAttempt();
            else session.CompleteKingKaiAttempt();
        }
        ResetOrders();
    }

    private bool UpdateVictoryPresentation()
    {
        if (!session.VictoryPresentationActive) return false;
        if (Key(KeyboardKey.H) || Key(KeyboardKey.Enter) || Held(KeyboardKey.Tab)) session.ConfirmVictoryPresentation();
        debt = Math.Min(debt + Math.Min(Raylib.GetFrameTime(), .1) * (Held(KeyboardKey.Tab) ? tabSpeed : 1), .15);
        for (var i = 0; debt >= 1.0 / 60 && i < 9 && session.VictoryPresentationActive; i++)
        {
            debt -= 1.0 / 60;
            SynchronizeBattleAudio(); session.TickMotionAudioRelease(); session.TickVictoryPresentation(); SynchronizeBattleAudio();
        }
        notice = "";
        return true;
    }
}
