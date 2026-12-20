using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakePc;

internal sealed partial class PcGameHost
{
    internal static object VerifyOriginalBattleMenu(PcContent content, string checkpoint, string output)
    {
        if (Directory.Exists(output)) throw new IOException("Choose a fresh battle Menu evidence directory.");
        Directory.CreateDirectory(output);
        var checkpointSha256 = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(checkpoint)));
        var checks = 0;
        var pictures = new List<object>();
        var savedPictures = 0;
        void Check(bool value, string why)
        { checks++; if (!value) throw new InvalidDataException(why); }
        using var host = new PcGameHost(content, string.Empty);
        host.title = false;
        host.session = PcSession.LoadSave(content, File.ReadAllText(checkpoint));
        var game = host.session;
        host.ResetOrders();
        Check(game.State.Phase == PcPhase.Battle && game.State.Battle is { } battle &&
            battle.EventCursor == battle.Events.Count && game.State.Party.Count == 2 &&
            game.PlanningPlayers.Count == 2 && !game.InKingKaiTraining && !game.InGravityTraining && !game.InPiccoloTraining,
            "Use the retained two-ready-member ordinary Nappa planning fixture.");
        Check(content.Data.FieldMenuArtwork?.Party is not null && content.Data.BattleUi?.MessageTiles.ContainsKey(13) == true &&
            content.Data.BattleUi.MessageTiles.ContainsKey(14), "The existing full party art and source Run messages are packaged.");
        var initialResources = Resources();
        OpenMenu();
        Check(host.originalBattleMode == PcBattleUiMode.GeneralMenu && host.originalBattleCursor == 0,
            "The real ordinary command Menu opens Stats/Order/Text.");
        Picture("menu");
        Input(new(Confirm: true));
        Check(host.originalBattlePartyMenu?.Page == PcFieldMenuPage.StatusList, "Stats opens the original nine-cell roster.");
        Picture("stats-grid");
        Input(new(Confirm: true));
        Check(host.originalBattlePartyMenu?.Page == PcFieldMenuPage.StatusDetail, "A opens actual selected member details.");
        Picture("stats-detail");
        Input(new(Cancel: true));
        Input(new(Cancel: true));
        Check(host.originalBattlePartyMenu is null && host.originalBattleMode == PcBattleUiMode.GeneralMenu,
            "Two real B edges return details, roster and battle Menu.");
        Input(new(Direction: 1)); Input(new(Direction: 1)); Input(new(Confirm: true));
        var speed = game.TextSpeed;
        Check(host.originalBattlePartyMenu?.Page == PcFieldMenuPage.Text, "Text opens its horizontal speed selector.");
        Input(new(Horizontal: 1));
        Picture("text-preview");
        Input(new(Cancel: true));
        Check(game.TextSpeed == speed && host.originalBattleMode == PcBattleUiMode.GeneralMenu && host.originalBattleCursor == 2,
            "Canceling Text preserves speed and returns to the same source Menu row.");
        Input(new(Confirm: true)); Input(new(Horizontal: 1)); Input(new(Confirm: true));
        Check(game.TextSpeed == (speed + 1) % 5 && host.originalBattlePartyMenu is null &&
            host.originalBattleMode == PcBattleUiMode.GeneralMenu, "Text A commits through SetTextSpeed and pops only its battle child.");
        Check(Resources() == initialResources, "Read-only Stats/Text navigation preserves all fighters, cards, stock, money and RNG.");
        Input(new(Cancel: true));
        Check(host.originalBattleMode == PcBattleUiMode.Commands, "B returns the source nested Menu to commands.");

        // Draft one real legal manual order without resolving a round. This
        // proves Order No preserves it and Order Yes clears stale indices.
        var round = game.State.Battle!.Round;
        Input(new(Confirm: true)); Input(new(Confirm: true));
        for (var step = 0; step < 10 && host.orders.Count == 0; step++) Input(new(Confirm: true));
        Check(host.orders.Count == 1 && game.State.Battle.Round == round &&
            game.State.Battle.EventCursor == game.State.Battle.Events.Count,
            "Actual Atk/Pick/member/card/skill/target handlers produce one legal uncommitted order.");
        Check(host.originalBattleMode == PcBattleUiMode.Fighters, "The source chooser waits for the second ready member.");
        Input(new(Cancel: true));
        var originalParty = game.State.Party.Select(member => JsonSerializer.Serialize(member)).ToArray();
        OpenMenu(); Input(new(Direction: 1)); Input(new(Confirm: true));
        Input(new(Direction: 1)); Input(new(Confirm: true));
        Check(host.originalBattlePartyMenu?.Page == PcFieldMenuPage.OrderConfirm,
            "Choosing the second whole record auto-selects the last remaining record and asks for final confirmation.");
        Picture("order-confirm");
        Input(new(Direction: 1)); Input(new(Confirm: true));
        Check(host.originalBattlePartyMenu?.Page == PcFieldMenuPage.OrderList && host.orders.Count == 1 &&
            game.State.Party.Select(member => JsonSerializer.Serialize(member)).SequenceEqual(originalParty),
            "Order No preserves the entire physical roster and pending legal order.");
        Input(new(Cancel: true));
        Check(host.originalBattlePartyMenu is null && host.originalBattleCursor == 1, "B returns to the retained Order row.");
        Input(new(Confirm: true)); Input(new(Direction: 1)); Input(new(Confirm: true));
        var beforeOrder = game.Save();
        Input(new(Confirm: true));
        var directOrder = PcSession.Restore(content, beforeOrder);
        directOrder.ReorderParty([1, 0]); directOrder.BeginBattleMenuClock();
        Check(game.Save() == directOrder.Save(), "Order Yes is exactly public ReorderParty plus the source parent-menu clock reset.");
        Check(host.orders.Count == 0 && host.originalBattlePartyMenu is null &&
            host.originalBattleMode == PcBattleUiMode.GeneralMenu && host.originalBattleCursor == 1,
            "Committed whole-record ordering clears stale host player/card drafts and returns to battle Menu.");
        Check(game.State.Party.Select(member => JsonSerializer.Serialize(member)).SequenceEqual(originalParty.AsEnumerable().Reverse()),
            "The real order commit moves complete records without changing their resources.");
        Picture("order-committed");
        Input(new(Cancel: true));

        var beforeRun = game.Save();
        var directRun = PcSession.Restore(content, beforeRun);
        directRun.BeginBattleMenuClock();
        var escaped = directRun.TryRun();
        Input(new(Direction: 1)); Input(new(Direction: 1)); Input(new(Confirm: true));
        directRun.State.RunResult = game.State.RunResult;
        Check(game.Save() == directRun.Save(), "Selecting Run immediately executes the exact public TryRun outcome and RNG/card costs, plus its saved display owner.");
        Check(host.OriginalRunResultActive && host.originalBattleRunResult!.Value.Script == (escaped ? 13 : 14),
            "The source success/failure result remains visibly owned after the attempt.");
        Picture(escaped ? "run-success" : "run-failed");
        var committed = game.Save();
        Check(host.UpdateOriginalRunResult(false, false) && host.OriginalRunResultActive && game.Save() == committed,
            "A neutral result display preserves the already committed public state.");
        directRun.State.RunResult = null;
        Check(host.UpdateOriginalRunResult(true, false) && !host.OriginalRunResultActive && game.Save() == directRun.Save(),
            "The actual H handler dismisses saved result feedback without a second escape roll or resource change.");
        Check(escaped ? game.CanOpenFieldItems : game.CanOpenBattleItems, "Result dismissal releases the appropriate ordinary public control.");
        Check(!host.opened && !host.soundDevice && !host.soundLoaded, "The connected handlers open no window or audio device.");
        Check(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(checkpoint))) == checkpointSha256, "The retained input save stays read-only.");
        return new { Passed = true, Checks = checks, Pictures = pictures, SavedPictures = savedPictures,
            NativeCheckpointSha256 = checkpointSha256, PublicOrderCommitted = true, RunSucceeded = escaped,
            ImmediateRunMatchesPublicApi = true, NewStatsCardsOrRngEdits = 0,
            ExistingFixtureAssistanceRetained = game.State.TestAssisted,
            RunResultDisplaySaved = true, NoGameWindow = true, NoAudioDevice = true };

        string Resources() => JsonSerializer.Serialize(new { game.State.Party, game.State.Hand, game.State.Inventory,
            game.State.Zeni, game.State.AttackRandom, game.State.DefenseRandom });
        void Input(OriginalBattleInput input) => Check(host.UpdateOriginalBattlePlanning(input), "The genuine native battle handler owns this injected A/B/direction edge.");
        void OpenMenu()
        {
            Check(host.originalBattleMode == PcBattleUiMode.Commands, "The source root command selector is active.");
            Input(new(Direction: 1)); Input(new(Direction: 1)); Input(new(Direction: 1)); Input(new(Confirm: true));
        }
        void Picture(string name)
        {
            var save = game.Save();
            var selection = host.OriginalBattleSelection();
            var pixels = host.OriginalRunResultActive ? host.OriginalRunResultPixels() : PcBattleUiRenderer.Render(game, selection);
            Check(game.Save() == save && pixels.Length == 256 * 239 * 4, "Source Menu drawing is pure and stays inside the game viewport.");
            var copy = PcSession.Restore(content, save);
            var again = host.originalBattleRunResult is { } result
                ? PcBattleUiRenderer.ComposeSourceMessage(copy, result.Background, result.Script)
                : PcBattleUiRenderer.Render(copy, selection);
            Check(copy.Save() == save && again.SequenceEqual(pixels), "Committed saves and the explicit unsaved UI draft reproduce the same native picture.");
            File.WriteAllBytes(Path.Combine(output, name + ".rgba"), pixels);
            File.WriteAllText(Path.Combine(output, name + ".pcsave.json"), save);
            pictures.Add(new { Name = name, Width = 256, Height = 239, Sha256 = Convert.ToHexString(SHA256.HashData(pixels)) });
            savedPictures++;
        }
    }
}
