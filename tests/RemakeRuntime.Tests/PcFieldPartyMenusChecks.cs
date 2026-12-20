using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeRuntime.Tests;

internal static class PcFieldPartyMenusChecks
{
    internal static object Run(PcContent content, string destination)
    {
        if (Directory.Exists(destination)) throw new IOException("Choose fresh party menu captures.");
        Directory.CreateDirectory(destination);
        var checks = 0;
        var pictures = 0;
        void Check(bool value, string reason)
        {
            checks++;
            if (!value) throw new InvalidDataException(reason);
        }
        var game = PcSession.New(content, skipOpening: true);
        Check(game.State.Party.Count == 2, "The retained normal opening has its two occupied physical records.");
        var status = Open(1);
        var baseline = game.Save();
        Check(status.Page == PcFieldMenuPage.StatusList, "General Status opens the original nine-cell grid.");
        Capture(status, "status-grid");
        status.Update(new(Right: true));
        Check(status.Cursor == 1, "The source grid's right direction selects physical cell1.");
        status.Update(new(Confirm: true));
        Check(status.Page == PcFieldMenuPage.StatusDetail && status.View.Actor == 1,
            "Status opens the selected occupied actor's detail.");
        Capture(status, "status-detail");
        status.Update(new(Cancel: true));
        Check(status.Page == PcFieldMenuPage.StatusList && status.Cursor == 1, "Detail B returns to its original grid cell.");
        status.Update(new(Cancel: true));
        Check(status.Page == PcFieldMenuPage.General && game.Save() == baseline, "Status B returns to General with no gameplay writes.");
        status.Update(new(Cancel: true));
        status.Update(new(Cancel: true));
        Check(!status.Active, "The source root menu closes through its actual cancellation path.");

        var order = Open(2);
        baseline = game.Save();
        order.Update(new(Down: true));
        order.Update(new(Confirm: true));
        Check(order.Page == PcFieldMenuPage.OrderConfirm && order.View.Order.SequenceEqual(new[] { 1, 0 }) && game.Save() == baseline,
            "The source implicitly chooses the final whole record without touching the live roster.");
        Capture(order, "order-confirm");
        order.Update(new(Cancel: true));
        Check(order.Page == PcFieldMenuPage.OrderList && order.View.Order.Length == 0 && game.Save() == baseline,
            "B from two-member confirmation undoes both source choices without a live reorder.");
        Check(order.View.DisplayOrder!.SequenceEqual(new[] { 1, 0 }),
            "B retains the native proposed names independently of logical selection.");
        Check(order.View.ErasedOrderInitials.SequenceEqual(new[] { 0, 1 }),
            "Source Back clears just the undone names' first glyphs and their accent positions.");
        Capture(order, "order-back-retained-names");
        order.Update(new(Cancel: true));
        Check(order.Page == PcFieldMenuPage.General, "B from an empty draft returns to General.");
        order.Update(new(Confirm: true));
        order.Update(new(Down: true));
        order.Update(new(Confirm: true));
        order.Update(new(Down: true));
        order.Update(new(Confirm: true));
        Check(order.Page == PcFieldMenuPage.OrderList && order.View.Order.Length == 0 && game.Save() == baseline,
            "Final No restarts the source permutation and preserves every live record.");
        Check(order.View.DisplayOrder!.Length == 0, "Final No also clears the proposed-name display.");
        order.Update(new(Down: true));
        order.Update(new(Confirm: true));
        var expected = JsonNode.Parse(baseline)!;
        expected["Party"] = JsonSerializer.SerializeToNode(game.State.Party.AsEnumerable().Reverse().ToArray());
        order.Update(new(Confirm: true));
        Check(!order.Active && game.Save() == PcSession.Restore(content, expected.ToJsonString()).Save(),
            "Only final Yes commits the whole permutation and closes normal field menus.");
        Check(PcSession.Restore(content, game.Save()).Save() == game.Save(), "The confirmed order has a canonical normal save.");

        var text = Open(3);
        baseline = game.Save();
        var originalSpeed = game.TextSpeed;
        Check(text.Cursor == originalSpeed, "Text opens on the configured original1D0 choice.");
        text.Update(new(Right: true));
        Capture(text, "text-preview");
        text.Update(new(Cancel: true));
        Check(text.Page == PcFieldMenuPage.General && game.TextSpeed == originalSpeed && game.Save() == baseline,
            "Text preview and B change no saved settings or gameplay state.");
        text.Update(new(Confirm: true));
        text.Update(new(Right: true));
        var chosen = text.Cursor;
        var control = PcSession.Restore(content, game.Save());
        control.SetTextSpeed(chosen);
        var action = text.Update(new(Confirm: true));
        Check(action == PcFieldMenuAction.Closed && !text.Active && game.Save() == control.Save(),
            "Text A commits only the existing public speed setter and closes normal field menus.");
        return new { Passed = true, Checks = checks, Pictures = pictures, SourceGridCells = 9,
            WholePermutationCommittedOnce = true, ReadOnlyStatus = true, NoGameWindow = true,
            NoAudioDevice = true, SourceFilms = 0, SkipOpeningFixture = true };

        PcFieldMenuController Open(int row)
        {
            var menu = new PcFieldMenuController(game);
            while (game.FieldCommands[menu.Cursor] != PcFieldCommand.Menu) menu.Update(new(Down: true));
            menu.Update(new(Confirm: true));
            for (var index = 0; index < row; index++) menu.Update(new(Down: true));
            menu.Update(new(Confirm: true));
            return menu;
        }

        void Capture(PcFieldMenuController menu, string name)
        {
            var saved = game.Save();
            var pixels = PcFieldMenuRenderer.Compose(game, PcFieldRenderer.RenderMenu(game), menu.View, game.FrameCounter);
            Check(pixels.Length == 256 * 239 * 4 && game.Save() == saved &&
                pixels.AsSpan().SequenceEqual(PcFieldMenuRenderer.Compose(game, PcFieldRenderer.RenderMenu(game), menu.View, game.FrameCounter)),
                "Original nested menu rendering is deterministic and read-only " + name);
            File.WriteAllBytes(Path.Combine(destination, name + ".rgba"), pixels);
            File.WriteAllText(Path.Combine(destination, name + ".pcsave.json"), saved);
            pictures++;
        }
    }
}
