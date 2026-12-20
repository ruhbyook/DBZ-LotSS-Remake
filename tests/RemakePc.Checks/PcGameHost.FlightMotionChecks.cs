using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakePc;

internal sealed partial class PcGameHost
{
    internal static object VerifyPersistentFlight(PcContent content, string output)
    {
        if (Directory.Exists(output)) throw new IOException("Choose fresh persistent-flight evidence.");
        Directory.CreateDirectory(output);
        using var host = new PcGameHost(content, string.Empty);
        host.title = false;
        var checks = 0;
        var futures = 0;
        var pictures = 0;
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
                if (!game.ToggleFlight()) throw new InvalidDataException("Prepared flight ground clearance changed.");
                found = true;
            }
            Check(found, "The component uses a source-clear local position on the original NewGame map.");
            Check(game.ToggleFlight(), "The fixture enters existing immediate airborne mechanics.");
            var save = game.Save();
            game = PcSession.Restore(content, save);
            Check(game.Save() == save, "Prepared flight position is canonical.");
            host.session = game;
            host.ResetOrders();
            return game;
        }
        void Tick(byte held = 0, byte pressed = 0, bool fast = false, bool stop = false)
        {
            var game = host.session;
            var saved = game.Save();
            var copy = PcSession.Restore(content, saved);
            var before = game.State.Ticks;
            var moved = host.TickFieldMovementFromInput(held, pressed, fast, stop);
            var copied = copy.MoveFromFieldInput(copy.State.Flying ? pressed : held, fast, stop);
            Check(moved == copied && game.Save() == copy.Save(), "Normal host input and its saved public future agree.");
            Check(game.State.Ticks == before + 1, "Exactly one native movement clock advances per input tick.");
            Check(PcSession.Restore(content, game.Save()).Save() == game.Save(), "The next flight state is canonical.");
            futures++;
        }
        void Picture(string name)
        {
            var game = host.session;
            var save = game.Save();
            var pixels = PcFieldRenderer.Render(game, 256, 239);
            var restored = PcSession.Restore(content, save);
            Check(game.Save() == save && pixels.SequenceEqual(PcFieldRenderer.Render(restored, 256, 239)),
                "Flight pose, bob, shadow and fast effects survive a read-only save future.");
            File.WriteAllBytes(Path.Combine(output, name + ".rgba"), pixels);
            File.WriteAllText(Path.Combine(output, name + ".pcsave.json"), save);
            pictures++;
        }
        foreach (var mask in new byte[] { 1, 2, 4, 8 })
        {
            var game = Fixture();
            var x = game.State.X; var y = game.State.Y;
            Tick(mask, mask);
            for (var tick = 0; tick < 5; tick++) Tick();
            var dx = mask == 1 ? 12 : mask == 2 ? -12 : 0;
            var dy = mask == 4 ? 12 : mask == 8 ? -12 : 0;
            Check(game.State.X == x + dx && game.State.Y == y + dy && game.State.FlightMotion is { Stopped: false },
                "Releasing any of the four directions retains its native flight movement.");
            Picture("released-" + mask);
            var turn = mask == 1 ? (byte)8 : mask == 2 ? (byte)4 : mask == 4 ? (byte)1 : (byte)2;
            Tick(turn, turn);
            var afterTurn = (game.State.X, game.State.Y);
            Tick();
            Check((game.State.X, game.State.Y) != afterTurn, "A new direction turns and then remains latched on release.");
        }
        var flight = Fixture();
        Tick(2, 2);
        var beforeStop = flight.State.X;
        Tick(stop: true);
        Check(flight.State.X == beforeStop - 2 && flight.State.FlightMotion is { Stopped: true },
            "Source B/J stops after the current movement step.");
        var stopped = (flight.State.X, flight.State.Y);
        for (var tick = 0; tick < 4; tick++) Tick(held: 2);
        Check((flight.State.X, flight.State.Y) == stopped,
            "A still-held direction cannot restart flight without a new physical edge.");
        Picture("stopped");
        Tick(1, 1, fast: true);
        var fastX = flight.State.X;
        Tick(fast: true);
        Check(flight.State.X == fastX + 4 && flight.State.FastFlightTick == flight.State.Ticks,
            "Held H retains the existing four-pixel fast movement and visual clock.");
        Tick();
        Check(flight.State.X == fastX + 8 && flight.State.FlightMotion?.Turbo == true,
            "Releasing H retains movement and the source turbo speed latch.");
        Picture("fast-release");

        host.OpenFieldCommandsFromInput();
        var atMenu = (flight.State.X, flight.State.Y);
        var menuMotion = JsonSerializer.Serialize(flight.State.FlightMotion);
        var beforeMenuTick = flight.State.Ticks;
        Check(!host.TickFieldMovementFromInput(0, 0, false, false) && flight.State.Ticks == beforeMenuTick,
            "The actual movement handler yields to the G menu.");
        for (var tick = 0; tick < 4; tick++) flight.TickFieldMenuClock();
        Check((flight.State.X, flight.State.Y) == atMenu && JsonSerializer.Serialize(flight.State.FlightMotion) == menuMotion,
            "G pauses position and preserves the flight latch while menu clocks advance.");
        host.originalFieldMenu!.Update(new(Cancel: true));
        Tick();
        Check(flight.State.X == atMenu.X + 4, "Closing G resumes the same latched turbo direction.");
        host.OpenFieldCommandsFromInput();
        Check(host.ConfirmFieldCommandFromInput() == PcFieldCommand.Land && flight.FieldFlightActive,
            "The actual airborne menu starts the source landing owner.");
        for (var tick = 0; tick < 128 && flight.FieldFlightActive; tick++)
        {
            if (tick == 4)
            {
                var copy = PcSession.Restore(content, flight.Save());
                copy.TickFieldFlight();
                flight.TickFieldFlight();
                Check(copy.Save() == flight.Save(), "A landing started from moving flight resumes its exact saved tick.");
                futures++;
            }
            else flight.TickFieldFlight();
        }
        Check(!flight.State.Flying && !flight.FieldFlightActive && flight.State.FlightMotion is null,
            "Natural landing releases airborne movement.");
        host.OpenFieldCommandsFromInput();
        flight.MoveFieldCommandCursor(1); flight.MoveFieldCommandCursor(1);
        Check(host.ConfirmFieldCommandFromInput() == PcFieldCommand.Fly, "Ground Fly retains the real command chooser.");
        for (var tick = 0; tick < 128 && flight.FieldFlightActive; tick++) flight.TickFieldFlight();
        Check(flight.State.Flying && flight.State.FlightMotion is { Stopped: true },
            "Source takeoff finishes stopped until a new direction is pressed.");
        var takeoffPosition = (flight.State.X, flight.State.Y);
        Tick();
        Check((flight.State.X, flight.State.Y) == takeoffPosition, "A released direction does not launch movement after takeoff.");

        flight = Fixture();
        Tick(1, 1);
        var modern = flight.Save();
        var legacy = JsonNode.Parse(modern)!.AsObject();
        legacy.Remove("FlightMotion");
        var old = PcSession.Restore(content, legacy.ToJsonString());
        Check(old.State.FlightMotion is null && !JsonNode.Parse(old.Save())!.AsObject().ContainsKey("FlightMotion"),
            "Older saves retain their absent optional movement metadata.");
        var direct = PcSession.Restore(content, modern);
        direct.MoveFromFieldInput(0);
        host.session = old; host.ResetOrders(); Tick();
        Check(old.Save() == direct.Save(), "An older moving save infers its retained facing at the new input boundary.");
        var oldIdle = PcSession.Restore(content, legacy.ToJsonString());
        var idlePosition = (oldIdle.State.X, oldIdle.State.Y);
        oldIdle.Move(0, 0);
        Check((oldIdle.State.X, oldIdle.State.Y) == idlePosition && oldIdle.State.FlightMotion is null,
            "The existing explicit-step Move API preserves old idle behavior.");
        var malformed = JsonNode.Parse(modern)!.AsObject();
        malformed["FlightMotion"]!["Direction"] = 4;
        var refused = false;
        try { PcSession.Restore(content, malformed.ToJsonString()); }
        catch (InvalidDataException) { refused = true; }
        Check(refused, "A saved flight direction outside the original four is rejected.");
        Check(!host.opened && !host.soundDevice && !host.soundLoaded, "Flight controls open no window or audio device.");
        return new { Passed = true, Checks = checks, SavedFutures = futures, Pictures = pictures,
            Directions = 4, ReleaseKeepsFlight = true, StopAfterCurrentStep = true,
            SourceTurboLatch = true, LegacyExplicitMoveUnchanged = true,
            SourceInput = "01:82E3 D5E latch/1BC stop;01:80A2 post-step B stop;00:97FD menu preserves latch",
            Assistance = "Private NewGame component, local clear-terrain position and direct airborne setup. Actual G/Fly/Land owners and input tick handlers. No earned route, card/stat/RNG edits, player writes or source films.",
            NoGameWindow = true, NoAudioDevice = true };
    }
}
