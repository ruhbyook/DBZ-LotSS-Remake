using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakePc;

internal sealed partial class PcGameHost
{
    internal static object VerifySmashdown(PcContent content, string audioPath, string output, bool recoveryOnly = false)
    {
        if (Directory.Exists(output)) throw new IOException("Choose fresh Smashdown evidence.");
        Directory.CreateDirectory(output);
        var bank = LoadAudioBank(content, audioPath, deferSamples: true);
        var checks = 0;
        var rows = new List<object>();
        void Check(bool value, string reason)
        {
            checks++;
            if (!value) throw new InvalidDataException(reason);
        }
        foreach (var air in new[] { false, true })
        foreach (var target in new[] { 0, 1 })
        foreach (var physicalCard in recoveryOnly ? Array.Empty<int>() : new[] { -1, 0, 1, 2, 3, 4 })
        {
            using var host = new PcGameHost(content, string.Empty);
            host.title = false;
            host.session = PcSession.New(content, skipOpening: true);
            var game = host.session;
            if (air) Check(game.ToggleFlight(), "The public NewGame field permits takeoff.");
            var label = (air ? "air-" : "ground-") + target + "-card-" + physicalCard;
            game.BeginBattle(1);
            var card = physicalCard >= 0 ? physicalCard : Enumerable.Range(0, game.State.Hand.Count)
                .First(index => game.AvailableSkills(0, index).Contains(1));
            var order = new PcOrder(0, card, physicalCard >= 0 ? 0 : 1, target);
            File.WriteAllText(Path.Combine(output, $"{label}-before.pcsave.json"), game.Save());
            game.CommitRound([order]);
            host.sound = new(bank);
            host.battleSound = new(bank, host.sound);
            var ticks = 0;
            var pictures = 0;
            var futures = 0;
            while (game.State.Battle is { } battle && battle.EventCursor < battle.Events.Count)
            {
                host.PrepareBattlePresentationForDraw();
                var save = game.Save();
                File.WriteAllText(Path.Combine(output, $"{label}-latest.pcsave.json"), save);
                var pixels = PcBattleUiRenderer.Render(game, host.OriginalBattleSelection());
                pictures++;
                if (ticks % 30 == 0)
                {
                    File.WriteAllBytes(Path.Combine(output, $"{label}-tick-{ticks}.rgba"), pixels);
                    var restored = PcSession.Restore(content, save);
                    Check(restored.Save() == save && pixels.AsSpan().SequenceEqual(
                        PcBattleUiRenderer.Render(restored, host.OriginalBattleSelection())),
                        "The real attack retains its complete picture and canonical saved future.");
                    futures++;
                }
                if (game.NativeSelectionGate is { Kind: EffectCaptionGateKind.Page or EffectCaptionGateKind.Confirmation } gate)
                {
                    File.WriteAllBytes(Path.Combine(output, $"{label}-gate-{ticks}.rgba"), pixels);
                    File.WriteAllText(Path.Combine(output, $"{label}-gate-{ticks}.pcsave.json"), save);
                    game.ConfirmNativeSelection();
                }
                host.TickBattlePresentationFromInput();
                host.sound.Mix(new short[PcAudioBank.SampleRate / 60 * 2]);
                Check(++ticks < 4000, "The attack finishes naturally through actual host picture and audio ticks.");
            }
            Check(!host.opened && !host.soundDevice && !host.soundLoaded, "No window or audio device opened.");
            rows.Add(new { Air = air, Target = target, PhysicalCard = physicalCard, Ticks = ticks, Pictures = pictures, SavedFutures = futures,
                Phase = game.State.Phase });
        }
        using (var host = new PcGameHost(content, string.Empty))
        {
            host.title = false;
            host.session = PcSession.New(content, skipOpening: true);
            var game = host.session;
            game.BeginBattle(1);
            game.CommitRound([new PcOrder(0, 0, 0, 0)]);
            game.BeginBattlePresentation();
            var battle = game.State.Battle!;
            // Presentation-only reconstruction of the diagnosed pending mode
            // switch. Gameplay records and both random streams remain untouched.
            battle.Presentation!.NativeHeader!.Current.Memory[0x24] = 0x8C;
            var saved = game.Save();
            host.session = game = PcSession.Restore(content, saved);
            File.WriteAllText(Path.Combine(output, "recovery-before.pcsave.json"), saved);
            var resources = System.Text.Json.JsonSerializer.Serialize(new { game.State.Party,
                game.State.Hand, game.State.Inventory, game.State.AttackRandom, game.State.DefenseRandom });
            var index = game.State.Battle!.EventCursor;
            host.TickBattlePresentationFromInput();
            Check(game.State.Battle.Presentation?.NativeHeader is null && game.State.Battle.EventCursor == index,
                "A saved header blocked by the pending scene switch recovers to the same event.");
            Check(System.Text.Json.JsonSerializer.Serialize(new { game.State.Party,
                game.State.Hand, game.State.Inventory, game.State.AttackRandom, game.State.DefenseRandom }) == resources,
                "Recovery preserves every party resource, card, inventory and gameplay RNG stream.");
            var ticks = 0;
            while (game.State.Battle.EventCursor < game.State.Battle.Events.Count)
            {
                host.PrepareBattlePresentationForDraw();
                if (!game.BattlePresentationActive) break;
                _ = PcBattleUiRenderer.Render(game, host.OriginalBattleSelection());
                host.TickBattlePresentationFromInput();
                Check(++ticks < 4000, "The recovered save completes its remaining public turn.");
            }
            Check(game.State.Battle.EventCursor == game.State.Battle.Events.Count,
                "Recovery consumes the original events exactly once.");
            Check(PcSession.Restore(content, game.Save()).Save() == game.Save(), "Recovered continuation is canonical.");
            rows.Add(new { Recovery = true, Ticks = ticks });
        }
        return new { Passed = true, Checks = checks, Cases = rows, CompleteMatrix = !recoveryOnly, NewStatsCardsOrRngEdits = 0,
            NoGameWindow = true, NoAudioDevice = true };
    }
}
