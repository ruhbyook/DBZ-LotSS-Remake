using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

internal static class PcNailSupportChecks
{
    private const string FixtureSha256 =
        "298648A3B976E866807ABA5E965F66829745B0E97A3F9B914EBCC14FC4C09B5E";

    internal static object Run(PcContent content, string fixturePath, string destination, bool baseline = false)
    {
        var checks = 0;
        void Check(bool condition, string message)
        {
            checks++;
            if (!condition)
                throw new InvalidOperationException(message);
        }

        var fixtureBytes = File.ReadAllBytes(fixturePath);
        Check(Hash(fixtureBytes) == FixtureSha256, "Expected the retained summoning checkpoint with its existing Vegeta card.");
        if (Directory.Exists(destination))
            throw new IOException("Choose a fresh Nail support evidence directory.");
        Directory.CreateDirectory(destination);

        var game = PcSession.Restore(content, System.Text.Encoding.UTF8.GetString(fixtureBytes));
        Check(game.State.Story?.Summoning?.Phase == PcSummoningPhase.GuruCutawayRequest &&
              game.State.Inventory[0] == new PcInventoryItem(19, 129),
            "The retained summoning save must already hold the exact support card.");
        ReachNailBattle(game);
        Check(game.State.Battle is { Encounter: 87, Round: 1 } &&
              game.State.Party is [{ Id: 34, Curve: 8 }] && game.CanUseVegetaSupport(0),
            "Public dialogue and story ticks must reach Nail's normal battle-item menu.");

        var beforeUse = WriteSave(game, destination, "nail-before-support");
        var remainingStock = game.State.Inventory.Skip(1).ToArray();
        var roundBeforeUse = game.State.Battle!.Round;
        var stored = JsonSerializer.Serialize(game.State.StoredParty);
        var waiting = JsonSerializer.Serialize(game.State.Story!.Nail!.WaitingParty);
        game.UseBattleItem(0, -1);
        Check(game.State.Party is [{ Id: 34, Curve: 8 }, { Id: 74, Curve: 7, RosterIdentity: 7 }] &&
              game.State.Battle is { VegetaSupportUsed: true } support &&
              support.Round == roundBeforeUse + 1 &&
              support.Events[support.EventCursor].Kind == PcBattleEventKind.SupportArrival &&
              game.State.Inventory.SequenceEqual(remainingStock),
            "The normal item action must debit one card and queue the original temporary guest.");

        var activePath = Path.Combine(destination, "nail-support-active.pcsave.json");
        string? saveError = null;
        try
        {
            PcSaveFiles.Write(game, activePath);
        }
        catch (InvalidDataException exception) when (baseline)
        {
            saveError = exception.Message;
        }
        if (baseline)
        {
            Check(saveError == "Invalid Nail party/outcome." && !File.Exists(activePath),
                "The previous runtime must refuse this live public roster during file-save validation.");
            File.WriteAllText(Path.Combine(destination, "nail-support-active-rejected.json"), game.Save());
        }

        var savedFuture = baseline ? null : PcSaveFiles.Read(content, activePath);
        if (savedFuture is not null)
            Check(savedFuture.Save() == game.Save(), "The supported Nail battle and its arrival event must load canonically.");

        Drain(game);
        if (savedFuture is not null)
            Drain(savedFuture);
        var rounds = 0;
        while (game.State.Phase == PcPhase.Battle)
        {
            Check(++rounds <= 150, "The actual Nail fight must reach an outcome within the round bound.");
            var card = Enumerable.Range(0, game.State.Hand.Count)
                .Where(slot => game.AvailableSkills(0, slot).Contains(0))
                .OrderByDescending(slot => game.State.Hand[slot].Attack)
                .First();
            PlayRound(game, card);
            if (savedFuture is not null)
                PlayRound(savedFuture, card);
        }

        var outcome = game.State.Phase;
        Check(outcome is PcPhase.Victory or PcPhase.Defeat &&
              game.State.Battle is { Encounter: 87 } terminal &&
              terminal.EventCursor == terminal.Events.Count &&
              game.State.Party.Count == 2,
            "The real supported fight must reach a drained Nail outcome while the guest is still attached.");
        if (savedFuture is not null)
            Check(savedFuture.Save() == game.Save(), "Loading during guest arrival must preserve the actual terminal combat future.");

        var beforeOutcome = Path.Combine(destination, "nail-before-outcome.pcsave.json");
        var terminalState = game.Save();
        if (baseline)
        {
            File.WriteAllText(Path.Combine(destination, "nail-before-outcome-rejected.json"), terminalState);
            string? outcomeError = null;
            try
            {
                ConfirmOutcome(game);
            }
            catch (InvalidOperationException exception)
            {
                outcomeError = exception.Message;
            }

            Check(outcomeError == "Sequence contains more than one element" &&
                  game.State.Story?.Nail is { Phase: PcNailPhase.Battle, Outcome: null },
                "The previous runtime must stall at the Nail confirmation with two live physical records.");
            Check(Hash(File.ReadAllBytes(fixturePath)) == FixtureSha256, "The retained input must remain unchanged.");
            return new
            {
                Baseline = true,
                Reproduced = true,
                Checks = checks,
                Rounds = rounds,
                ActualOutcome = outcome.ToString(),
                SaveError = saveError,
                OutcomeError = outcomeError,
                FixtureSha256,
                RuntimeSha256 = RuntimeHash(),
                BeforeUse = beforeUse,
                AssistedAncestor = true
            };
        }

