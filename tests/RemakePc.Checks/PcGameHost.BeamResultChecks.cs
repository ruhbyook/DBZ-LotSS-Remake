using System.Text.Json;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakePc;

internal sealed partial class PcGameHost
{
    internal static object VerifyBeamResults(PcContent content, string audioPath, string output)
    {
        if (Directory.Exists(output)) throw new IOException("Choose fresh beam result evidence.");
        Directory.CreateDirectory(output);
        var bank = LoadAudioBank(content, audioPath, deferSamples: true);
        var checks = 0;
        var stages = 0;
        var cases = new List<object>();
        void Check(bool value, string reason)
        {
            checks++;
            if (!value) throw new InvalidDataException(reason);
        }
        foreach (var (identity, curve, action, slot, attack, enemy) in new[] {
            (0, 0, 2, 2, 5, false), (0, 0, 5, 5, 8, false), (1, 2, 9, 4, 8, false),
            (9, 1, 17, 4, 8, false), (15, 7, 29, 7, 8, false), (4, 0, 2, 0, 1, true),
            (10, 3, 18, 1, 8, false), (11, 4, 20, 4, 8, false) })
        foreach (var air in new[] { false, true })
        foreach (var outcome in new[] { "hit", "ko", "blocked" })
        {
            if (outcome == "blocked" && (identity != 0 || action != 5 || enemy)) continue;
            var knockout = outcome == "ko";
            var blocked = outcome == "blocked";
            var label = identity + "-" + action + "-" + (air ? "air" : "ground") + "-" + outcome;
            using var host = new PcGameHost(content, string.Empty);
            host.title = false;
            host.session = PcSession.New(content, skipOpening: true);
            var game = host.session;
            game.State.TestAssisted = true;
            game.State.Party.Clear();
            var level = game.Data.Curves.Single(value => value.Id == curve).Levels.First(value => value.Hp > 0).Level;
            var caster = PcFighter.Create(game.Data, enemy ? 0 : identity, curve, level);
            caster.Hp = caster.MaxHp = 500;
            caster.Ki = caster.MaxKi = 1000;
            caster.Bp = 1000;
            game.State.Party.Add(caster);
            if (air) Check(game.ToggleFlight(), "The public field permits takeoff for the assisted beam fixture.");
            game.BeginBattle(0);
            var battle = game.State.Battle!;
            battle.Enemies[0].Hp = battle.Enemies[0].MaxHp = knockout ? 1 : 4000;
            battle.Enemies[0].Bp = blocked ? 1000000 : 1000;
            if (blocked)
            {
                caster.Bp = 1;
                battle.Enemies[0].Status = 128;
            }
            game.State.Hand[0] = new(checked((byte)attack), 8, 5);
            if (enemy)
            {
                battle.Enemies[0] = PcFighter.Create(game.Data, identity);
                var opponent = battle.Enemies[0];
                opponent.FormationSlot = 0;
                opponent.Hp = opponent.MaxHp = 4000;
                opponent.Ki = opponent.MaxKi = 1000;
                opponent.Bp = 1000;
                opponent.Attack = opponent.Defense = 8;
                opponent.Style = 5;
                game.State.EnemyCardIdentities[0] = identity;
                caster.Hp = caster.MaxHp = knockout ? 1 : 4000;
            }
            else Check(game.AvailableSkills(0, 0).Contains(slot) &&
                game.Data.ResolveAction(identity, slot, checked((byte)attack)).ActionId == action,
                "The requested original beam is available through the public skill selector.");
            var target = game.BattleOrderTargets(0, 0, slot).First();
            game.CommitRound([new(0, 0, slot, target)]);
            battle = game.State.Battle!;
            var index = battle.Events.FindIndex(value => value.EnemyActor == enemy && value.Kind == PcBattleEventKind.Damage && value.Action == action);
            Check(index >= 0 && battle.NativeSkills?.GetValueOrDefault(index) is { Header: not null },
                "The real beam contact has its captured source header and typed result.");
            File.WriteAllText(Path.Combine(output, label + "-resolved.pcsave.json"), game.Save());
            Check((blocked ? battle.Events[index].Damage == 0 : battle.Events[index].Damage > 0) && battle.Events[index].Ko == knockout,
                "The assisted fixture resolves the intended surviving or knockout beam result.");
            string Resources() => JsonSerializer.Serialize(new { game.State.Party, game.State.Inventory, game.State.Hand,
                battle.Enemies, game.State.AttackRandom, game.State.DefenseRandom, game.State.Zeni });
            var captured = battle.NativeSkills![index].Result;
            var expectedMessage = captured.Hits == 0 ? 4 : captured.Rank == 0 ? 7 :
                captured.Rank == 1 || battle.Events[index].Damage == 0 ? 3 : knockout ? enemy ? 2 : 0x67 : 1;
            var resources = Resources();
            host.sound = new(bank);
            host.battleSound = new(bank, host.sound);
            var ticks = 0;
            var movie = false;
            var result = false;
            var confirmations = 0;
            var sampled = new HashSet<string>();
            void Sample(string stage)
            {
                if (!sampled.Add(stage)) return;
                var saved = game.Save();
                var restored = PcSession.Restore(content, saved);
                Check(restored.Save() == saved, "Beam movie/result saves restore canonically.");
                var picture = PcBattleUiRenderer.Render(game, host.OriginalBattleSelection());
                Check(picture.SequenceEqual(PcBattleUiRenderer.Render(restored, host.OriginalBattleSelection())),
                    "The complete saved beam result picture restores exactly.");
                Check(game.Save() == saved, "Drawing the beam result is read-only.");
                File.WriteAllText(Path.Combine(output, label + "-" + stage + ".pcsave.json"), saved);
                File.WriteAllBytes(Path.Combine(output, label + "-" + stage + ".rgba"), picture);
                stages++;
            }
            while (battle.EventCursor < battle.Events.Count)
            {
                Check(++ticks < 5000, "The complete beam and its pending result finish naturally.");
                if (!game.BattlePresentationActive) game.BeginBattlePresentation();
                if (battle.EventCursor == index)
                {
                    if (battle.Presentation?.NativeSkill is not null)
                    {
                        movie = true;
                        Sample("movie");
                    }
                    if (battle.Presentation?.NativeResult is { } playback)
                    {
                        result = true;
                        var message = playback.Current.Memory[0x14E4] | playback.Current.Memory[0x14E5] << 8;
                        Check(message == expectedMessage, "Ordinary beam damage selects the original hit or knockout caption.");
                        Sample("result");
                        if (playback.Steps >= 20) Sample("result-mid");
                        if (game.NativeSelectionGate is { Kind: EffectCaptionGateKind.Confirmation or EffectCaptionGateKind.Page })
                        {
                            Sample("result-gate");
                            confirmations++;
                        }
                    }
                }
                if (game.NativeSelectionGate is { Kind: EffectCaptionGateKind.Confirmation or EffectCaptionGateKind.Page })
                    game.ConfirmNativeSelection();
                host.TickBattlePresentationFromInput();
                host.sound.SetMusic(PcAudioCues.ForSession(game));
                host.battleSound.Synchronize(game);
                host.sound.Mix(new short[1068]);
            }
            Check(movie && result, "Every native ordinary beam reaches its source result caption before the event retires.");
            Check(resources == Resources(), "Beam result playback repeats no HP damage, Ki cost, card consumption or RNG draw.");
            Check(PcSession.Restore(content, game.Save()).Save() == game.Save(), "The completed beam turn remains canonical.");
            if (identity == 0 && action == 5 && air && knockout)
            {
                var expected = PcSession.Restore(content, game.Save());
                expected.CompleteVictory();
                while (expected.State.Battle?.RewardReceipt is not null) expected.AdvanceEvent();
                Check(game.BeginVictoryPresentation(), "A beam knockout hands control to the original reward acknowledgement flow.");
                var rewardTicks = 0;
                while (game.VictoryPresentationActive)
                {
                    Check(++rewardTicks < 1000, "Beam rewards release control to the field naturally.");
                    var saved = game.Save();
                    Check(PcSession.Restore(content, saved).Save() == saved, "Beam reward continuations restore canonically.");
                    if (game.VictoryCaptionGate is { Kind: EffectCaptionGateKind.Page or EffectCaptionGateKind.Confirmation })
                        game.ConfirmVictoryPresentation();
                    game.TickMotionAudioRelease();
                    game.TickVictoryPresentation();
                    host.sound.SetMusic(PcAudioCues.ForSession(game));
                    host.battleSound.Synchronize(game);
                    host.sound.Mix(new short[1068]);
                }
                Check(game.State.Phase == PcPhase.Field && game.State.Battle is null,
                    "The complete beam win and its rewards return to world play.");
                Check(JsonSerializer.Serialize(game.State.Party) == JsonSerializer.Serialize(expected.State.Party) &&
                    game.State.Inventory.SequenceEqual(expected.State.Inventory), "Beam reward pages grant the existing reward transaction exactly once.");
            }
            cases.Add(new { Identity = identity, Action = action, Enemy = enemy, Air = air, Outcome = outcome, Knockout = knockout, Ticks = ticks,
                ResultConfirmations = confirmations, Phase = game.State.Phase });
        }
        var rasterRestores = VerifyBattleRasterRestores(content, output);
        return new { Passed = true, Checks = checks, SavedStages = stages, Cases = cases, RasterRestores = rasterRestores,
            AssistedFixtures = true, PlayerSavesChanged = false, PhysicalDeviceOpened = false };
    }
}
