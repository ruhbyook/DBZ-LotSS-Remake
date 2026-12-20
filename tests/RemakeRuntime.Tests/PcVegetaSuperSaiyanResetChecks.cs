using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

internal static class PcVegetaSuperSaiyanResetChecks
{
    internal static object Run(PcContent content, string retainedTransformPath)
    {
        const string expectedInput = "94950E9308ACB913096364DD6C99BAE5F65C095E7BF72E01BA302D74D79B44A7";
        const string expectedOldError = "Invalid saved Super Saiyan display request.";
        var checks = 0;
        var futures = 0;
        var movieTicks = 0;
        var confirmations = 0;
        var bytes = File.ReadAllBytes(retainedTransformPath);
        var inputSha = Convert.ToHexString(SHA256.HashData(bytes));

        void Check(bool condition, string message)
        {
            checks++;
            if (!condition) throw new InvalidOperationException(message);
        }

        Check(inputSha == expectedInput, "Exact retained final-Goku component outcome.");
        var game = PcSession.Restore(content, System.Text.Encoding.UTF8.GetString(bytes));
        Check(game.State.Phase == PcPhase.Battle && game.State.Map == 24 &&
              game.State.Story?.FinalFrieza is { Phase: PcFinalFriezaPhase.Battle, Transformed: true } &&
              game.State.Battle is { Encounter: 86, Presentation: null, VegetaSupportUsed: false } &&
              game.State.Party[0] is { Id: 59, Hp: > 0 } &&
              game.State.Battle.SuperSaiyanVisuals is { Count: 1 } &&
              game.State.Battle.SuperSaiyanVisuals[0] == new PcSuperSaiyanVisual(57, 4) &&
              game.State.Battle.Events[0].Kind == PcBattleEventKind.SuperSaiyan &&
              game.State.Inventory.Any(item => item.Id == 19),
            "Actual publicly emitted transformation event and held Vegeta card remain available.");

        void Canonical(string label)
        {
            var saved = game.Save();
            Check(PcSession.Restore(content, saved).Save() == saved, label + " restores canonically.");
        }

        void Step(Action<PcSession> action)
        {
            var saved = game.Save();
            var copy = PcSession.Restore(content, saved);
            Check(copy.Save() == saved, "Public input has a canonical predecessor.");
            action(game);
            action(copy);
            Check(game.Save() == copy.Save(), "Public input has an exact restored future.");
            Canonical("Public successor");
            futures++;
        }

        string ResolvedState() => JsonSerializer.Serialize(new
        {
            game.State.Party,
            game.State.StoredParty,
            game.State.Inventory,
            game.State.Hand,
            game.State.Zeni,
            game.State.AttackRandom,
            game.State.DefenseRandom,
            game.State.Ticks,
            game.State.Story,
            game.State.Phase,
            Enemies = game.State.Battle!.Enemies,
            game.State.Battle.Round
        });

        var transformedDomain = ResolvedState();
        Step(session => session.BeginBattlePresentation());
        var track = game.ActiveSuperSaiyan!;
        var totalMovieFrames = game.State.Battle!.Presentation!.Frames;
        Check(track.Player == 57 && track.KnockoutMask == 4 && totalMovieFrames > 0,
            "The actual request begins its qualified source movie.");
        while (game.BattlePresentationActive)
        {
            Check(movieTicks < 10000, "Finite transformation presentation terminates.");
            if (game.SuperSaiyanNeedsConfirmation)
            {
                Step(session => session.ConfirmSuperSaiyanCaption());
                confirmations++;
            }
            if (movieTicks == 0 || movieTicks == totalMovieFrames - 1)
                Step(session => session.TickBattlePresentation());
            else
                game.TickBattlePresentation();
            movieTicks++;
        }
        Check(movieTicks == totalMovieFrames && confirmations == track.Gates.Length && ResolvedState() == transformedDomain,
            "Public picture ticks and real caption confirmations preserve resolved combat resources.");
        while (game.State.Battle!.EventCursor < game.State.Battle.Events.Count)
            Step(session => session.AdvanceEvent());
        var battle = game.State.Battle!;
        Check(game.State.Phase == PcPhase.Battle && battle.Hud is null &&
              battle.SuperSaiyanVisuals is { Count: 1 } && game.CanOpenBattleItems,
            "Natural event drain reaches battle planning with its consumed Super Saiyan request retained.");
        Canonical("Drained transformation");

        var slot = game.State.Inventory.FindIndex(item => item.Id == 19);
        Check(slot >= 0 && game.CanUseVegetaSupport(slot), "The actually held support card is a legal public item.");
        var beforeSummon = game.Save();
        var oldParty = game.State.Party.Select(fighter => JsonSerializer.Serialize(fighter)).ToArray();
        var oldEnemies = JsonSerializer.Serialize(battle.Enemies);
        var oldStory = JsonSerializer.Serialize(game.State.Story);
        var oldHand = JsonSerializer.Serialize(game.State.Hand);
        var oldInventory = game.State.Inventory.ToArray();
        var oldRound = battle.Round;
        var oldClocks = (game.State.AttackRandom, game.State.DefenseRandom, game.State.Ticks, game.State.Zeni);

