using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakePc;

internal sealed partial class PcGameHost
{
    internal static object VerifyOriginalFieldMenu(PcContent content)
    {
        var checks = 0;
        var pictures = new List<string>();
        void Check(bool value, string reason)
        {
            checks++;
            if (!value) throw new InvalidDataException(reason);
        }
        using var host = new PcGameHost(content, string.Empty);
        host.title = false;
        host.session = PcSession.New(content, skipOpening: true);
        var game = host.session;
        Check(PcFieldMenuRenderer.Available(game), "The source field bitmap artwork is packaged.");
        var resources = JsonSerializer.Serialize(new { game.State.Party, game.State.Inventory,
            game.State.Hand, game.State.Zeni, game.State.AttackRandom, game.State.DefenseRandom });
        host.OpenFieldCommandsFromInput();
        Check(host.OriginalFieldMenuActive && game.FieldCommandMenuActive,
            "The real G opening handler activates the native field chooser.");
        Check(game.FieldCommands[0] == PcFieldCommand.Talk && game.FieldCommands[1] == PcFieldCommand.Search &&
            game.FieldCommands[^1] == PcFieldCommand.Menu, "Ground rows route source Talk, Look and Menu.");
        Picture();
        while (game.FieldCommandCursor < game.FieldCommands.Count - 1) game.MoveFieldCommandCursor(1);
        Check(host.ConfirmFieldCommandFromInput() == PcFieldCommand.Menu &&
            host.OriginalFieldMenuView.Page == PcFieldMenuPage.General,
            "Confirming the real Menu row opens its native General child.");
        Input(new(Confirm: true));
        Check(host.OriginalFieldMenuView.Page == PcFieldMenuPage.Cards, "General row zero shows original hand cards.");
        Picture();
        if (!host.OriginalFieldMenuView.CardsReady)
        {
            Input(new(Confirm: true));
            Input(new(Cancel: true));
            Check(host.OriginalFieldMenuView.Page == PcFieldMenuPage.Cards,
                "Early A/B cannot skip the original field-card reveal.");
            for (var tick = 0; tick < 102; tick++) game.TickFieldMenuClock();
        }
        Input(new(Cancel: true));
        Input(new(Down: true));
        Input(new(Confirm: true));
        Check(host.OriginalFieldMenuView.Page == PcFieldMenuPage.StatusList, "General Status opens the physical party selector.");
        Picture();
        Input(new(Confirm: true));
        Check(host.OriginalFieldMenuView.Page == PcFieldMenuPage.StatusDetail, "Status confirmation enters the native detail page.");
        Picture();
        Input(new(Cancel: true));
        Input(new(Cancel: true));
        Input(new(Down: true));
        Input(new(Confirm: true));
        Check(host.OriginalFieldMenuView.Page == PcFieldMenuPage.OrderList, "General Order opens its independent record-order draft.");
        var party = JsonSerializer.Serialize(game.State.Party);
        Input(new(Confirm: true));
        Picture();
        Check(JsonSerializer.Serialize(game.State.Party) == party, "An unfinished Order draft preserves all live records.");
        for (var attempt = 0; attempt < 12 && host.OriginalFieldMenuView.Page != PcFieldMenuPage.General; attempt++)
            Input(new(Cancel: true));
        Check(host.OriginalFieldMenuView.Page == PcFieldMenuPage.General &&
            JsonSerializer.Serialize(game.State.Party) == party, "Backing out of Order preserves the complete physical roster.");
        Input(new(Down: true));
        Input(new(Confirm: true));
        Check(host.OriginalFieldMenuView.Page == PcFieldMenuPage.Text, "General Text opens its native horizontal selector.");
        Picture();
        var speed = game.TextSpeed;
        Input(new(Right: true));
        Input(new(Cancel: true));
        Check(game.TextSpeed == speed, "Canceling Text retains the saved speed.");
        Input(new(Down: true));
        var save = host.originalFieldMenu!.Update(new(Confirm: true));
        Check(save == PcFieldMenuAction.Save, "General Save requests the existing save handler without invoking a dialog in this test.");
        Check(JsonSerializer.Serialize(new { game.State.Party, game.State.Inventory,
            game.State.Hand, game.State.Zeni, game.State.AttackRandom, game.State.DefenseRandom }) == resources,
            "Read-only source menu navigation preserves resources, cards, roster and both random states.");
        var saved = game.Save();
        Check(PcSession.Restore(content, saved).Save() == saved, "Opening the menu preserves canonical saves.");
        Input(new(Cancel: true));
        Input(new(Cancel: true));
        Check(!host.OriginalFieldMenuActive && !game.FieldCommandMenuActive, "Backing out closes the source command owner.");
        return new { Passed = true, Checks = checks, Pictures = pictures.Count, PictureHashes = pictures,
            ActualGOpenAndMenuConfirm = true, DesktopDialogOpened = false, GameStateMutationInjected = false };

        void Input(PcFieldMenuInput input)
        {
            host.originalFieldMenu!.Update(input);
        }
        void Picture()
        {
            var background = PcFieldRenderer.RenderMenu(game);
            var output = PcFieldMenuRenderer.Compose(game, background, host.OriginalFieldMenuView, game.FrameCounter);
            Check(output.Length == 256 * 239 * 4, "Every field menu is composed inside the original game viewport.");
            pictures.Add(Convert.ToHexString(SHA256.HashData(output)));
        }
    }
}
