using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeRuntime.Tests;

public static class PcDendeSummoningContinuityChecks
{
    public sealed record Inputs(string GinyuVictoryInput, string GinyuVictorySha256);
    private static string Json(object value) => JsonSerializer.Serialize(value);
    private static string Sha(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));

    public static object Run(PcContent content, string configPath, string outputDirectory)
    {
        if (Directory.Exists(outputDirectory)) throw new IOException("Choose a fresh Dende seam output folder.");
        Directory.CreateDirectory(outputDirectory);
        var input = JsonSerializer.Deserialize<Inputs>(File.ReadAllText(configPath))
            ?? throw new InvalidDataException("Missing Dende seam inputs.");
        var bytes = File.ReadAllBytes(input.GinyuVictoryInput);
        var checks = 0;
        var futures = 0;
        var moves = 0;
        var rounds = 0;
        var storyTicks = 0;
        var pages = 0;
        void Check(bool value, string message)
        {
            checks++;
            if (!value) throw new InvalidDataException(message);
        }
        void Step(PcSession session, Action<PcSession> action)
        {
            var save = session.Save();
            var loaded = PcSession.Restore(content, save);
            Check(loaded.Save() == save, "The connected guest handoff has a canonical predecessor.");
            action(session);
            action(loaded);
            Check(session.Save() == loaded.Save() && PcSession.Restore(content, session.Save()).Save() == session.Save(),
                "The connected guest handoff has the exact saved public future.");
            futures++;
        }

        Check(Sha(bytes) == input.GinyuVictorySha256, "Use the immutable retained Ginyu victory predecessor.");
        // This is the existing village rectangle component, with its real
        // public constructor. No Dende fields are assigned by this helper.
        var village = PcSession.New(content, skipOpening: true);
        village.State.TestAssisted = true;
        village.State.Map = 9;
        village.State.X = 808;
        village.State.Y = 256;
        village.State.WorldPlayerGroup = 1;
        village.State.Party = [PcFighter.Create(content.Data, 9, 1, 9)];
        Check(village.State.Party.All(row => row.Curve != 11) && village.State.StoredParty.All(row => row.Curve != 11),
            "The public village entry begins with no preconstructed Dende.");
        Step(village, copy => copy.Move(0, 0));
        Check(village.State.Story?.Village is { Phase: PcVillagePhase.Prelude },
            "Normal grounded field contact enters the actual village prelude.");
        Step(village, copy => copy.TickStory());
        var created = village.State.StoredParty.Single(row => row.Curve == 11);
        Check(created is { Id: 97, Level: 1, Hp: 55, MaxHp: 55, Ki: 10, MaxKi: 10, Bp: 10, Experience: 0 } &&
            Json(created) == Json(village.State.Party.Single(row => row.Curve == 11)),
            "Script16/native1C creates and native49 stores the source-qualified actual level1 guest.");
        var createdJson = Json(created);
        var physicalJson = Json(BattleRecordSnapshot.FromRecord(created.ToRecord(content.Data)));
        File.WriteAllText(Path.Combine(outputDirectory, "public-village-created-dende.json"), createdJson);
        File.WriteAllText(Path.Combine(outputDirectory, "public-village-created.pcsave.json"), village.Save());

        var node = JsonNode.Parse(bytes)!.AsObject();
        node["Content"] = content.Identity;
        var game = PcSession.Restore(content, node.ToJsonString());
        Check(game.State.Story?.GinyuParty is { Phase: PcGinyuPartyPhase.CinematicRequest } &&
            game.State.StoredParty.All(row => row.Curve != 11),
            "The retained assisted Ginyu component has its documented missing guest before the declared splice.");
        // Correct only this old component ancestor, before any Ginyu return or
        // cave action. The carried record was produced by the real public
        // constructor above. No guest is created or repaired at summoning.
        game.State.TestAssisted = true;
        game.State.StoredParty.Add(JsonSerializer.Deserialize<PcFighter>(createdJson)!);
        void GuestUnchanged()
            => Check(Json(game.State.StoredParty.Single(row => row.Curve == 11)) == createdJson,
                "The exact public-created stored Dende survives this connected native handoff.");
        void Save(string name)
        {
            GuestUnchanged();
            Check(PcSession.Restore(content, game.Save()).Save() == game.Save(), "Connected checkpoint is canonical.");
            File.WriteAllText(Path.Combine(outputDirectory, name + ".pcsave.json"), game.Save());
        }
        Save("01-ginyu-victory-with-public-dende");
        for (var guard = 0; game.State.Story is not null; guard++)
        {
            Check(guard < 1500, "Ginyu victory returns ordinary field control.");
            if (game.NamekStoryConfirmation)
            {
                Step(game, copy => copy.ContinueNamekStoryPage());
                pages++;
            }
            else
            {
                if ((guard & 31) == 0) Step(game, copy => copy.TickStory()); else game.TickStory();
                storyTicks++;
            }
            GuestUnchanged();
        }
        Check(game.State.Map == 16 && game.State.Phase == PcPhase.Field && game.QuestFlag(12) && !game.QuestFlag(10),
            "Real native2A returns the post-Ginyu field with its guest bank intact.");
        Save("02-post-ginyu-field");

        // Reuse the existing CopyFriezaChecks terrain-only flight recipe.
        // Encounter suppression is its declared movement-component assistance.
        void FlyTo(int targetX, int targetY)
        {
            if (!game.State.Flying) Step(game, copy => Check(copy.ToggleFlight(), "Public flight starts."));
            var canStand = typeof(PcSession).GetMethod("CanStand", BindingFlags.Instance | BindingFlags.NonPublic)!
                .CreateDelegate<Func<int, int, bool, int, bool>>(game);
            var start = (game.State.X, game.State.Y);
            var target = (targetX, targetY);
            var queue = new Queue<(int X, int Y)>();
            var previous = new Dictionary<(int, int), ((int, int) Parent, int Dx, int Dy)>();
            queue.Enqueue(start);
            previous[start] = (start, 0, 0);
            while (queue.Count > 0 && !previous.ContainsKey(target))
            {
                var at = queue.Dequeue();
                foreach (var (dx, dy, direction) in new[] { (0, -1, 1), (-1, 0, 2), (1, 0, 3), (0, 1, 0) })
                {
                    var next = (at.X + dx * 8, at.Y + dy * 8);
                    if (previous.ContainsKey(next) || !Enumerable.Range(0, 2).All(offset =>
                        canStand(at.X + dx * offset * 4, at.Y + dy * offset * 4, true, direction))) continue;
                    previous[next] = (at, dx, dy);
                    queue.Enqueue(next);
                }
            }
            Check(previous.ContainsKey(target), "The existing terrain recipe reaches its real cave waypoint.");
            var path = new List<(int Dx, int Dy)>();
            for (var at = target; at != start;)
            {
                var step = previous[at];
                path.Add((step.Dx, step.Dy));
                at = step.Parent;
            }
            path.Reverse();
            foreach (var (dx, dy) in path)
                for (var step = 0; step < 2; step++) Move(dx, dy, true);
            Check((game.State.X, game.State.Y) == target, "Public flight arrives at the exact existing waypoint.");
            Step(game, copy => Check(copy.ToggleFlight(), "Public landing succeeds."));
        }
        void Move(int dx, int dy, bool fast = false)
        {
            game.State.EncounterDelay = 59;
            var previousMap = game.State.Map;
            var hadStory = game.State.Story is not null;
            var moved = game.Move(dx, dy, fast);
            Check(moved || game.State.Map != previousMap || !hadStory && game.State.Story is not null,
                "Public movement advances on legal terrain or hands off to the real warp/story owner.");
            GuestUnchanged();
            moves++;
        }
        FlyTo(1840, 688);
        for (var step = 0; step < 16 && game.State.Map == 16; step++) Move(0, -1);
        Check(game.State.Map == 17 && game.State.Story is null, "The real cave warp enters normal field control.");
        FlyTo(352, 1504);
        for (var step = 0; step < 24 && game.State.Story is null; step++) Move(0, -1);
        Check(game.State.Phase == PcPhase.Battle && game.State.Battle?.Encounter == 88,
            "Normal cave contact starts the actual Copy-Frieza encounter.");
        Save("03-copy-frieza-planning");
        while (game.State.Phase == PcPhase.Battle)
        {
            Check(rounds < 5, "The actual cave resolves by KO or its original five-round return.");
            var orders = game.PlanningPlayers.Take(5).Select((player, card) => new PcOrder(player, card, 0, 0)).ToArray();
            Check(orders.Length > 0 && orders.All(order => game.AvailableSkills(order.Player, order.Card).Contains(0) &&
                game.BattleOrderTargets(order.Player, order.Card, 0).Contains(0)),
                "Only actual legal current physical orders are submitted.");
            Step(game, copy => copy.CommitRound(orders));
            while (game.State.Battle is { } battle && battle.EventCursor < battle.Events.Count) game.AdvanceEvent();
            GuestUnchanged();
            rounds++;
        }
        if (game.State.Phase == PcPhase.Victory) Step(game, copy => PcBattleDropChecks.FinishVictory(copy));
        Check(game.State.Phase == PcPhase.Field && game.State.Story?.CopyFrieza is { Phase: PcCopyFriezaPhase.RevealRequest },
            "The real battle outcome owns its reveal and any original reward.");
        var timedExit = game.State.Story!.CopyFrieza!.TimedExit;
        Save("04-real-copy-frieza-reveal");
        for (var guard = 0; game.State.Story is not null; guard++)
        {
            Check(guard < 1200, "The actual reveal and six ball receipts return field control.");
            if (game.State.Dialogue is not null)
            {
                Check(game.State.Dialogue.PendingGift is null, "Existing inventory receives the actual balls without new supplies.");
                Step(game, copy => copy.AdvanceDialogue());
                pages++;
            }
            else
            {
                if ((guard & 31) == 0) Step(game, copy => copy.TickStory()); else game.TickStory();
                storyTicks++;
            }
            GuestUnchanged();
        }
        Save("05-real-cave-field");
        Step(game, copy => Check(copy.ToggleFlight(), "Post-cave flight starts."));
        while (game.State.Y > 32) Move(0, -1, true);
        while (game.State.X < 384) Move(1, 0, true);
        Step(game, copy => Check(copy.ToggleFlight(), "Public cave exit landing succeeds."));
        for (var step = 0; step < 24 && game.State.Map == 17; step++) Move(0, -1);
        Check(game.State.Map == 16 && game.State.PendingFieldScript == 52 && game.State.Story is null,
            "The real cave exit requests source script34 outside summoning.");
        Save("06-outside-summoning-with-original-dende");

        var missing = PcSession.Restore(content, game.Save());
        missing.State.StoredParty.RemoveAll(row => row.Curve == 11);
        var missingSave = missing.Save();
        var rejected = false;
        try { missing.TickStory(); }
        catch (NotSupportedException) { rejected = true; }
        Check(rejected && missing.Save() == missingSave,
            "The existing missing-record guard remains atomic and creates no replacement guest.");
        var ready = JsonSerializer.Deserialize<PcFighter>(createdJson)!;
        ready.BodyFlags = 0xC0;
        ready.Unavailable = false;
        ready.PowerCard = null;
        var resources = Json(new { game.State.Inventory, game.State.Hand, game.State.Zeni,
            game.State.AttackRandom, game.State.DefenseRandom, game.State.StoredGravityWins });
        Step(game, copy => copy.TickStory());
        Check(game.State.Story?.Summoning is { Phase: PcSummoningPhase.Intro } && game.State.Dialogue?.Script == 243,
            "The ordinary public story tick starts summoning through opcode2B identity0B.");
        var active = game.State.Party.Single(row => row.Curve == 11);
        var stored = game.State.StoredParty.Single(row => row.Curve == 11);
        Check(Json(active) == Json(ready) && Json(stored) == Json(ready) &&
            Json(BattleRecordSnapshot.FromRecord(active.ToRecord(content.Data))) == physicalJson,
            "Summoning readies and restores the exact original Dende record, with unchanged physical bytes and HP/Ki/BP/XP.");
        Check(resources == Json(new { game.State.Inventory, game.State.Hand, game.State.Zeni,
            game.State.AttackRandom, game.State.DefenseRandom, game.State.StoredGravityWins }),
            "Guest restoration preserves all actual cave supplies, cards, money, RNG and gravity counters.");
        File.WriteAllText(Path.Combine(outputDirectory, "07-summoning-intro.pcsave.json"), game.Save());
        File.WriteAllText(Path.Combine(outputDirectory, "summoning-active-dende.json"), Json(active));
        Check(Sha(File.ReadAllBytes(input.GinyuVictoryInput)) == input.GinyuVictorySha256,
            "The retained old component input remains byte-for-byte unchanged.");
        return new { Passed = true, Checks = checks, SavedFutures = futures, PublicMoves = moves,
            ActualCopyFriezaRounds = rounds, TimedExit = timedExit, StoryTicks = storyTicks, Confirmations = pages,
            InputSha256 = input.GinyuVictorySha256, PublicConstructedDendeSha256 = Sha(System.Text.Encoding.UTF8.GetBytes(createdJson)),
            OriginalPhysicalRecordSha256 = Sha(System.Text.Encoding.UTF8.GetBytes(physicalJson)),
            Assistance = "Existing assisted Ginyu predecessor receives only the exact guest made by two public village steps. This declared ancestry splice replaces the old late summoning record repair. Existing movement component suppresses encounters through EncounterDelay59. No continuation HP/BP/Ki/card/RNG/storyflag/outcome/stock edits.",
            ContinuousEarlierNamekCampaign = false, RuntimeFixRequired = false, SourceCpuExecuted = false };
    }
}
