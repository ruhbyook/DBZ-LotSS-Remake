using DbzLotss.RemakeRuntime;
using Raylib_cs;

namespace DbzLotss.RemakePc;

internal sealed partial class PcGameHost
{
    private PcFieldMenuController? originalFieldMenu;
    private bool OriginalFieldUiAvailable => PcFieldMenuRenderer.Available(session);
    private bool OriginalFieldMenuActive => originalFieldMenu is { Active: true } ||
        session.State.Story?.Recovery is not null && PcFieldMenuRenderer.RecoveryAvailable(session);
    private PcFieldMenuView OriginalFieldMenuView => session.State.Story?.Recovery is not null
        ? new(PcFieldMenuPage.ItemRecovery) : originalFieldMenu?.View ?? new(PcFieldMenuPage.Commands);

    private PcFieldCommand ConfirmOriginalFieldCommand()
    {
        originalFieldMenu ??= new(session);
        var command = session.FieldCommands[session.FieldCommandCursor];
        originalFieldMenu.Update(new(Confirm: true));
        if (!originalFieldMenu.Active) originalFieldMenu = null;
        return (command is PcFieldCommand.Fly or PcFieldCommand.Land) && originalFieldMenu is not null
            ? PcFieldCommand.None : command;
    }

    private void OpenOriginalFieldItems()
    {
        if (!session.CanOpenFieldItems) return;
        ClearPendingFieldMovement();
        originalFieldMenu = new(session, items: true);
        fieldItemsOpen = false;
        AudioMenuOpen();
        debt = 0;
    }

    private bool UpdateOriginalFieldMenu(PcFieldMenuInput? injected = null)
    {
        if (!OriginalFieldUiAvailable) return false;
        if (!OriginalFieldMenuActive && session.FieldCommandMenuActive)
            originalFieldMenu = new(session);
        if (originalFieldMenu is not { Active: true }) return false;
        var input = injected ?? new PcFieldMenuInput(
            Up: Key(KeyboardKey.Up) || Key(KeyboardKey.W),
            Down: Key(KeyboardKey.Down) || Key(KeyboardKey.S),
            Left: Key(KeyboardKey.Left) || Key(KeyboardKey.A),
            Right: Key(KeyboardKey.Right) || Key(KeyboardKey.D),
            Confirm: Key(KeyboardKey.H) || Key(KeyboardKey.Enter),
            Cancel: Key(KeyboardKey.G) ||
                (originalFieldMenu!.Page is PcFieldMenuPage.Items or PcFieldMenuPage.ItemDetail or
                    PcFieldMenuPage.ItemTarget or PcFieldMenuPage.ItemDrop) && Key(KeyboardKey.I));
        var action = originalFieldMenu!.Update(input);
        if (input.Up || input.Down || input.Left || input.Right || input.Confirm || input.Cancel) AudioMenuOpen();
        if (action == PcFieldMenuAction.Save) { OpenSlots(saving: true); return true; }
        if (!originalFieldMenu.Active) { originalFieldMenu = null; debt = 0; return true; }
        debt = Math.Min(debt + Math.Min(injected.HasValue ? 1.0 / 60 : Raylib.GetFrameTime(), .1), .15);
        for (var step = 0; debt >= 1.0 / 60 && step < 9; step++)
        {
            debt -= 1.0 / 60;
            session.TickFieldMenuClock();
        }
        return true;
    }
}