        PcSaveFiles.Write(game, beforeOutcome);
        var restoredTerminal = PcSaveFiles.Read(content, beforeOutcome);
        var round = game.State.Battle!.Round;
        var expectedNail = Resources(game.State.Party[0]);
        var random = (game.State.AttackRandom, game.State.DefenseRandom);
        ConfirmOutcome(game);
        ConfirmOutcome(restoredTerminal);
        Check(restoredTerminal.Save() == game.Save(), "The confirmed Nail outcome must have an exact saved future.");
        Check(game.State.Story?.Nail is { Phase: PcNailPhase.ReturnFade, Outcome: { } nail } returned &&
              returned.Won == (outcome == PcPhase.Victory) &&
              returned.RoundIndex == PcNailRoundRules.PlanningCounter(round) &&
              game.State.Phase == PcPhase.Field && game.State.Battle is null &&
              game.State.Party is [{ Id: 34, Curve: 8 }] &&
              Resources(nail) == expectedNail && Resources(game.State.Party[0]) == expectedNail,
            "Confirmation must remove only the helper, retain Nail's actual outcome and enter the original return fade.");
        Check(JsonSerializer.Serialize(game.State.StoredParty) == stored &&
              JsonSerializer.Serialize(game.State.Story!.Nail!.WaitingParty) == waiting &&
              game.State.Inventory.SequenceEqual(remainingStock) &&
              (game.State.AttackRandom, game.State.DefenseRandom) == random,
            "Guest cleanup must preserve stored fighters, the waiting party, stock and random state.");
        var afterOutcome = WriteSave(game, destination, "nail-after-outcome");

        for (var i = 0; game.State.Story?.Dende is null; i++)
        {
            Check(i < 300, "Nail's aftermath must advance into Dende's continuation.");
            AdvanceStory(game);
            AdvanceStory(restoredTerminal);
        }
        Check(game.Save() == restoredTerminal.Save(), "The restored terminal battle must lead to the same Dende state.");
        Check(game.State.Inventory.SequenceEqual(remainingStock.Where(item => item.Id is < 33 or > 39)) &&
              game.State.StoredParty.All(fighter => fighter.Id != 74),
            "The normal aftermath consumes the retained Dragon Balls without storing the guest.");
        var dende = WriteSave(game, destination, "dende-entry");
        Check(Hash(File.ReadAllBytes(fixturePath)) == FixtureSha256, "The retained input must remain unchanged.");

        return new
        {
            Passed = true,
            Checks = checks,
            Rounds = rounds,
            ActualOutcome = outcome.ToString(),
            FixtureSha256,
            RuntimeSha256 = RuntimeHash(),
            BeforeUse = beforeUse,
            ActiveSupport = activePath,
            BeforeOutcome = beforeOutcome,
            AfterOutcome = afterOutcome,
            DendeEntry = dende,
            AssistedAncestor = true,
            NewResourceOrStatEdits = false
        };
    }

    private static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));

    private static string RuntimeHash() => Hash(File.ReadAllBytes(typeof(PcSession).Assembly.Location));

    private static string Resources(PcFighter fighter) => JsonSerializer.Serialize(new
    {
        fighter.Id, fighter.Curve, fighter.Level, fighter.Experience,
        fighter.Hp, fighter.MaxHp, fighter.Ki, fighter.MaxKi
    });

    private static string WriteSave(PcSession game, string destination, string name)
    {
        var path = Path.Combine(destination, name + ".pcsave.json");
        PcSaveFiles.Write(game, path);
        return path;
    }

    private static void ReachNailBattle(PcSession game)
    {
        for (var i = 0; game.State.Story?.Nail?.Phase != PcNailPhase.Battle; i++)
        {
            if (i >= 650)
                throw new InvalidOperationException("The retained summoning scene did not reach Nail's battle.");
            AdvanceStory(game);
        }
    }

    private static void AdvanceStory(PcSession game)
    {
        if (game.State.Dialogue is { WaitTicks: > 0 })
            game.TickDialogue();
        else if (game.State.Dialogue is not null)
            game.AdvanceDialogue();
        else
            game.TickStory();
    }

    private static void PlayRound(PcSession game, int card)
    {
        game.CommitRound([new(0, card, 0, 0)]);
        Drain(game);
    }

    private static void Drain(PcSession game)
    {
        while (game.State.Battle is { } battle && battle.EventCursor < battle.Events.Count)
            game.AdvanceEvent();
    }

    private static void ConfirmOutcome(PcSession game)
    {
        if (game.State.Phase == PcPhase.Victory)
            game.CompleteVictory();
        else if (game.CanReturnFromNailLoss)
            game.CompleteNailLoss();
        else
            throw new InvalidOperationException("Nail's terminal outcome has no confirmation.");
    }
}
