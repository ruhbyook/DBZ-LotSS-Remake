using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakePc;

internal sealed partial class PcGameHost
{
    internal static object VerifyTurboFlight(PcContent content, string output)
    {
        if (Directory.Exists(output)) throw new IOException("Choose fresh turbo flight evidence.");
        Directory.CreateDirectory(output);
        using var host = new PcGameHost(content, string.Empty);
        host.title = false;
        var checks = 0; var futures = 0; var pictures = 0; var rateCases = 0;
        void Check(bool condition, string reason)
        { checks++; if (!condition) throw new InvalidDataException(reason); }
        PcSession Fixture()
        {
            var game = PcSession.New(content, skipOpening: true);
            game.State.TestAssisted = true;
            var map = game.Data.Map(game.State.Map);
            var found = false;
            for (var y = 48; y < map.Height - 48 && !found; y += 16)
            for (var x = 48; x < map.Width - 48 && !found; x += 16)
            {
                var clear = true;
                for (var yy = y - 24; yy <= y + 24 && clear; yy += 4)
                for (var xx = x - 24; xx <= x + 24; xx += 4)
                    if (map.TerrainAt(xx, yy) != 0) { clear = false; break; }
                if (!clear) continue;
                game.State.X = x; game.State.Y = y;
                if (!game.ToggleFlight()) continue;
                if (!game.ToggleFlight()) throw new InvalidDataException("Prepared ground clearance changed.");
                found = true;
            }
            Check(found && game.ToggleFlight(), "Prepared source-clear local field position enters existing flight mechanics.");
            game = PcSession.Restore(content, game.Save());
            host.session = game; host.ResetOrders();
            return game;
        }
        void Tick(byte held = 0, byte pressed = 0, bool fast = false, bool stop = false, bool slow = false)
        {
            var game = host.session;
            var save = game.Save(); var copy = PcSession.Restore(content, save);
            var before = game.State.Ticks;
            var actual = host.TickFieldMovementFromInput(held, pressed, fast, stop, slow);
            var expected = copy.MoveFromFieldInput(copy.State.Flying ? pressed : held, fast, stop, slow);
            Check(actual == expected && game.Save() == copy.Save(), "Connected host input has an exact saved public future.");
            Check(game.State.Ticks == before + 1, "One input tick advances exactly one source field clock.");
            Check(PcSession.Restore(content, game.Save()).Save() == game.Save(), "Turbo and direction are canonical saved state.");
            futures++;
        }
        void Picture(string name)
        {
            var game = host.session; var save = game.Save(); var pixels = PcFieldRenderer.RenderMenu(game);
            var copy = PcSession.Restore(content, save);
            Check(game.Save() == save && pixels.SequenceEqual(PcFieldRenderer.RenderMenu(copy)),
                "Latched turbo body, streaks, terrain and clock phase survive restore without rendering writes.");
            File.WriteAllBytes(Path.Combine(output, name + ".rgba"), pixels);
            File.WriteAllText(Path.Combine(output, name + ".pcsave.json"), save);
            pictures++;
        }
        foreach (var mask in new byte[] { 1, 2, 4, 8 })
        {
            var game = Fixture(); var x = game.State.X; var y = game.State.Y;
            Tick(mask, mask, fast: true);
            Check(Math.Abs(game.State.X - x) + Math.Abs(game.State.Y - y) == 2 && game.State.FlightMotion?.Turbo == true,
                "H engages turbo after the current normal-speed movement step.");
            var afterH = (game.State.X, game.State.Y);
            for (var tick = 0; tick < 3; tick++) Tick();
            Check(Math.Abs(game.State.X - afterH.X) + Math.Abs(game.State.Y - afterH.Y) == 12 && game.State.FlightMotion?.Turbo == true,
                "H release retains four-pixel flight in all four directions.");
            Picture("released-turbo-" + mask);
        }
        var flight = Fixture();
        Tick(1, 1, fast: true); Tick();
        var beforeStop = flight.State.X;
        Tick(stop: true);
        Check(flight.State.X == beforeStop + 4 && flight.State.FlightMotion is { Stopped: true, Turbo: true },
            "J stops after the turbo step and preserves the speed latch.");
        var stopped = (flight.State.X, flight.State.Y); var rate = flight.State.EncounterRate;
        Tick(fast: true); Tick();
        Check((flight.State.X, flight.State.Y) == stopped && flight.State.FlightMotion is { Stopped: true, Turbo: true } &&
            flight.State.EncounterRate == rate, "H while stopped retains stop and increments no already-active turbo counter.");
        Tick(2, 2);
        Check(flight.State.X == stopped.X - 4, "A fresh direction resumes at the retained turbo speed.");
        Picture("stopped-resumed");
        var beforeK = flight.State.X;
        Tick(slow: true);
        Check(flight.State.X == beforeK - 4 && flight.State.FlightMotion?.Turbo == false,
            "K returns to normal speed after the current turbo movement step.");
        Tick(); Tick();
        Check(flight.State.X == beforeK - 8 && flight.State.FlightMotion?.Turbo == false,
            "Normal speed also remains selected after its separate button is released.");
        Tick(fast: true); Tick();
        Check(flight.State.FlightMotion?.Turbo == true, "A later H press engages turbo without toggle behavior.");
        host.OpenFieldCommandsFromInput();
        var atMenu = (flight.State.X, flight.State.Y);
        var motion = JsonSerializer.Serialize(flight.State.FlightMotion);
        for (var tick = 0; tick < 3; tick++) flight.TickFieldMenuClock();
        Check(JsonSerializer.Serialize(flight.State.FlightMotion) == motion &&
            !host.TickFieldMovementFromInput(0, 0, false, false) && (flight.State.X, flight.State.Y) == atMenu,
            "The actual G owner pauses movement and retains saved turbo through menu clocks.");
        Picture("turbo-menu");
        host.originalFieldMenu!.Update(new(Cancel: true)); Tick();
        Check(flight.State.X == atMenu.X - 4, "Closing G resumes latched turbo without another H press.");
        host.OpenFieldCommandsFromInput();
        Check(host.ConfirmFieldCommandFromInput() == PcFieldCommand.Land, "Air Land still uses its actual menu owner.");
        for (var tick = 0; tick < 128 && flight.FieldFlightActive; tick++) flight.TickFieldFlight();
        Check(!flight.State.Flying && flight.State.FlightMotion is null, "Natural landing discards airborne turbo state.");
        host.OpenFieldCommandsFromInput(); flight.MoveFieldCommandCursor(1); flight.MoveFieldCommandCursor(1);
        Check(host.ConfirmFieldCommandFromInput() == PcFieldCommand.Fly, "Ground Fly still starts the real takeoff.");
        for (var tick = 0; tick < 128 && flight.FieldFlightActive; tick++) flight.TickFieldFlight();
        Check(flight.State.FlightMotion is { Stopped: true, Turbo: false }, "Takeoff starts stopped with source normal speed.");
        var takeoff = flight.State.X; Tick(1, 1); Tick();
        Check(flight.State.X == takeoff + 4, "Takeoff does not inherit the earlier turbo speed.");

