using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakePc;

internal sealed partial class PcGameHost
{
    private PcBattlePlanningDraft? CaptureBattlePlanning()
    {
        if (!PcBattlePlanningDraft.CanCapture(session)) return null;
        if (orders.Count == 0 && (!ReferenceEquals(originalBattleOwner, session.State.Battle) ||
            originalBattleRound != session.State.Battle!.Round)) return null;
        // Item/party submenus have independent transient controllers. Preserve
        // their drafted orders and return to their stable parent on loading.
        var mode = originalBattleMode is PcBattleUiMode.Items or PcBattleUiMode.Run or PcBattleUiMode.Playback
            ? PcBattleUiMode.Commands : originalBattleMode;
        var cursor = mode == originalBattleMode ? originalBattleCursor : 0;
        if (orders.Count == 0 && raditzSpReservations.Count == 0 && mode == PcBattleUiMode.Commands && cursor == 0 &&
            activePlayer == session.PlanningPlayers[0] && selectedCard == 0 && selectedSkill == 0 && selectedTarget == 0)
            return null;
        var draft = new PcBattlePlanningDraft(session.State.Battle!.Round, mode, cursor,
            activePlayer, selectedCard, selectedSkill, selectedTarget, orders.ToArray()) { SkillMenuVersion = 1, SupportCaption = raditzSpCaption, SpReservations = raditzSpReservations.ToArray(), RaditzSpRoot = RaditzSpRootAvailable };
        draft.Validate(session);
        return draft;
    }

    private void RestoreBattlePlanning(PcBattlePlanningDraft? draft)
    {
        if (draft is null) return;
        // PcSaveFiles has validated the detached successor before the current
        // session is replaced. Restoring this draft performs no public command.
        raditzSpReservations.AddRange(draft.SpReservations);
        raditzSpCaption = draft.SupportCaption; raditzSpDebt = 0;
        orders.AddRange(draft.Orders);
        originalBattleMode = draft.Mode;
        originalBattleCursor = draft.Cursor + (draft.Mode == PcBattleUiMode.Commands && !draft.RaditzSpRoot && RaditzSpRootAvailable ? 1 : 0);
        originalBattleMenuCursor = draft.Cursor;
        activePlayer = draft.Player;
        selectedCard = draft.Card;
        selectedSkill = draft.Skill;
        selectedTarget = draft.Target;
    }
}
