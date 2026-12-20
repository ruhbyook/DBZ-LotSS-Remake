using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakePc;

internal sealed partial class PcGameHost
{
    internal static object VerifyFlightBattleEntry(PcContent content, string output)
    {
        if (Directory.Exists(output)) throw new IOException("Choose fresh flight battle-entry evidence.");
        Directory.CreateDirectory(output);
        var checks = 0; var futures = 0; var returns = 0; var legacyCases = 0;
        void Check(bool condition, string reason)
        { checks++; if (!condition) throw new InvalidDataException(reason); }
        void Step(PcSession game, Action<PcSession> action)
        {
            var save = game.Save(); var copy = PcSession.Restore(content, save);
            Check(copy.Save() == save, "Battle flight state has a canonical save.");
            action(game); action(copy);
            Check(game.Save() == copy.Save(), "Actual battle flight operation has an exact saved future.");
            Check(PcSession.Restore(content, game.Save()).Save() == game.Save(), "The resulting flight state restores canonically.");
            futures++;
        }
        PcSession Fixture(bool turbo)
        {
            var game = PcSession.New(content, skipOpening: true);
            game.State.TestAssisted = true;
            var map = game.Data.Map(game.State.Map); var found = false;
            for (var y = 48; y < map.Height - 48 && !found; y += 16)
            for (var x = 48; x < map.Width - 48 && !found; x += 16)
            {
                var clear = true;
                for (var yy = y - 24; yy <= y + 24 && clear; yy += 4)
                for (var xx = x - 24; xx <= x + 24; xx += 4)
                    if (map.TerrainAt(xx, yy) != 0) { clear = false; break; }
                if (!clear) continue;
                game.State.X = x; game.State.Y = y;
                found = game.ToggleFlight();
            }
            Check(found, "Declared clear-terrain airborne fixture uses the public flight mechanic.");
            game.MoveFromFieldInput(1, fastFlight: turbo);
            Check(game.State.Phase == PcPhase.Field && game.State.FlightMotion is { Direction: 3, Stopped: false },
                "The actual directional input owner starts rightward movement before battle.");
            return PcSession.Restore(content, game.Save());
        }
        foreach (var turbo in new[] { false, true })
        {
            var prepared = Fixture(turbo).Save();
            foreach (var origin in new[] { "modern", "missing-turbo", "missing-motion" })
            {
                var json = JsonNode.Parse(prepared)!.AsObject();
                if (origin == "missing-turbo") json["FlightMotion"]!.AsObject().Remove("Turbo");
                if (origin == "missing-motion") json.Remove("FlightMotion");
                var game = PcSession.Restore(content, json.ToJsonString());
                var direction = game.State.FlightMotion?.Direction ?? game.State.Facing;
                Step(game, g => g.BeginBattle(0));
                Check(game.State.Flying && game.State.FlightMotion is { Stopped: true } stopped &&
                    stopped.Direction == direction && stopped.Turbo == turbo,
                    "Ordinary battle entry sets the source airborne stop bit while retaining direction and speed.");
                File.WriteAllText(Path.Combine(output, $"entry-{turbo}-{origin}.pcsave.json"), game.Save());
                if (origin != "modern") { legacyCases++; continue; }

                // Declared combat component assistance follows the existing drop
                // checker. No party stats, clocks, phases or RNG words are edited.
                foreach (var enemy in game.State.Battle!.Enemies)
                { enemy.Hp = 1; enemy.Bp = 1; enemy.Ki = 0; }
                for (var round = 0; round < 8 && game.State.Phase == PcPhase.Battle; round++)
                {
                    game.State.Hand = Enumerable.Repeat(new PcCard(8, 8, 0), 5).ToList();
                    var target = game.State.Battle!.Enemies.FindIndex(e => e.Hp > 0);
                    Check(target >= 0 && game.PlanningPlayers.Count > 0, "A real legal physical order remains available.");
                    var orders = game.PlanningPlayers.Take(5).Select((player, card) => new PcOrder(player, card, target, 0)).ToArray();
                    Step(game, g => g.CommitRound(orders));
                    while (game.State.Battle is { } battle && battle.EventCursor < battle.Events.Count)
                        Step(game, g => g.AdvanceEvent());
                }
                Check(game.State.Phase == PcPhase.Victory, "Actual assisted physical rounds reach native victory.");
                Step(game, g => g.CompleteVictory());
                while (game.State.Battle?.RewardReceipt is not null) Step(game, g => g.AdvanceEvent());
                Check(game.State.Phase == PcPhase.Field && game.State.Battle is null && game.State.Flying &&
                    game.State.FlightMotion is { Stopped: true } returned && returned.Turbo == turbo,
                    "Natural battle/reward return stays airborne and stopped at its retained source speed.");
                var position = (game.State.X, game.State.Y);
                Step(game, g => g.MoveFromFieldInput(0));
                Check((game.State.X, game.State.Y) == position, "Released directions after battle cannot restart flight.");
                Step(game, g => g.MoveFromFieldInput(1));
                Check(game.State.X == position.X + (turbo ? 4 : 2) && game.State.Y == position.Y,
                    "A fresh direction resumes the retained normal or turbo speed after actual battle return.");
                File.WriteAllText(Path.Combine(output, $"returned-{turbo}.pcsave.json"), game.Save());
                returns++;
            }
        }
        var ground = PcSession.New(content, skipOpening: true);
        Step(ground, g => g.BeginBattle(0));
        Check(!ground.State.Flying && ground.State.FlightMotion is null, "Ground battle entry creates no flight owner.");
        return new { Passed = true, Checks = checks, SavedFutures = futures, ActualAssistedBattleReturns = returns,
            LegacyEntryCases = legacyCases, Source = "80:8FF1 inside ordinary first-round 80:8FB2 entry",
            AirborneEntryStops = true, TurboAndDirectionPreserved = true,
            Assistance = "Private NewGame clear-terrain position and public airborne preparation. Enemy HP1/BP1/Ki0 and held 8/8/style0 cards for bounded real physical battle returns. Party stats, RNG, story and phases remain unedited.",
            NoGameWindow = true, NoAudioDevice = true };
    }
}
