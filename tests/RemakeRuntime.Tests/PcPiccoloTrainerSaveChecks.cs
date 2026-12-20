using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

internal static class PcPiccoloTrainerSaveChecks
{
    private const string FixtureSha256 = "C2BA825AECA57771B7C7A8034998A97774DD490B3BCA4E56BA2217DF757DE646";

    internal static object Run(PcContent content, string fixturePath, string destination, bool baseline = false)
    {
        var input = File.ReadAllBytes(fixturePath);
        var checks = 0;
        var futures = 0;
        var guards = 0;
        var moves = 0;
        var saves = new List<string>();
        void Check(bool value, string reason)
        {
            checks++;
            if (!value) throw new InvalidOperationException(reason);
        }
        Check(Hash(input) == FixtureSha256, "Expected the exact retained Piccolo returned-field checkpoint.");
        if (Directory.Exists(destination)) throw new IOException("Choose a fresh Piccolo trainer evidence directory.");
        Directory.CreateDirectory(destination);
        var seed = PcSession.Restore(content, System.Text.Encoding.UTF8.GetString(input));
        Check(seed.State is { Map: 22, WorldPlayerGroup: 2, RoomDoor: null, Flying: false,
            Story: null, Battle: null, Dialogue: null, PendingFieldScript: null,
            FirstFriezaField: { Arrived: true, Fused: false } } && seed.State.Party[0].Curve == 2,
            "The checkpoint has actual playable Piccolo and his retained first-Frieza field.");
        var field = JsonSerializer.Serialize(seed.State.FirstFriezaField);
        var resources = Resources(seed);
        void WriteSave(PcSession game, string name)
        {
            var path = Path.Combine(destination, name + ".pcsave.json");
            PcSaveFiles.Write(game, path);
            Check(PcSaveFiles.Read(content, path).Save() == game.Save(), "The real file-save path preserves the current boundary.");
            saves.Add(path);
        }
        void Step(PcSession game, Action<PcSession> action)
        {
            var before = game.Save();
            var copy = PcSession.Restore(content, before);
            Check(copy.Save() == before, "The public action starts from canonical saved state.");
            action(game);
            action(copy);
            Check(game.Save() == copy.Save(), "The action has the exact restored future.");
            Check(PcSession.Restore(content, game.Save()).Save() == game.Save(), "The public result restores canonically.");
            futures++;
        }
        void Reject(PcSession game, Action<PcOptionalTraining> mutate)
        {
            var changed = JsonSerializer.Deserialize<PcSave>(game.Save())!;
            mutate(changed.Story!.OptionalTraining!);
            try { PcSession.Restore(content, JsonSerializer.Serialize(changed)); }
            catch (InvalidDataException) { guards++; return; }
            throw new InvalidOperationException("A malformed trainer owner bypassed its independent validator.");
        }
        object Result(bool passed, int door, string? failure = null) => new
        {
            Passed = passed, Stage = "PiccoloTrainerSave", Baseline = baseline, Failure = failure,
            Door = door, Checks = checks, SavedFutures = futures, MalformedGuards = guards,
            PublicWalkingSteps = moves, Checkpoints = saves,
            Fixture = Path.GetFullPath(fixturePath), FixtureSha256,
            RuntimeSha256 = Hash(File.ReadAllBytes(typeof(PcSession).Assembly.Location)),
            Assistance = "Retained assisted first-Frieza ancestry. Only local outdoor player position/facing and TestAssisted are changed for entry. Interior approach, Talk, choices and exits use public controls.",
            PaidAdmissions = 0, KiExercises = 0, NewResourceEdits = false,
            WholeCampaignAccepted = false
        };
        foreach (var door in new[] { 71, 73 })
        {
            var game = PcSession.Restore(content, seed.Save());
            var room = content.Data.Rooms.Single(r => r.Door == door);
            var trainer = room.Npcs.Single(n => n.Id == 26);
            Check(room is { ExteriorMap: 22, Map: 48, SpawnX: 128, SpawnY: 168 } &&
                  trainer is { X: 128, Y: 93, TriggerScript: null },
                "The actual map22 venue contains the source NPC26 trainer.");
            // Local position-only assistance places the existing player outside
            // the real door. No map, room, roster, stock, quest or RNG is edited.
            game.State.TestAssisted = true;
            game.State.X = room.ReturnX;
            game.State.Y = room.ReturnY;
            game.State.Facing = 1;
            game = PcSession.Restore(content, game.Save());
            Step(game, session => session.Move(0, -1));
            moves++;
            Check(game.State.RoomDoor == door && game.State is { Map: 48, X: 128, Y: 168 } && game.State.Story is null,
                "A public walking contact enters the actual trainer room.");
            for (var i = 0; i < 53; i++)
            {
                Step(game, session => Check(session.Move(0, -1), "The public room approach moves one pixel."));
                moves++;
            }
            Check(game.State is { X: 128, Y: 115, Facing: 1 } && game.State.Dialogue is null,
                "Walking reaches the original counter-facing Talk pose.");
            Check(Resources(game) == resources && JsonSerializer.Serialize(game.State.FirstFriezaField) == field,
                "Venue entry and walking preserve the actual resources and first-Frieza return.");
            WriteSave(game, "door" + door + "-before-talk");
            var preTalk = game.Save();
            game.Talk();
            Check(game.State.Story?.OptionalTraining is { Phase: PcOptionalTrainingPhase.Offer, Fee: 0, Wave: 0 } &&
                  game.State.Dialogue is { Script: 29, Operation: 1, Choice: null },
                "Public Talk opens the ordinary free trainer offer.");
            if (baseline)
            {
                var attempted = Path.Combine(destination, "trainer-offer-rejected.pcsave.json");
                string? failure = null;
                try { PcSaveFiles.Write(game, attempted); }
                catch (InvalidDataException error) { failure = error.Message; }
                Check(failure == "Invalid Piccolo free field." && !File.Exists(attempted),
                    "The previous runtime rejects the normal public offer before writing a save.");
                File.WriteAllText(Path.Combine(destination, "actual-rejected-offer.json"), game.Save());
                Check(File.ReadAllBytes(fixturePath).AsSpan().SequenceEqual(input), "The original fixture stays byte-identical.");
                return Result(false, door, failure);
            }
            var duplicate = PcSession.Restore(content, preTalk);
            duplicate.Talk();
            Check(duplicate.Save() == game.Save(), "Normal Talk has the same saved public future.");
            WriteSave(game, "door" + door + "-offer");
            Reject(game, n => n.Door = door == 71 ? 73 : 71);
            Reject(game, n => n.Npc = 25);
            Reject(game, n => n.X = -1);
            Reject(game, n => n.Phase = PcOptionalTrainingPhase.KiExercise);
            Step(game, session => session.AdvanceDialogue());
            Check(game.State.Dialogue is { Script: 29, Operation: 2, Choice: 6 }, "The original offer reaches its Yes/No gate.");
            WriteSave(game, "door" + door + "-choice");
            Step(game, session => session.ChooseDialogue(1));
            Check(game.State.Story?.OptionalTraining?.Phase == PcOptionalTrainingPhase.Leaving,
                "Choosing No follows the free leaving branch.");
            WriteSave(game, "door" + door + "-declined");
            Step(game, session => session.AdvanceDialogue());
            Check(game.State.Story is null && game.State.Dialogue is null && game.CanOpenFieldItems,
                "Closing the trainer's farewell returns ordinary room control.");
            Step(game, session => session.ExitRoom());
            Check(game.State.Map == 22 && game.State.RoomDoor is null && game.State.X == room.ReturnX &&
                  game.State.Y == room.ReturnY && game.CanOpenFieldItems &&
                  JsonSerializer.Serialize(game.State.FirstFriezaField) == field && Resources(game) == resources,
                "Public exit retains Piccolo's first-Frieza continuation, exact resources and unspent allowance.");
            WriteSave(game, "door" + door + "-returned-field");
        }
        Check(File.ReadAllBytes(fixturePath).AsSpan().SequenceEqual(input), "The input is preserved byte for byte.");
        return Result(true, 73);
    }

    private static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
    private static string Resources(PcSession game) => JsonSerializer.Serialize(new
    {
        game.State.Party, game.State.StoredParty, game.State.Inventory, game.State.Hand,
        game.State.StoryFlags, game.State.Zeni, game.State.AttackRandom, game.State.DefenseRandom,
        game.State.TrainingAllowance, game.State.StoredGravityWins
    });
}
