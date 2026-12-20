using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakePc;

internal sealed partial class PcGameHost
{
    private void PrepareBattlePresentationForDraw()
    {
        if (BattleBoundaryActive || title || paused || content.Data.BattleArtwork is null || session.State.Dialogue is not null ||
            session.HandChangeActive || session.CardUtilityActive || session.DendeRecoveryActive || session.ScouterActive)
            return;
        // Resolution and completed movies can leave a pending event with no
        // presentation. Initialize it before drawing the frame, keeping its
        // own source camera and HUD instead of displaying the generic arena.
        while (session.State.Battle is { Presentation: null, RewardReceipt: null } battle &&
            battle.EventCursor < battle.Events.Count)
        {
            var before = battle.EventCursor;
            session.BeginBattlePresentation();
            if (battle.Presentation is { } presentation)
            {
                DescribeBattleEvent(battle.Events[presentation.Event], battle);
                SynchronizeBattleAudio();
                return;
            }
            if (ReferenceEquals(session.State.Battle, battle) && battle.EventCursor <= before)
                throw new InvalidDataException("A pending battle event could not start its presentation.");
        }
    }
}
