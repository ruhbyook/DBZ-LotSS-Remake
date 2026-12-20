using DbzLotss.RemakeRuntime;
using Raylib_cs;

namespace DbzLotss.RemakePc;

internal sealed partial class PcGameHost
{
    private PcFieldMenuController? originalBattlePartyMenu;
    private int originalBattleMenuCursor;
    private (byte[] Background, int Script)? originalBattleRunResult
    {
        get => session.State.RunResult is { } result ? (result.Background, result.Script) : null;
        set => session.State.RunResult = value is { } result
            ? new(result.Background.ToArray(), result.Script) : null;
    }
    private bool OriginalRunResultActive => originalBattleRunResult is not null;

    private bool UpdateOriginalRunResult(bool? confirm = null, bool? cancel = null)
    {
        if (originalBattleRunResult is null) return false;
        if ((confirm ?? (Key(KeyboardKey.H))) ||
            (cancel ?? Key(KeyboardKey.G)))
        {
            var failed = originalBattleRunResult.Value.Script == 14;
            originalBattleRunResult = null;
            if (failed)
            {
                ResetOriginalBattleUi();
                originalBattleCursor = OriginalRunCursor;
            }
            debt = battleClockDebt = 0;
        }
        else if (confirm is null && cancel is null)
            AdvanceOriginalRunResultClock(Raylib.GetFrameTime(), Held(KeyboardKey.Tab) ? tabSpeed : 1);
        return true;
    }

    private void AdvanceOriginalRunResultClock(double elapsed, double speed)
    {
        if (!OriginalRunResultActive) return;
        battleClockDebt = Math.Min(battleClockDebt + Math.Min(elapsed, .1) * speed, .8);
        for (var i = 0; battleClockDebt >= 1.0 / 60 && i < 48; i++)
        {
            battleClockDebt -= 1.0 / 60;
            session.TickMotionAudioRelease();
            session.TickRunResultClock();
        }
    }

    private byte[] OriginalRunResultPixels()
    {
        var result = originalBattleRunResult ?? throw new InvalidOperationException("No Run result is active.");
        return PcBattleUiRenderer.ComposeRunResult(session, result.Background, result.Script);
    }

    private void DrawOriginalRunResult() => DrawGameScreen(OriginalRunResultPixels());

    private void OpenOriginalBattlePartyMenu()
    {
        originalBattleMenuCursor = originalBattleCursor;
        var page = originalBattleCursor switch
        {
            0 => PcFieldMenuPage.StatusList,
            1 => PcFieldMenuPage.OrderList,
            _ => PcFieldMenuPage.Text
        };
        originalBattlePartyMenu = PcFieldMenuController.ForBattle(session, page);
    }

    private bool UpdateOriginalBattlePartyMenu(OriginalBattleInput? injected)
    {
        if (originalBattlePartyMenu is not { } menu) return false;
        bool Pressed(KeyboardKey key) => injected is not { } input ? Key(key) : key switch
        {
            KeyboardKey.Down or KeyboardKey.S => input.Direction > 0,
            KeyboardKey.Up or KeyboardKey.W => input.Direction < 0,
            KeyboardKey.H => input.Confirm,
            KeyboardKey.G => input.Cancel,
            KeyboardKey.Left or KeyboardKey.A => input.Horizontal < 0,
            KeyboardKey.Right or KeyboardKey.D => input.Horizontal > 0,
            _ => false
        };
        menu.Update(new(
            Up: Pressed(KeyboardKey.Up) || Pressed(KeyboardKey.W),
            Down: Pressed(KeyboardKey.Down) || Pressed(KeyboardKey.S),
            Left: Pressed(KeyboardKey.Left) || Pressed(KeyboardKey.A),
            Right: Pressed(KeyboardKey.Right) || Pressed(KeyboardKey.D),
            Confirm: Pressed(KeyboardKey.H),
            Cancel: Pressed(KeyboardKey.G)));
        if (!menu.Active || menu.Page == PcFieldMenuPage.General || menu.OrderCommitted)
        {
            var row = originalBattleMenuCursor;
            originalBattlePartyMenu = null;
            // ReorderParty commits whole physical rows. Existing order/card
            // drafts must be rebuilt against those newly committed indices.
            if (menu.OrderCommitted) ResetOrdersPreservingSpReservations();
            if (session.InKingKaiTraining || session.InGravityTraining || session.InPiccoloTraining)
                kingKaiChoice = row;
            else SelectBattleMode(PcBattleUiMode.GeneralMenu);
            originalBattleMenuCursor = originalBattleCursor = row;
            session.BeginBattleMenuClock();
        }
        return true;
    }

    private void AttemptOriginalRun()
    {
        originalBattlePartyMenu = null;
        if (!session.CanAttemptRun)
        {
            notice = "Cannot run from this battle.";
            SelectBattleMode(PcBattleUiMode.Commands);
            return;
        }
        var background = PcBattleUiRenderer.Render(session, OriginalBattleSelection() with
        { Mode = PcBattleUiMode.Commands, Cursor = OriginalRunCursor, PartyMenu = null });
        session.BeginBattleMenuClock();
        var escaped = session.TryRun();
        ResetOrders();
        notice = escaped ? "Escaped." : "Could not escape.";
        // The public command has already committed its exact result. This
        // saved presentation owner keeps the original result visible until A/B,
        // including across managed Save/Load, without reapplying TryRun.
        originalBattleRunResult = (background, escaped ? 13 : 14);
    }
}
