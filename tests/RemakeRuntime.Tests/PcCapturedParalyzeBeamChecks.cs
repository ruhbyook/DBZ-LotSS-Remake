using System.Text.Json;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Random;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeRuntime;

internal static class PcCapturedParalyzeBeamChecks
{
    internal static object Run(PcContent content, byte[] rom)
    {
        var data = content.Data; var checks = 0; var futures = 0; var captureRounds = 0; var beamRounds = 0; var continuationRounds = 0; var sourceCases = 0; var refusals = 0;
        void Check(bool ok, string why) { if (!ok) throw new InvalidOperationException(why); checks++; }
        void Step(PcSession game, Action<PcSession> action)
        {
            var save = game.Save(); var copy = PcSession.Restore(content, save);
            Check(copy.Save() == save, "Captured Paralyze Beam canonical predecessor"); action(game); action(copy);
            Check(game.Save() == copy.Save(), "Captured Paralyze Beam exact saved future");
            Check(PcSession.Restore(content, game.Save()).Save() == game.Save(), "Captured Paralyze Beam canonical successor"); futures++;
        }
        void Drain(PcSession game)
        { while (game.State.Battle is { } battle && battle.EventCursor < battle.Events.Count) Step(game, g => g.AdvanceEvent()); }
        void Reject(PcSession game, PcOrder order)
        {
            var save = game.Save(); try { game.CommitRound([order]); }
            catch (ArgumentException) { Check(game.Save() == save, "Invalid Paralyze Beam order refuses atomically"); refusals++; return; }
            throw new InvalidOperationException("Invalid captured Paralyze Beam order accepted");
        }
        var game = PcSession.New(content, skipOpening: true);
        game.State.Map = 24; game.State.X = game.State.Y = 128; game.State.WorldPlayerGroup = 2; game.State.TestAssisted = true;
        // Declared retained-Ginyu/stat component. The captured identity is only
        // obtained by actual public casts/reorder, not edited into a party row.
        game.State.Party = [PcFighter.Create(data, 49, 7, 36), PcFighter.Create(data, 9, 1, 20)];
        Check(data.Map(24).Regions.Any(r => r.Groups.Contains(73)), "Actual regional Namek encounter73 supplies G.bly");
        game.BeginBattle(73);
        Check(game.State.Battle!.Enemies.Select(e => e.Id).SequenceEqual(new[] { 44, 33, 33, 33 }) &&
            game.State.Battle.Enemies.Select(e => e.FormationSlot).SequenceEqual(new[] { 1, 2, 3, 4 }), "Real group73 retains its physical formation slots");
        void PrepareCast(int captain)
        {
            foreach (var p in game.State.Party) { p.Hp = p.MaxHp = 60000; p.Ki = p.MaxKi = 250; p.Bp = 1; p.Status = 129; }
            game.State.Party[captain].Bp = 0x700000; game.State.Party[captain].Status = 0;
            foreach (var e in game.State.Battle!.Enemies)
            { e.Hp = e.MaxHp = 60000; e.Ki = e.MaxKi = 250; e.Bp = 1; e.Status = 129; e.Attack = e.Defense = 1; e.Style = 0; }
            game.State.Hand[0] = new(8, 8, 5);
        }
        PrepareCast(0); Step(game, g => g.CommitRound([new(0, 0, 4, 0)])); captureRounds++; Drain(game);
        Check(game.State.Party[0].Id == 49 && game.State.Party.All(p => p.Id != 33) && game.State.Battle!.BodyChange is { State: 2, Player: 0 },
            "A single cast keeps Ginyu49 and does not falsely prove G.bly acquisition");
        Step(game, g => g.ReorderParty([1, 0])); PrepareCast(1);
        Step(game, g => g.CommitRound([new(1, 0, 4, 1)])); captureRounds++; Drain(game);
        Check(game.State.Party[0] is { Id: 33, Curve: 1, BodyChangeOrigin: 9 } && game.State.Party[1].Id == 49 &&
            game.State.Battle!.BodyChange is { State: 2, Player: 1 }, "Repeated cast/reorder acquires physical G.bly outside the newly bound menu alias");
        game.State.Hand[0] = new(8, 8, 5);
        Check(game.SupportedSkills(33).Contains(2) && game.AvailableSkills(0, 0).Contains(2) && game.SkillCost(0, 0, 2) == 6 &&
            game.SkillName(0, 0, 2) == data.Actions.Single(a => a.Id == 31).Name && data.ResolveAction(33, 2, 8) is { ActionId: 31, Metadata: 255, Scale: 255 },
            "Source82:BAA5 counted manual slot2/raw1F is Paralyze Beam with83:886A cost6 and retained FF coefficients");
        Check(game.BattleOrderTargets(0, 0, 2).SequenceEqual(new[] { 0, 1, 2, 3 }), "Paralyze Beam chooses one ordinary living enemy");
        var acquired = game.Save();
        var low = PcSession.Restore(content, acquired); low.State.Party[0].Ki = 5;
        Check(!low.AvailableSkills(0, 0).Contains(2), "Paralyze Beam requires all six Ki"); Reject(low, new(0, 0, 2, 2));
        var wrong = PcSession.Restore(content, acquired); wrong.State.Hand[0] = new(8, 8, 0);
        Check(!wrong.AvailableSkills(0, 0).Contains(2), "Paralyze Beam requires the ordinary Ki card"); Reject(wrong, new(0, 0, 2, 2));
        Reject(PcSession.Restore(content, acquired), new(0, 0, 2, PcSession.AllBattleTargets));
        var dead = PcSession.Restore(content, acquired); dead.State.Battle!.Enemies[2].Hp = 0; Reject(dead, new(0, 0, 2, 2));

