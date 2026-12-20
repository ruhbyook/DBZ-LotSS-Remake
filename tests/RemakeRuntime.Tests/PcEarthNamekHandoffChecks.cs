using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeRuntime.Tests;

public static class PcEarthNamekHandoffChecks
{
    public static object Run(PcContent content, string destination)
    {
        if (Directory.Exists(destination)) throw new IOException("Choose a fresh Earth-to-Namek check directory.");
        Directory.CreateDirectory(destination);
        var checks = 0;
        var futures = 0;
        var storySteps = 0;
        var rounds = 0;
        var pictures = new Dictionary<string, string>();

        void Check(bool condition, string message)
        {
            checks++;
            if (!condition) throw new InvalidDataException(message);
        }

        void Step(PcSession game, Action<PcSession> action)
        {
            var saved = game.Save();
            var copy = PcSession.Restore(content, saved);
            Check(copy.Save() == saved, "The connected chapter save is canonical.");
            action(game);
            action(copy);
            Check(copy.Save() == game.Save(), "The connected chapter has an exact saved future.");
            futures++;
        }

        PcFighter Clone(PcFighter value) => JsonSerializer.Deserialize<PcFighter>(JsonSerializer.Serialize(value))!;
        string Fighter(PcFighter value) => JsonSerializer.Serialize(value);
        var game = PcSession.New(content, skipOpening: true);
        game.State.TestAssisted = true;
        game.State.Map = 5;
        game.State.X = 1896;
        game.State.Y = 1866;
        game.State.WorldPlayerGroup = 0;
        game.State.Party = [PcFighter.Create(game.Data, 57, 0, 9),
            PcFighter.Create(game.Data, 9, 1, 9), PcFighter.Create(game.Data, 10, 3, 9)];
        game.State.Party[0].Hp = 7;
        game.State.Party[0].Ki = 3;
        game.State.StoredParty = game.State.Party.Select(Clone).ToList();
        var casualty = PcFighter.Create(game.Data, 1, 2, 8);
        casualty.Hp = 0;
        game.State.StoredParty.Add(casualty);
        game.State.Inventory = [new(1, 0x40), new(20, 0x55), new(2, 0x40), new(20, 0x66)];
        game.State.Zeni = 77;
        game.State.Hand[0] = new(8, 8, 0);
        game.State.StoryFlags.Add("quest:197");
        game.BeginBattle(21);
        var enemy = game.State.Battle!.Enemies.Single();
        enemy.Hp = 1;
        enemy.Bp = 1;
        enemy.Ki = 0;
        enemy.Style = 0;
        enemy.Attack = 1;
        enemy.Defense = 1;
        game.State.Story = new()
        {
            Stage = PcStoryStage.SaiyanCampaign,
            Saiyan = new()
            {
                Phase = PcSaiyanPhase.VegetaRejoinedBattle,
                SourceStage = 11,
                OriginalOrder = [0, 1, 3],
                Vegeta = new()
                {
                    Rejoined = true, OriginX = 1312, OriginY = 1178, RouteClock = 488,
                    Survivors = game.State.Party.Skip(1).Select(Clone).ToList()
                }
            }
        };
        File.WriteAllText(Path.Combine(destination, "before-final-round.pcsave.json"), game.Save());
        while (game.State.Phase == PcPhase.Battle && rounds < 8)
        {
            Check(game.AvailableSkills(0, 0).Contains(0) && game.BattleOrderTargets(0, 0, 0).Contains(0),
                "The existing card offers a legal final physical order against living Vegeta.");
            Step(game, owner => owner.CommitRound([new(0, 0, 0, 0)]));
            rounds++;
            while (game.State.Battle!.EventCursor < game.State.Battle.Events.Count)
                Step(game, owner => owner.AdvanceEvent());
        }
        Check(game.State.Phase == PcPhase.Victory && game.State.Battle!.Enemies.Single().Hp == 0 &&
            game.State.Battle!.Events.Any(value => !value.EnemyActor && value.Ko),
            "Actual combat produces the final KO and native victory phase.");
        Step(game, owner => owner.CompleteVictory());
        while (game.State.Battle?.RewardReceipt is not null)
            Step(game, owner => owner.AdvanceEvent());
        Check(game.State.Battle is null && game.State.Story?.Saiyan?.Phase == PcSaiyanPhase.VegetaVictoryBoundary,
            "Actual reward completion invokes the Vegeta departure boundary.");
        File.WriteAllText(Path.Combine(destination, "after-victory.pcsave.json"), game.Save());
        var goku = Fighter(game.State.Party.Single(value => value.Curve == 0));
        var survivors = JsonSerializer.Serialize(game.State.Party.Where(value => value.Curve != 0));
        var storedCasualty = Fighter(game.State.StoredParty.Single(value => value.Curve == 2));
        var economy = JsonSerializer.Serialize(new { game.State.Hand, game.State.EnemyCardIdentities,
            game.State.AttackRandom, game.State.DefenseRandom, game.State.Zeni });
        var inventory = game.State.Inventory.ToList();
        var moon = inventory.FindIndex(value => value.Id == 20);
        if (moon >= 0) inventory.RemoveAt(moon);
        if (!inventory.Any(value => value.Id == 23)) inventory.Add(new(23, 0x50));
        var observed = new HashSet<string>();
        while (game.State.Story is not null && storySteps < 5000)
        {
            var key = game.State.Story.Scene?.Kind.ToString() ?? game.State.Story.Saiyan?.Phase.ToString() ?? "boundary";
            if (observed.Add(key) && game.State.Story.Scene is not null)
                pictures[key] = Convert.ToHexString(SHA256.HashData(PcEarlyStoryRenderer.Render(game)));
            if (game.State.Dialogue is { PendingGift: not null })
                throw new InvalidDataException("This non-full inventory fixture unexpectedly requests gift replacement.");
            if (game.State.Dialogue is not null) Step(game, owner => owner.AdvanceDialogue());
            else if (game.StoryNeedsTicks) Step(game, owner => owner.TickStory());
            else throw new InvalidDataException("The connected departure and arrival lost their public continuation.");
            storySteps++;
        }
        Check(game.State.Story is null && game.State.Phase == PcPhase.Field && game.State.Map == 9 &&
            game.State.X == 384 && game.State.Y == 880, "The same session reaches playable Namek arrival.");
        Check(observed.Contains(nameof(PcEarlySceneKind.VegetaDeparture)) &&
            observed.Contains(nameof(PcEarlySceneKind.NamekShipDeparture)) &&
            observed.Contains(nameof(PcEarlySceneKind.NamekShipArrival)) &&
            observed.Contains(nameof(PcEarlySceneKind.NamekFieldEntry)), "All real departure/journey/arrival owners execute in sequence.");
        Check(Fighter(game.State.StoredParty.Single(value => value.Curve == 0)) == goku &&
            JsonSerializer.Serialize(game.State.Party) == survivors &&
            Fighter(game.State.StoredParty.Single(value => value.Curve == 2)) == storedCasualty,
            "The actual post-reward Goku, surviving party and stored casualty retain their complete records.");
        Check(economy == JsonSerializer.Serialize(new { game.State.Hand, game.State.EnemyCardIdentities,
            game.State.AttackRandom, game.State.DefenseRandom, game.State.Zeni }) &&
            game.State.Inventory.SequenceEqual(inventory) && game.QuestFlag(197),
            "Travel preserves reward/economy/RNG history with only the original first-Moon removal and Scouter gift.");
        File.WriteAllText(Path.Combine(destination, "namek-field.pcsave.json"), game.Save());
        return new { Passed = true, Checks = checks, SavedFutures = futures, ActualFinalRounds = rounds,
            StorySteps = storySteps, Pictures = pictures, PublicVictoryRewards = true,
            ContinuousDepartureJourneyArrival = true, FinalMap = game.State.Map,
            Assistance = "Declared local stage11 component with factory level9 Goku/Gohan/Krillin, injured Goku7HP/3Ki, a stored KO Piccolo, four stock items,77Zeni, one8/8 physical card and living Vegeta reduced to1HP/BP1/0Ki/weak card. Story phase is initialized once before combat. Every KO, reward, departure, arrival, stock operation and saved continuation afterward uses public native entry points. No forced victory or post-combat fixture splice.",
            EarnedWholeCampaign = false, HumanKiSessionsUsed = 0, SourceCpuExecuted = false };
    }
}