        flight = Fixture(); Tick(1, 1, fast: true);
        var modern = flight.Save(); var legacy = JsonNode.Parse(modern)!.AsObject();
        legacy["FlightMotion"]!.AsObject().Remove("Turbo");
        var old = PcSession.Restore(content, legacy.ToJsonString());
        Check(old.State.FlightMotion?.Turbo is null && !JsonNode.Parse(old.Save())!["FlightMotion"]!.AsObject().ContainsKey("Turbo"),
            "An earlier speed-field-free movement save remains canonical with Turbo omitted.");
        var direct = PcSession.Restore(content, modern); direct.MoveFromFieldInput(0);
        host.session = old; host.ResetOrders(); Tick();
        Check(old.Save() == direct.Save(), "A retained actively fast old frame adapts to the same turbo saved future.");
        legacy.Remove("FlightMotion"); old = PcSession.Restore(content, legacy.ToJsonString());
        host.session = old; host.ResetOrders(); Tick();
        Check(old.Save() == direct.Save(), "A legacy save without either latch retains its active fast snapshot at the new input boundary.");

        foreach (var profile in new[]
        {
            (Turbo:false, Rate:0, Fast:false, Stop:false, Slow:true, ExpectedTurbo:false, ExpectedRate:255),
            (Turbo:false, Rate:255, Fast:true, Stop:false, Slow:false, ExpectedTurbo:true, ExpectedRate:0),
            (Turbo:false, Rate:15, Fast:true, Stop:false, Slow:false, ExpectedTurbo:true, ExpectedRate:15),
            (Turbo:true, Rate:0, Fast:false, Stop:false, Slow:true, ExpectedTurbo:false, ExpectedRate:255),
            (Turbo:true, Rate:5, Fast:false, Stop:true, Slow:true, ExpectedTurbo:true, ExpectedRate:5),
            (Turbo:true, Rate:5, Fast:true, Stop:false, Slow:true, ExpectedTurbo:true, ExpectedRate:5)
        })
        {
            flight = Fixture();
            // Declared source-control-only counter preparation. A stopped tick
            // bypasses encounter resolution while exercising the actual input owner.
            flight.State.FlightMotion = new() { Direction = flight.State.Facing, Stopped = true, Turbo = profile.Turbo };
            flight.State.EncounterRate = (byte)profile.Rate;
            // This control-only fixture represents an already loaded field,
            // not a pending scene entry that must initialize its base rate.
            flight.State.FieldEncounterInitialized = true;
            flight = PcSession.Restore(content, flight.Save()); host.session = flight; host.ResetOrders();
            Tick(fast: profile.Fast, stop: profile.Stop, slow: profile.Slow);
            Check(flight.State.FlightMotion?.Turbo == profile.ExpectedTurbo && flight.State.EncounterRate == profile.ExpectedRate,
                "Source speed control retains byte counter wrap, clamp and stop/slow/fast precedence.");
            rateCases++;
        }
        var toggleGame = Fixture();
        host.TickFieldMovementFromInput(1, 1, false, false, toggleFlight: true);
        Check(toggleGame.State.FlightMotion?.Turbo == true, "The first H edge enables turbo.");
        var toggledX = toggleGame.State.X;
        host.TickFieldMovementFromInput(0, 0, false, false);
        Check(toggleGame.State.X == toggledX + 4 && toggleGame.State.FlightMotion?.Turbo == true,
            "Released or held H without another edge retains turbo.");
        host.session = PcSession.Restore(content, toggleGame.Save());
        host.TickFieldMovementFromInput(0, 0, false, false, toggleFlight: true);
        Check(host.session.State.FlightMotion?.Turbo == false, "The next H edge disables saved turbo.");
        toggledX = host.session.State.X;
        host.TickFieldMovementFromInput(0, 0, false, false);
        Check(host.session.State.X == toggledX + 2, "Normal speed persists after releasing the second H press.");
        host.TickFieldMovementFromInput(0, 0, false, false, toggleFlight: true);
        Check(host.session.State.FlightMotion?.Turbo == true, "A third H edge re-enables turbo.");
        host.pendingFlightToggle = true;
        host.ClearPendingFieldMovement();
        Check(!host.pendingFlightToggle, "Each queued H edge is consumed once across multi-tick updates.");
        var terrainStopWitness = false;
        foreach (var mapId in new[] { 0, 5 })
        {
            var map = content.Data.Map(mapId);
            for (var y = 16; y < map.Height - 16 && !terrainStopWitness; y += 4)
            for (var x = 16; x < map.Width - 16 && !terrainStopWitness; x += 4)
            {
                if (map.TerrainAt(x, y) != 0 || map.TerrainAt(x + 8, y) != 2) continue;
                flight = Fixture();
                // Position-only local barrier preparation uses unchanged map data.
                flight.State.Map = mapId; flight.State.X = x; flight.State.Y = y; flight.State.Facing = 3;
                flight.State.FlightMotion = new() { Direction = 3, Stopped = false, Turbo = true };
                flight = PcSession.Restore(content, flight.Save()); host.session = flight; host.ResetOrders();
                var atBarrier = (flight.State.X, flight.State.Y);
                Tick(fast: true);
                Check((flight.State.X, flight.State.Y) == atBarrier && flight.State.FlightMotion is { Stopped: true, Turbo: true },
                    "Source terrain2 stops position while H retains turbo and the stopped body state.");
                Tick();
                Check((flight.State.X, flight.State.Y) == atBarrier, "Turbo release cannot bypass the source terrain stop.");
                Picture("terrain-stop");
                terrainStopWitness = true;
            }
            if (terrainStopWitness) break;
        }
        Check(!host.opened && !host.soundDevice && !host.soundLoaded, "Focused turbo checks open no window or audio device.");
        return new { Passed = true, Checks = checks, SavedFutures = futures, Pictures = pictures, Directions = 4,
            SourceCounterCases = rateCases, SourceTerrainStopWitness = terrainStopWitness,
            SourceTerrainStopScope = "Existing terrain2 adjacent to clear terrain on map0/5, when present; map bytes remain unchanged.",
            TurboPersistsAfterHRelease = true, SeparateKNormalSpeed = true,
            StopPreservesTurbo = true, MenuPreservesTurbo = true, LandingTakeoffResetsTurbo = true,
            Source = "01:80A2/8241/83C9 from fresh IDA receipt15127",
            Assistance = "Private NewGame clear-terrain position and airborne preparation. Six declared stopped-flight counter fixtures. No campaign replay, live stats/cards/RNG edits, player writes or source films.",
            NoGameWindow = true, NoAudioDevice = true };
    }
}