        // Both executions use the public item entry point. The first post-item
        // restore is inspected explicitly so the historical failure is reported
        // with its exact cause before any later round can clear the metadata.
        var copy = PcSession.Restore(content, beforeSummon);
        var result = game.UseBattleItem(slot, -1);
        var loadedResult = copy.UseBattleItem(slot, -1);
        Check(result == loadedResult && game.Save() == copy.Save(), "Support item has identical direct and restored execution.");
        battle = game.State.Battle!;
        Check(result.Item == 19 && battle.Events is [{ Kind: PcBattleEventKind.SupportArrival }] &&
              battle.EventCursor == 0 && battle.Round == oldRound + 1 && battle.VegetaSupportUsed &&
              battle.PhysicalVisuals is null && battle.SkillVisuals is null && battle.Hud is null &&
              game.State.Party.Count == oldParty.Length + 1 && game.State.Party[^1].Id == 74,
            "Support replaces the completed event list with the real helper arrival.");
        Check(oldParty.SequenceEqual(game.State.Party.Take(oldParty.Length).Select(fighter => JsonSerializer.Serialize(fighter))) &&
              oldEnemies == JsonSerializer.Serialize(battle.Enemies) && oldStory == JsonSerializer.Serialize(game.State.Story) &&
              oldHand == JsonSerializer.Serialize(game.State.Hand) &&
              oldInventory.Where((_, index) => index != slot).SequenceEqual(game.State.Inventory) &&
              oldClocks == (game.State.AttackRandom, game.State.DefenseRandom, game.State.Ticks, game.State.Zeni),
            "Arrival changes only helper ownership, round/event bookkeeping, and consumption of the held card.");

        var supportedSave = game.Save();
        string? restoreError = null;
        try
        {
            var loaded = PcSession.Restore(content, supportedSave);
            Check(loaded.Save() == supportedSave, "Support arrival save restores canonically.");
        }
        catch (InvalidDataException error)
        {
            restoreError = error.Message;
        }
        if (restoreError is not null)
        {
            Check(restoreError == expectedOldError && battle.SuperSaiyanVisuals is { Count: 1 } &&
                  battle.SuperSaiyanVisuals.TryGetValue(0, out var stale) && stale == new PcSuperSaiyanVisual(57, 4) &&
                  battle.Events[0].Kind == PcBattleEventKind.SupportArrival,
                "The intended old failure is specifically a stale Super Saiyan annotation on the support event.");
            Check(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(retainedTransformPath))) == inputSha,
                "Original retained component snapshot is read-only.");
            return new
            {
                Passed = false,
                ExpectedNegative = true,
                Failure = "StaleSuperSaiyanDisplayAfterVegetaSupport",
                RestoreError = restoreError,
                Checks = checks,
                SavedFutures = futures,
                TransformationMovieTicks = movieTicks,
                CaptionConfirmations = confirmations,
                HeldCard = 19,
                ReplacementEvent = "SupportArrival",
                StaleDisplayIndex = 0,
                InputSha256 = inputSha,
                AssistedRetainedComponent = true
            };
        }

        Check(battle.SuperSaiyanVisuals is null, "Replacing completed events retires their Super Saiyan annotations.");
        futures++;
        game = PcSession.Restore(content, supportedSave);
        Step(session => session.BeginBattlePresentation());
        Check(game.State.Battle!.Presentation is { SuperSaiyanTrack: null, Frames: 42 },
            "The support arrival cannot reacquire the retired transformation movie.");
        while (game.BattlePresentationActive)
            game.TickBattlePresentation();
        Canonical("Completed helper arrival");

        var normalPlayer = game.PlanningPlayers.First();
        var card = Enumerable.Range(0, game.State.Hand.Count).First(index =>
            game.AvailableSkills(normalPlayer, index).Contains(0) && game.BattleOrderTargets(normalPlayer, index, 0).Count > 0);
        var target = game.BattleOrderTargets(normalPlayer, card, 0).First();
        Step(session => session.CommitRound([new(normalPlayer, card, 0, target)]));
        Check(game.State.Battle!.Events.Count > 0 && game.State.Battle.SuperSaiyanVisuals is null &&
              game.State.Battle.Events.All(e => e.Kind != PcBattleEventKind.SuperSaiyan),
            "A following legal combat round executes without replaying the consumed transformation request.");
        while (game.State.Battle.EventCursor < game.State.Battle.Events.Count)
            Step(session => session.AdvanceEvent());
        Canonical("Following combat");
        Check(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(retainedTransformPath))) == inputSha,
            "Original retained component snapshot is read-only.");
        return new
        {
            Passed = true,
            Checks = checks,
            SavedFutures = futures,
            TransformationMovieTicks = movieTicks,
            CaptionConfirmations = confirmations,
            PublicSupportCardsUsed = 1,
            FollowingPublicCombatRounds = 1,
            NextCombatPhase = game.State.Phase.ToString(),
            ArrivalSaveCanonical = true,
            FinalSaveCanonical = true,
            InputSha256 = inputSha,
            AssistedRetainedComponent = true
        };
    }
}
