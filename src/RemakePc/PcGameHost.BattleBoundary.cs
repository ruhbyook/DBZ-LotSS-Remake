using DbzLotss.RemakeRuntime;
using Raylib_cs;

namespace DbzLotss.RemakePc;

internal sealed partial class PcGameHost
{
    private sealed record BattleBoundaryContext(PcSession Session, PcPhase Phase,
        PcBattleState? Battle, bool Ordinary, string? MusicCue, bool VictoryPages);
    private sealed class BattleBoundaryPicture(byte[] outgoing, bool entering, string? outgoingMusic)
    {
        public byte[] Picture = outgoing;
        public PcSceneBoundaryFade Fade = new(entering ? (byte)0xA1 : (byte)0x81, 15);
        public readonly bool Entering = entering;
        public readonly string? OutgoingMusic = outgoingMusic;
        public bool Incoming;
    }

    private BattleBoundaryContext? lastBoundaryPictureContext;
    private byte[]? lastBoundaryPicture;
    private BattleBoundaryPicture? battleBoundaryPicture;
    private double battleBoundaryDebt;
    private bool BattleBoundaryActive => battleBoundaryPicture is not null;
    private string? BattleBoundaryMusicCue => battleBoundaryPicture is { Incoming: false } transition
        ? transition.OutgoingMusic : PcAudioCues.ForSession(session);

    private BattleBoundaryContext CaptureBattleBoundaryContext() => new(session,
        session.State.Phase, session.State.Battle,
        !paused && !title && session.State.Story is null && session.State.Dialogue is null &&
        session.State.PendingFieldScript is null &&
        !OriginalRunResultActive && !OriginalFieldMenuActive && !session.HandChangeActive && !session.CardUtilityActive &&
        !session.RadarActive && !session.FieldFlightActive &&
        !session.InKingKaiTraining && !session.InGravityTraining && !session.InPiccoloTraining,
        PcAudioCues.ForSession(session), session.VictoryPresentationActive);

    private void RememberBattleBoundaryPicture(byte[] pixels)
    {
        if (BattleBoundaryActive || pixels.Length != 256 * 239 * 4) return;
        var context = CaptureBattleBoundaryContext();
        if (!context.Ordinary) return;
        lastBoundaryPictureContext = context;
        lastBoundaryPicture = pixels.ToArray();
    }

    private void UpdateWithBattleBoundary()
    {
        var before = CaptureBattleBoundaryContext();
        Update();
        ObserveBattleBoundary(before);
    }

    private void ObserveBattleBoundary(BattleBoundaryContext before)
    {
        if (BattleBoundaryActive || !before.Ordinary || !ReferenceEquals(before.Session, session) ||
            lastBoundaryPicture is null || lastBoundaryPictureContext is not { } picture ||
            !ReferenceEquals(picture.Session, session) || picture.Phase != before.Phase ||
            !ReferenceEquals(picture.Battle, before.Battle)) return;
        var after = CaptureBattleBoundaryContext();
        if (!after.Ordinary) return;
        var entering = before.Phase == PcPhase.Field && after.Phase == PcPhase.Battle &&
            before.Battle is null && after.Battle is { Events.Count: 0 };
        var returning = !after.VictoryPages && after.Phase == PcPhase.Field &&
            (before.VictoryPages || before.Phase == PcPhase.Victory &&
             before.Battle is { } battle && battle.EventCursor == battle.Events.Count);
        if (!entering && !returning) return;
        battleBoundaryPicture = new(lastBoundaryPicture.ToArray(), entering, before.MusicCue);
        battleBoundaryDebt = debt = battleClockDebt = 0;
        ClearPendingFieldMovement();
    }

    private bool UpdateBattleBoundary()
    {
        if (!BattleBoundaryActive) return false;
        battleBoundaryDebt = Math.Min(battleBoundaryDebt + Math.Min(Raylib.GetFrameTime(), .1) *
            (Held(KeyboardKey.Tab) ? tabSpeed : 1), .15);
        for (var i = 0; battleBoundaryDebt >= 1.0 / 60 && i < 9 && BattleBoundaryActive; i++)
        {
            battleBoundaryDebt -= 1.0 / 60;
            TickBattleBoundaryFrame();
        }
        return true;
    }

    private void TickBattleBoundaryFrame()
    {
        if (battleBoundaryPicture is not { } transition) return;
        session.TickMotionAudioRelease();
        if (session.State.Phase == PcPhase.Battle)
        {
            if(transition.Incoming&&session.EncounterIntroductionActive)
            {
                // The caption's own setup/type clock runs under the existing
                // incoming fade; redraw its changed words during that fade.
                session.TickEncounterIntroduction();
                transition.Picture=PcBattleUiRenderer.Render(session,OriginalBattleSelection());
            }
            else session.TickBattleClock();
        }
        else if (session.CanOpenFieldItems) session.TickFieldMenuClock();
        transition.Fade.Advance();
        // The destination is fully visible at15. Its remaining source fade
        // service hold runs under ordinary controls instead of a frozen view.
        if (transition.Incoming && transition.Fade.Brightness == 15)
        {
            ClearBattleBoundary();
            return;
        }
        if (!transition.Fade.Completed) return;
        if (!transition.Incoming)
        {
            transition.Picture = transition.Entering
                ? PcBattleUiRenderer.Render(session, OriginalBattleSelection())
                : PcFieldRenderer.Render(session, 256, 239);
            transition.Fade = new(transition.Entering ? (byte)0x41 : (byte)0x61, 0);
            transition.Incoming = true;
            return;
        }
        ClearBattleBoundary();
    }

    private void DrawBattleBoundary()
    {
        var transition = battleBoundaryPicture ?? throw new InvalidOperationException("No battle boundary is active.");
        DrawGameScreen(transition.Fade.Render(transition.Picture));
    }

    private void ClearBattleBoundary()
    {
        battleBoundaryPicture = null;
        battleBoundaryDebt = 0;
    }
}