        // Source05:A291/05:A581 share Solar Flare's compare/low-two-bit table
        // and status gate1. The pure reference executes those translated source
        // routines; no original CPU or player ROM is part of native gameplay.
        foreach (var weak in new[] { false, true })
        foreach (var latch in new byte[] { 0, 1, 2, 3 }) CompareStatus(weak, latch, 0, 0);
        CompareStatus(false, 1, 129, 1); CompareStatus(false, 1, 254, 1); CompareStatus(false, 1, 200, 4);
        void CompareStatus(bool weak, byte latch, byte status, byte gate)
        {
            var actor = new BattleRecord { SlotFlags = 192, CardId = 33, Level = 17, CurrentHp = 60000, MaxHp = 60000, CurrentKi = 6,
                BaseBattlePower = 5000, CardAttack = 8, CardDefense = 8, Mode = 5, FavoriteCardStyle = 3, ActionId = 31, ActionMetadata = 255, ActionScale = 255 };
            var target = new BattleRecord { SlotFlags = 192, CardId = 33, Level = 37, CurrentHp = 60000, MaxHp = 60000,
                BaseBattlePower = weak ? 10000 : 5000, CardAttack = 1, CardDefense = 1, Mode = 0, FavoriteCardStyle = 3, StatusCounter = status, OriginalStatusGate = gate };
            var expected = PcGinyuFieldReference.Control(rom, actor, target, 31, latch);
            var amount = StatusCounterMechanics.ResolveSharedAmount(actor.BaseBattlePower, target.BaseBattlePower, latch);
            if (amount != 0) StatusCounterMechanics.Apply(target, 1, amount);
            Check(expected.Status == target.StatusCounter && expected.Gate == target.OriginalStatusGate && expected.Hp == target.CurrentHp,
                $"Paralyze source compare weak{weak}/latch{latch}/prior{status}:{gate}: source{expected.Status}:{expected.Gate}/HP{expected.Hp}, native{target.StatusCounter}:{target.OriginalStatusGate}/HP{target.CurrentHp}");
            Check(amount == ((latch & 3) == 0 ? 1 : (latch & 3) == 1 && !weak ? 2 : 0), "Source low-two-bit amount distinguishes unconditional one, strong/equal two and misses"); sourceCases++;
        }

