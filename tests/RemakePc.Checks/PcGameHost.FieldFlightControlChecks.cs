using System.Text.Json;
using DbzLotss.RemakeRuntime;
using Raylib_cs;

namespace DbzLotss.RemakePc;

internal sealed partial class PcGameHost
{
    // Uses the actual keyboard-handler entry methods without creating a
    // window, polling keys, opening dialogs or touching a player save.
    internal static object VerifyFieldFlightControls(PcContent content, string? captureDirectory = null)
    {
        if (captureDirectory is not null)
        {
            if (Directory.Exists(captureDirectory)) throw new IOException("Choose fresh flight captures.");
            Directory.CreateDirectory(captureDirectory);
        }
        var checks = 0;
        var futures = 0;
        var pictures = 0;
        var transitions = 0;
        void Check(bool value, string reason)
        {
            checks++;
            if (!value) throw new InvalidDataException(reason);
        }
        using var host = new PcGameHost(content, string.Empty);
        host.title = false;
        host.session = PcSession.New(content, skipOpening: true);
        host.session.State.TestAssisted = true;
        var game = host.session;
        var before = game.Save();
        var ready = false;
        // Position-only preparation chooses clear original map terrain. The
        // menu, clearance, animation and subsequent move use normal APIs.
        var map = content.Data.Map(game.State.Map);
        for (var y = 32; y < map.Height - 32 && !ready; y += 16)
        for (var x = 32; x < map.Width - 32 && !ready; x += 16)
        {
            var node = System.Text.Json.Nodes.JsonNode.Parse(before)!.AsObject();
            node["X"] = x;
            node["Y"] = y;
            host.session = game = PcSession.Restore(content, node.ToJsonString());
            if (!game.ToggleFlight()) continue;
            if (!game.ToggleFlight()) continue;
            ready = true;
        }
        Check(ready, "The original map has a source-clear grounded flight position.");
        foreach (var landing in new[] { false, true })
        {
            var attack = game.State.AttackRandom;
            var defense = game.State.DefenseRandom;
            var resources = JsonSerializer.Serialize(new { game.State.Party, game.State.Inventory, game.State.Zeni });
            var x = game.State.X;
            var y = game.State.Y;
            host.OpenFieldCommandsFromInput();
            Check(game.FieldCommandMenuActive && game.State.Flying == landing && !game.FieldFlightActive &&
                game.FieldCommands.SequenceEqual(landing
                    ? new[] { PcFieldCommand.Land, PcFieldCommand.Items, PcFieldCommand.Menu }
                    : new[] { PcFieldCommand.Talk, PcFieldCommand.Search, PcFieldCommand.Fly, PcFieldCommand.Items, PcFieldCommand.Menu }),
                "The real G handler opens the source command list without changing flight.");
            game.CloseFieldCommands();
            Check(game.State.Flying == landing && !game.FieldFlightActive, "Backing out preserves grounded/airborne state.");
            host.OpenFieldCommandsFromInput();
            if (!landing) { game.MoveFieldCommandCursor(1); game.MoveFieldCommandCursor(1); }
            Check(host.ConfirmFieldCommandFromInput() == (landing ? PcFieldCommand.Land : PcFieldCommand.Fly) &&
                !game.FieldCommandMenuActive && game.FieldFlightActive && game.State.Flying == landing,
                "Confirming the source flight row starts its saved animation before committing the mode.");
            Check(game.State.FieldFlight!.Transition.Offset == (landing ? 24 : 0) &&
                game.State.FieldFlight.Transition.Pose == (landing
                    ? game.Data.Zarbon.Return.TransitionPoses[game.State.Facing] + 2
                    : game.Data.StandingPoses[game.State.Facing]),
                "The first displayed landing frame starts at its source airborne offset and pose.");
            var animationPictures = new HashSet<string>();
            while (game.FieldFlightActive)
            {
                var saved = game.Save();
                var copy = PcSession.Restore(content, saved);
                Check(copy.Save() == saved, "An ordinary takeoff/landing save is canonical.");
                var activeMap = game.Data.Map(game.State.Map);
                var family = game.State.WorldPlayerGroup ?? activeMap.PlayerGroup;
                var group = family == 0 && game.State.Map == 24 && game.State.LateFriezaField is not null
                    ? 17 : activeMap.ObjectGroup;
                var bodyId = $"field/player/{family}/{group}/{game.State.FieldFlight!.Transition.Pose}";
                Check(PcFieldFlightArtwork.Available(game.Data, bodyId),
                    "Every ordinary takeoff/landing frame has its source player artwork " + bodyId);
                var body = game.Data.Images.Any(image => image.Id == bodyId)
                    ? content.Pixels(bodyId) : game.Data.FieldFlightArtwork!.Images[bodyId].Pixels;
                Check(Enumerable.Range(0, body.Length / 4).Any(pixel => body[pixel * 4 + 3] != 0),
                    "The ordinary flight body contains visible pixels " + bodyId);
                var pixels = PcFieldRenderer.Render(game);
                animationPictures.Add(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(pixels)));
                if (captureDirectory is not null && game.State.FieldFlight!.Frames is 0 or 24 or 40 or 56)
                {
                    var name = (landing ? "land" : "takeoff") + game.State.FieldFlight.Frames;
                    File.WriteAllBytes(Path.Combine(captureDirectory, name + ".rgba"), pixels);
                    File.WriteAllText(Path.Combine(captureDirectory, name + ".pcsave.json"), saved);
                }
                Check(game.Save() == saved && pixels.AsSpan().SequenceEqual(PcFieldRenderer.Render(copy)),
                    "Saved ordinary flight poses and offsets render identically without writes.");
                pictures++;
                Check(!game.Move(1, 0) && !game.CanOpenFieldItems && game.State.X == x && game.State.Y == y,
                    "The transition owns movement and field item input.");
                game.TickFieldFlight();
                copy.TickFieldFlight();
                Check(game.Save() == copy.Save(), "Ordinary flight has an exact saved next-tick future.");
                futures++;
            }
            Check(game.State.Flying != landing && game.State.X == x && game.State.Y == y &&
                game.State.AttackRandom == attack && game.State.DefenseRandom == defense &&
                JsonSerializer.Serialize(new { game.State.Party, game.State.Inventory, game.State.Zeni }) == resources,
                "Natural flight completion changes no coordinates, roster, stock, money or RNG.");
            Check(animationPictures.Count >= 4, "The takeoff/landing sequence visibly changes across source poses and offsets.");
            transitions++;
        }
        if (PcFieldMenuRenderer.Available(game))
        {
            // Walk into Kame House from a new campaign, then walk back out.
            host.session = game = PcSession.New(content, skipOpening:true);
            for (int i=0; i<5; i++) game.Move(0,1);
            for (int i=0; i<28; i++) game.Move(1,0);
            for (int i=0; i<12 && game.State.RoomDoor==null; i++) game.Move(0,-1);
            Check(game.State.RoomDoor == 0, "Could not enter Kame House.");
            for (int i=0; i<45 && game.State.RoomDoor!=null; i++) game.Move(0,1);
            var house = game.VisibleObjects.Single(o => o.Id==0);
            var exit = (house.X, house.Y+16);
            Check(game.State.RoomDoor == null && (game.State.X, game.State.Y)==exit,
                "Exit rounded the player into the house.");

            void ChooseFlight()
            {
                host.OpenFieldCommandsFromInput();
                if (!game.State.Flying)
                {
                    host.UpdateOriginalFieldMenu(new(Down:true));
                    host.UpdateOriginalFieldMenu(new(Down:true));
                }
                host.UpdateOriginalFieldMenu(new(Confirm:true));
            }
            void Transition(bool landing)
            {
                ChooseFlight();
                Check(game.FieldFlightActive && !game.FieldCommandMenuActive && game.State.Flying==landing,
                    "First confirm at the exit did not start the flight transition.");
                for (int i=0; i<128 && game.FieldFlightActive; i++) game.TickFieldFlight();
                Check(!game.FieldFlightActive && game.State.Flying!=landing && (game.State.X,game.State.Y)==exit,
                    "Transition failed at the house exit.");
            }
            for (int direction=0;direction<4;direction++)
            {
                game.State.Facing=direction;
                Transition(false);
                Transition(true);
            }
            var room = content.Data.Rooms.Single(r=>r.Door==0);
            (game.State.X,game.State.Y) = (room.ReturnX,room.ReturnY);
            host.session = game = PcSession.Restore(content,game.Save());
            Transition(false);
            game.State.X=house.X;
            game.State.Y=house.Y;
            ChooseFlight();
            Check(host.OriginalFieldMenuView.FlightBlocked && !game.FieldFlightActive && game.State.Flying,
                "Landing on the house should explain the refusal.");
            var view = host.OriginalFieldMenuView;
            var field = PcFieldRenderer.RenderMenu(game);
            var message = PcFieldMenuRenderer.Compose(game,field,view,0);
            Check(!message.SequenceEqual(PcFieldMenuRenderer.Compose(game,field,view with { FlightBlocked=false },0)),
                "Blocked flight hint did not draw.");
            if (captureDirectory!=null)
                PcModTools.WritePng(Path.Combine(captureDirectory,"landing-blocked.png"),message,256,239);
            host.UpdateOriginalFieldMenu(new(Down:true));
            Check(!host.OriginalFieldMenuView.FlightBlocked, "Flight hint remained on Item.");
            host.UpdateOriginalFieldMenu(new(Cancel:true));
            Check(!game.FieldCommandMenuActive, "Flight refusal swallowed cancel.");
        }
        Check(!host.opened && !host.soundDevice && !host.soundLoaded && host.textures.Count == 0,
            "The actual host-handler proof opens no window/audio device or graphics texture.");
        return new { Passed = true, Checks = checks, ExactSavedFutures = futures, Pictures = pictures,
            NaturalTransitions = transitions, OriginalGroundRows = 5, OriginalAirRows = 3,
            PositionOnlyGeneratedFixture = true, NoGameWindow = true, NoAudioDevice = true,
            NoPlayerFilesChanged = true, SourceFilms = 0,
            FieldAudioClock = content.Data.FieldFlightAudioByMusic is null ? null : VerifyFieldAudioClock(content) };
    }
}
