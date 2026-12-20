using System.Text.Json;
using DbzLotss.RemakeRuntime;
using Raylib_cs;

namespace DbzLotss.RemakePc;

internal sealed partial class PcGameHost
{
    private void OpenFieldCommandsFromInput()
    {
        if (!session.CanOpenFieldItems)
        {
            notice = "Field control is busy.";
            return;
        }
        ClearPendingFieldMovement();
        session.OpenFieldCommands();
        if (OriginalFieldUiAvailable) originalFieldMenu = new(session);
        AudioMenuOpen();
        debt = 0;
    }

    private PcFieldCommand ConfirmFieldCommandFromInput()
    {
        if (OriginalFieldUiAvailable) return ConfirmOriginalFieldCommand();
        var command = session.ConfirmFieldCommand();
        switch (command)
        {
            case PcFieldCommand.Talk:
                session.Talk();
                break;
            case PcFieldCommand.Menu:
                OpenPartyStatusFromInput();
                break;
            case PcFieldCommand.Status:
            case PcFieldCommand.Order:
                OpenPartyStatusFromInput();
                break;
            case PcFieldCommand.Items:
                battleItemSlot = Math.Clamp(battleItemSlot, 0, session.State.Inventory.Count - 1);
                battleItemTarget = FieldItemMenuTargets(battleItemSlot).FirstOrDefault();
                fieldItemsOpen = true;
                break;
            case PcFieldCommand.Search:
                if (!session.State.Flying) session.Search();
                else notice = "Land before searching.";
                break;
            case PcFieldCommand.None:
                notice = session.FieldCommands[session.FieldCommandCursor] == PcFieldCommand.Items
                    ? "No items." : "There is not enough clear ground here.";
                break;
        }
        debt = 0;
        return command;
    }

    private void UpdateFieldCommands()
    {
        if (Key(KeyboardKey.G)) { session.CloseFieldCommands(); debt = 0; return; }
        if (Key(KeyboardKey.Up) || Key(KeyboardKey.W)) session.MoveFieldCommandCursor(-1);
        if (Key(KeyboardKey.Down) || Key(KeyboardKey.S)) session.MoveFieldCommandCursor(1);
        if (Key(KeyboardKey.H) || Key(KeyboardKey.Enter)) { ConfirmFieldCommandFromInput(); return; }
        debt = Math.Min(debt + Math.Min(Raylib.GetFrameTime(), .1), .15);
        for (var step = 0; debt >= 1.0 / 60 && step < 9; step++)
        {
            debt -= 1.0 / 60;
            session.TickFieldMenuClock();
        }
    }

    private void UpdateFieldFlight()
    {
        debt = Math.Min(debt + Math.Min(Raylib.GetFrameTime(), .1) *
            (Held(KeyboardKey.Tab) ? tabSpeed : 1), .15);
        for (var step = 0; debt >= 1.0 / 60 && step < 9 && session.FieldFlightActive; step++)
        {
            debt -= 1.0 / 60;
            session.TickFieldFlight();
        }
    }

    private void DrawFieldCommands()
    {
        if (!session.FieldCommandMenuActive) return;
        var commands = session.FieldCommands;
        Raylib.DrawRectangle(900, 295, 300, commands.Count * 42 + 65, Panel);
        for (var index = 0; index < commands.Count; index++)
        {
            var selected = index == session.FieldCommandCursor;
            if (selected) Raylib.DrawRectangle(916, 310 + index * 42, 268, 36, Accent);
            var label = commands[index] == PcFieldCommand.Items ? "Item" : commands[index].ToString();
            Text(label, 932, 318 + index * 42, 21, selected ? Back : Ink);
        }
        Text("H: choose   G: back", 916, 320 + commands.Count * 42, 16);
    }
}