        foreach (var scenario in new[] { (Name: "one-count", Low: 0, Weak: false, Amount: 1),
            (Name: "two-count", Low: 1, Weak: false, Amount: 2), (Name: "weak miss", Low: 1, Weak: true, Amount: 0) })
        {
            var session = PcSession.Restore(content, acquired); var targetIndex = 2;
            foreach (var p in session.State.Party) { p.Hp = p.MaxHp = 60000; p.Status = 129; }
            var actor = session.State.Party[0]; actor.Status = 0; actor.StatusGate = 0; actor.Bp = 5000; actor.Ki = 6; actor.BattleRage = 3; actor.BattleFavorite = 3;
            foreach (var e in session.State.Battle!.Enemies)
            {
                e.Hp = e.MaxHp = 60000; e.Ki = 0; e.Bp = scenario.Weak ? 10000 : 5000; e.Status = 129; e.StatusGate = 0;
                e.Attack = e.Defense = 1; e.Style = 0; e.BattleRage = 0; e.BattleFavorite = 3; e.Level = actor.Level + 20;
            }
            var target = session.State.Battle.Enemies[targetIndex]; target.Status = 0;
            session.State.Hand[0] = new(8, 8, 5);
            session.State.AttackRandom = (ushort)Enumerable.Range(0, 65536).First(seed => (new OriginalRandomState((ushort)seed, 0).AdvanceAttack() & 3) == scenario.Low);
            Check(data.Combat.ProgressDeltas[data.Combat.ProgressProfiles[33] * 4 + scenario.Low] == 0x70,
                "G.bly source profile makes this an isolated single beam turn");
            Step(session, g => g.CommitRound([new(0, 0, 2, targetIndex)])); beamRounds++;
            var events = session.State.Battle!.Events; var beamIndex = events.FindIndex(e => !e.EnemyActor && e.Actor == 0 && e.Action == 31);
            var beam = events.Where(e => !e.EnemyActor && e.Actor == 0 && e.Action == 31).ToArray();
            var skipIndex = events.FindIndex(e => e.EnemyActor && e.Actor == targetIndex && e.Kind == PcBattleEventKind.StatusSkipped);
            var expectedStatus = scenario.Amount == 2 ? 129 : 0; var expectedGate = scenario.Amount == 0 ? 0 : 1;
            Check(beam.Length == 1 && beam[0].Kind == PcBattleEventKind.Paralysis && beam[0].Target == targetIndex && beam[0].Damage == 0 &&
                beam[0].Missed == (scenario.Amount == 0) && session.State.Party[0].Ki == 0 &&
                session.State.Battle.Enemies[targetIndex].Hp == 60000 && session.State.Battle.Enemies[targetIndex].Status == expectedStatus &&
                session.State.Battle.Enemies[targetIndex].StatusGate == expectedGate && (scenario.Amount == 0 ? skipIndex < 0 : skipIndex > beamIndex),
                $"Public Paralyze {scenario.Name}: expected amount{scenario.Amount}/status{expectedStatus}:gate{expectedGate}/Ki0; actual status{session.State.Battle.Enemies[targetIndex].Status}:gate{session.State.Battle.Enemies[targetIndex].StatusGate}/Ki{session.State.Party[0].Ki}; events{JsonSerializer.Serialize(events)}");
            Check(events.Any(e => e.EnemyActor && e.Actor == targetIndex && e.Kind != PcBattleEventKind.StatusSkipped) == (scenario.Amount == 0),
                "Only a successful beam consumes the target's already pending same-round action");
            Drain(session);
            if (scenario.Amount == 0) continue;
            // Preserve target status across the canonical save, while resetting
            // only unrelated opponents' sleep/cards to isolate the next turn.
            for (var round = 1; round <= 2; round++)
            {
                foreach (var e in session.State.Battle!.Enemies)
                { e.Attack = e.Defense = 1; e.Style = 0; e.Ki = 0; if (e != session.State.Battle.Enemies[targetIndex]) e.Status = 129; }
                session.State.Party[1].Status = 129; session.State.Hand[0] = new(8, 8, 0); session.State.Party[0].Bp = 1;
                Step(session, g => g.CommitRound([new(0, 0, 0, targetIndex)])); continuationRounds++;
                var nextEvents = session.State.Battle!.Events; var skipped = nextEvents.Any(e => e.EnemyActor && e.Actor == targetIndex && e.Kind == PcBattleEventKind.StatusSkipped);
                Check(skipped == (scenario.Amount == 2 && round == 1) && session.State.Battle.Enemies[targetIndex].Status == 0 &&
                    session.State.Battle.Enemies[targetIndex].StatusGate == 1,
                    $"Saved {scenario.Name} continuation{round}: skipped{skipped}, status{session.State.Battle.Enemies[targetIndex].Status}, gate{session.State.Battle.Enemies[targetIndex].StatusGate}; {JsonSerializer.Serialize(nextEvents)}");
                Check(nextEvents.Any(e => e.EnemyActor && e.Actor == targetIndex && e.Kind != PcBattleEventKind.StatusSkipped) == !skipped,
                    "The target resumes an ordinary action after its exact source skip count expires"); Drain(session);
            }
        }
        return new { Passed = true, Checks = checks, SourceStatusCases = sourceCases, ActualCaptureRounds = captureRounds,
            ActualPlayerBeamRounds = beamRounds, StatusContinuationRounds = continuationRounds, SavedFutures = futures, PublicOrderRefusals = refusals,
            Scope = "Actual regional Namek73 repeated Ginyu casts/reorder acquire G.bly33; source manual31/cost6/ordinary targets, compare/low2 RNG and gate accumulation, real same-round versus saved two-count status expiry, refusals and exact saved futures. Declared retained-Ginyu/stat component, no earned campaign claim." };
    }
}
