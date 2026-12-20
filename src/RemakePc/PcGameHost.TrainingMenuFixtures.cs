using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakePc;

internal sealed partial class PcGameHost
{
    // Private component preparation copied from the existing three training
    // checks. No player save or campaign route is used by this fixture factory.
    private static string CreateTrainingMenuFixture(PcContent content, int kind, string output)
    {
        var game = PcSession.New(content, skipOpening: true);
        var data = content.Data;
        game.State.TestAssisted = true;
        if (kind == 0)
        {
            game.State.Map = 7;
            game.State.X = 128;
            game.State.Y = 95;
            game.State.Facing = 1;
            var goku = PcFighter.Create(data, 0, 0, 8);
            goku.Hp = goku.MaxHp = 1000;
            goku.Bp = 100000;
            game.State.Party = [goku];
            game.State.StoredParty = [PcFighter.Create(data, 9, 1, 9), PcFighter.Create(data, 1, 2, 8)];
            game.State.StoryFlags.Add("chapter:king-kai");
            Canonical();
            game.Talk();
            Pages();
            if (!game.InKingKaiTraining) throw new InvalidDataException("King Kai Talk did not enter training.");
        }
        else
        {
            game.State.Map = 61;
            game.State.RoomDoor = 158;
            game.State.WorldPlayerGroup = 0;
            game.State.X = 128;
            game.State.Y = kind == 1 ? 139 : 142;
            game.State.Facing = 1;
            game.State.Party = [PcFighter.Create(data, 57, 0, kind == 1 ? 17 : 27)];
            game.State.StoredParty = [PcFighter.Create(data, 9, 1, 20)];
            game.State.GokuShipField = new() { NamekOrder = [1] };
            if (kind == 1)
            {
                game.State.Story = new()
                {
                    Stage = PcStoryStage.NamekGravitySetup,
                    Gravity = new() { Setting = 0, Phase = PcGravityPhase.Entry, SceneRequested = true, StartDay = 0 }
                };
                Canonical();
                for (var tick = 0; tick < 66; tick++) game.TickStory();
                if (!game.InGravityTraining) throw new InvalidDataException("Gravity entry did not reach Commands.");
            }
            else if (kind == 2)
            {
                game.State.KingKaiStage = 3;
                var piccolo = PcFighter.Create(data, 1, 2, 6);
                piccolo.Hp = 0;
                piccolo.Ki = 1;
                piccolo.Unavailable = true;
                game.State.StoredParty.Add(piccolo);
                foreach (var curve in Enumerable.Range(3, 4))
                {
                    var identity = curve == 3 ? 3 : curve == 4 ? 5 : curve == 5 ? 6 : 7;
                    game.State.StoredParty.Add(PcFighter.Create(data, identity, curve, 12));
                }
                game.State.GokuShipField.NamekOrder = [1, 3, 4, 5, 6];
                game.State.GokuShipField.GravityWins[0] = 5;
                game.State.StoryFlags.UnionWith(["quest:0", "quest:8", "quest:29", "quest:64", "quest:128", "quest:130", "quest:197"]);
                game.State.Story = new()
                {
                    Stage = PcStoryStage.NamekGravitySetup,
                    Gravity = new() { Phase = PcGravityPhase.PiccoloMapRequest, SceneRequested = true, StartDay = 4, Won = true }
                };
                Canonical();
                for (var tick = 0; tick < 81; tick++) game.TickStory();
                if (game.State.PiccoloField is null || game.State.Story is not null || game.State.Map != 1)
                    throw new InvalidDataException("The prepared fifth-day entry did not reach Piccolo's field.");
                // The exact contact reached by FaceKai in PcNamekPiccoloChecks.
                // Position preparation is declared alongside the chapter projection.
                game.State.X = 117;
                game.State.Y = 78;
                game.State.Facing = 3;
                Canonical();
                game.Talk();
                if (game.State.Dialogue?.Script != 335) throw new InvalidDataException("Piccolo Talk missed Kai's actual offer.");
                Pages();
                for (var tick = 0; tick < 66; tick++) game.TickStory();
                if (game.State.Dialogue?.Script != 301) throw new InvalidDataException("Piccolo entry missed the card-limit instructions.");
                Pages();
                if (!game.InPiccoloTraining) throw new InvalidDataException("Piccolo instructions did not release Commands.");
            }
            else throw new ArgumentOutOfRangeException(nameof(kind));
        }
        Canonical();
        var menu = kind == 0 ? game.State.KingKaiMenu : kind == 1
            ? game.State.Story!.Gravity!.Menu : game.State.Story!.Piccolo!.Menu;
        if (game.State.Phase != PcPhase.Battle || game.State.Battle is not { } battle ||
            battle.EventCursor != battle.Events.Count || menu != PcKingKaiMenu.Commands)
            throw new InvalidDataException("The private fixture has no stable training Commands owner.");
        var name = kind == 0 ? "king-kai" : kind == 1 ? "gravity" : "piccolo";
        var path = Path.Combine(output, name + "-prepared-commands.pcsave.json");
        if (File.Exists(path)) throw new IOException("Preserve earlier prepared training fixtures.");
        File.WriteAllText(path, game.Save());
        return path;

        void Canonical()
        {
            var saved = game.Save();
            var restored = PcSession.Restore(content, saved);
            if (restored.Save() != saved) throw new InvalidDataException("Prepared training save is not canonical.");
            game = restored;
        }
        void Pages()
        {
            for (var page = 0; page < 24 && game.State.Dialogue is not null; page++) game.AdvanceDialogue();
            if (game.State.Dialogue is not null) throw new InvalidDataException("Prepared training instructions did not finish.");
        }
    }
}
