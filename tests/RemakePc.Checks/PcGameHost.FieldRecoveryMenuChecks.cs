using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakePc;

internal sealed partial class PcGameHost
{
    internal static object VerifyOriginalFieldRecovery(PcContent content)
    {
        var checks = 0;
        var frames = new HashSet<string>();
        var futures = 0;
        void Check(bool value, string why)
        { checks++; if (!value) throw new InvalidDataException(why); }
        var game = PcSession.New(content, skipOpening: true);
        // Same developer-only HP/stock preparation as existing recovery checks.
        // All menu selection, restoration, waits and debit use public methods.
        game.State.TestAssisted = true;
        game.State.Party[0].Hp = Math.Max(1, game.State.Party[0].MaxHp - 25);
        game.State.Inventory = [new(0, 0), new(19, 128)];
        var control = PcSession.Restore(content, game.Save());
        control.BeginFieldMenuClock();
        var menu = new PcFieldMenuController(game, items: true);
        menu.Update(new(Confirm: true));
        menu.Update(new(Confirm: true));
        Check(menu.Page == PcFieldMenuPage.ItemTarget, "The real Item Use child opens its source target panel.");
        var targetFrame = PcFieldMenuRenderer.Compose(game, PcFieldRenderer.RenderMenu(game), menu.View, game.FrameCounter);
        Check(targetFrame.Length == 256 * 239 * 4, "The Use target is drawn inside the native game viewport.");
        menu.Update(new(Confirm: true));
        control.BeginFieldRecovery(0, 0);
        Check(game.Save() == control.Save(), "Native item confirmation starts the same saved recovery owner as the public API.");
        Check(PcFieldMenuRenderer.RecoveryAvailable(game), "The package contains the original recovery panel artwork.");
        var ticks = 0;
        while (game.State.Story?.Recovery is { } owner)
        {
            Check(++ticks < 500, "The original recovery and wait complete naturally.");
            var saved = game.Save();
            var frame = PcFieldMenuRenderer.Compose(game, PcFieldRenderer.RenderMenu(game),
                new(PcFieldMenuPage.ItemRecovery), game.FrameCounter);
            Check(game.Save() == saved, "Rendering live HP/Ki progress preserves all saved state.");
            frames.Add(Convert.ToHexString(SHA256.HashData(frame)));
            if (ticks == 1 || owner.Phase == PcFieldRecoveryPhase.Wait && owner.Remaining is 48 or 1)
            {
                var restored = PcSession.Restore(content, saved);
                Check(restored.Save() == saved, "An active native recovery panel keeps canonical saves.");
                var again = PcFieldMenuRenderer.Compose(restored, PcFieldRenderer.RenderMenu(restored),
                    new(PcFieldMenuPage.ItemRecovery), restored.FrameCounter);
                Check(again.SequenceEqual(frame), "Restoring recovery reproduces its live native picture.");
                restored.TickStory();
                var future = PcSession.Restore(content, saved);
                future.TickStory();
                Check(restored.Save() == future.Save(), "A saved recovery has an exact next public tick.");
                futures++;
            }
            game.TickStory();
            control.TickStory();
            Check(game.Save() == control.Save(), "Viewport recovery preserves every original increment/wait and final inventory debit.");
        }
        Check(frames.Count > 1 && game.State.Inventory.Count == 1 && game.State.Inventory[0].Id == 19,
            "The HP row changes visibly and the card is consumed exactly once.");
        return new { Passed = true, Checks = checks, NativePictures = frames.Count, SavedFutures = futures, Ticks = ticks,
            DeclaredAssistance = "First party HP reduced by25 and two inventory records prepared; no cards, RNG, map or clocks edited.",
            DesktopOverlayUsed = false };
    }
}
