using System.Text.Json;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeCore.Random;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeRuntime;

internal static class PcCapturedKiDrainChecks
{
    internal static object Run(PcContent content, byte[] rom)
    {
        var data = content.Data;
        var checks = 0; var futures = 0; var captureRounds = 0; var drainRounds = 0; var sourceCases = 0; var refusals = 0;
        void Check(bool ok, string why)
        { if (!ok) throw new InvalidOperationException(why); checks++; }
        void Step(PcSession game, Action<PcSession> action)
        {
            var save = game.Save(); var copy = PcSession.Restore(content, save);
            Check(copy.Save() == save, "Captured Ki drain canonical save");
            action(game); action(copy);
            Check(game.Save() == copy.Save(), "Captured Ki drain exact saved future");
            Check(PcSession.Restore(content, game.Save()).Save() == game.Save(), "Captured Ki drain result remains a valid native save"); futures++;
        }
        void Drain(PcSession game)
        { while (game.State.Battle is { } b && b.EventCursor < b.Events.Count) Step(game, g => g.AdvanceEvent()); }
        void Reject(PcSession game, PcOrder order)
        {
            var save = game.Save();
            try { game.CommitRound([order]); }
            catch (ArgumentException) { Check(game.Save() == save, "Unavailable captured Ki drain refuses atomically"); refusals++; return; }
            throw new InvalidOperationException("Invalid captured Ki drain command was accepted");
        }
        var game = PcSession.New(content, skipOpening: true);
        game.State.Map = 24; game.State.X = game.State.Y = 128; game.State.WorldPlayerGroup = 2; game.State.TestAssisted = true;
        // This retained-Ginyu/stat component tests actual public acquisition,
        // not a fabricated captured identity or an earned campaign route.
        game.State.Party = [PcFighter.Create(data, 49, 7, 36), PcFighter.Create(data, 9, 1, 20)];
        Check(data.Map(24).Regions.Any(r => r.Groups.Contains(71)), "Capture group71 belongs to actual ordinary Namek map24 encounters");
        game.BeginBattle(71);
        Check(game.State.Battle!.Enemies.Select(e => e.Id).SequenceEqual(new[] { 45, 48, 48 }), "Real group71 supplies F.ver2 and two Jeice2 bodies");
        void PrepareCast(int captain)
        {
            foreach (var p in game.State.Party) { p.Hp = p.MaxHp = 60000; p.Ki = p.MaxKi = 250; p.Bp = 1; p.Status = 129; }
            game.State.Party[captain].Bp = 0x700000; game.State.Party[captain].Status = 0;
            foreach (var e in game.State.Battle!.Enemies)
            { e.Hp = e.MaxHp = 60000; e.Ki = e.MaxKi = 250; e.Bp = 1; e.Status = 129; e.Attack = e.Defense = 1; e.Style = 0; }
            game.State.Hand[0] = new(8, 8, 5);
        }
        PrepareCast(0); Step(game, g => g.CommitRound([new(0, 0, 4, 0)])); captureRounds++; Drain(game);
        Check(game.State.Party[0].Id == 49 && game.State.Party.All(p => p.Id != 48) && game.State.Battle!.BodyChange is { State: 2, Player: 0 },
            "Single cast retains Ginyu49 and binds physical zero, without falsely proving Jeice2 capture");
        Step(game, g => g.ReorderParty([1, 0])); PrepareCast(1);
        Step(game, g => g.CommitRound([new(1, 0, 4, 1)])); captureRounds++; Drain(game);
        Check(game.State.Party[0] is { Id: 48, Curve: 1, BodyChangeOrigin: 9 } && game.State.Party[1].Id == 49 &&
            game.State.Battle!.BodyChange is { State: 2, Player: 1 }, "Repeated cast acquires Jeice2 outside the newly bound player1 menu alias");
        game.State.Hand[0] = new(8, 8, 5);
        Check(game.SupportedSkills(48).Contains(2) && game.AvailableSkills(0, 0).Contains(2) && game.SkillCost(0, 0, 2) == 5 &&
            data.ResolveAction(48, 2, 8).ActionId == 45 && game.SkillName(0, 0, 2) == data.Actions.Single(a => a.Id == 45).Name,
            "Captured Jeice2 exposes source82:BB8C counted menu slot2, raw45, original Ki-drain label and cost5");
        var acquired = game.Save();
        var lowKi = PcSession.Restore(content, acquired); lowKi.State.Party[0].Ki = 4;
        Check(!lowKi.AvailableSkills(0, 0).Contains(2), "Ki drain requires its full five Ki"); Reject(lowKi, new(0, 0, 2, 2));
        var physical = PcSession.Restore(content, acquired); physical.State.Hand[0] = new(8, 8, 0);
        Check(!physical.AvailableSkills(0, 0).Contains(2), "Ki drain requires the ordinary Ki card"); Reject(physical, new(0, 0, 2, 2));
        // Focused representatives retain source05:A7E8's strong gate, current-Ki
        // clamp, defense product/divisor and low-byte-zero fallthrough.
        foreach (var v in new[] { (Ki: 100, Max: 1000, Defense: 30, Card: 1, Repeat: 1, Latch: 6, Hit: 1, Rank: 3),
            (Ki: 1, Max: 1000, Defense: 30, Card: 1, Repeat: 1, Latch: 6, Hit: 1, Rank: 3),
            (Ki: 0, Max: 1000, Defense: 30, Card: 1, Repeat: 1, Latch: 6, Hit: 1, Rank: 3),
            (Ki: 100, Max: 60000, Defense: 30, Card: 1, Repeat: 1, Latch: 6, Hit: 1, Rank: 3),
            (Ki: 1000, Max: 1000, Defense: 128, Card: 8, Repeat: 1, Latch: 4, Hit: 1, Rank: 4),
            (Ki: 100, Max: 1000, Defense: 30, Card: 1, Repeat: 1, Latch: 6, Hit: 0, Rank: 3),
            (Ki: 100, Max: 1000, Defense: 30, Card: 1, Repeat: 1, Latch: 6, Hit: 1, Rank: 1) })
        {
            var target = new BattleRecord { CurrentKi = v.Ki, MaxKi = v.Max, DefenseScale = (byte)v.Defense, CardDefense = (byte)v.Card };
            var expected = PcReferenceCombat.OrdinaryKiDrain(rom, target, v.Hit, v.Rank, v.Repeat, (byte)v.Latch);
            var result = PcOrdinaryEnemySkills.DrainKi(target, new(v.Hit, v.Rank, 123), (byte)v.Latch, v.Repeat);
            Check(target.CurrentKi == expected.Ki && result.Result.Rank == expected.Rank && result.Amount == v.Ki - expected.Ki &&
                result.Handled == (v.Hit != 0 && v.Rank >= 2) && expected.Hp == 1000, "Existing side-neutral Ki-drain owner matches source amount, fallback and untouched HP");
            if (v.Defense == 128) Check(result.Amount == 256 && result.Result.Rank == 1, "A nonzero256 transfer preserves the original zero-low-byte rank fallback");
            sourceCases++;
        }
        var lowByteSeed = (ushort)Enumerable.Range(0, 65536).First(seed => (new OriginalRandomState((ushort)seed, 0).AdvanceAttack() & 7) == 4);
        foreach (var scenario in new[] { (Name: "ordinary", Ki: 100, Max: 1000, Defense: 30, Card: 1, Weak: false, Seed: (ushort)1),
            (Name: "current-Ki clamp", Ki: 1, Max: 1000, Defense: 30, Card: 1, Weak: false, Seed: (ushort)1),
            (Name: "empty target", Ki: 0, Max: 1000, Defense: 30, Card: 1, Weak: false, Seed: (ushort)1),
            (Name: "max-Ki independence", Ki: 100, Max: 60000, Defense: 30, Card: 1, Weak: false, Seed: (ushort)1),
            (Name: "zero low byte", Ki: 1000, Max: 1000, Defense: 128, Card: 8, Weak: false, Seed: lowByteSeed),
            (Name: "weak", Ki: 100, Max: 1000, Defense: 30, Card: 1, Weak: true, Seed: (ushort)1) })
        {
            var session = PcSession.Restore(content, acquired);
            foreach (var p in session.State.Party) { p.Hp = p.MaxHp = 60000; p.Status = 129; }
            var actor = session.State.Party[0]; actor.Status = 0; actor.Ki = 5; actor.Bp = scenario.Weak ? 1 : 0x700000; actor.BattleRage = 3; actor.BattleFavorite = 0;
            foreach (var e in session.State.Battle!.Enemies)
            { e.Hp = e.MaxHp = 60000; e.Bp = scenario.Weak ? 0xFFFFFF : 1; e.Ki = scenario.Ki; e.MaxKi = scenario.Max; e.Status = 129; e.Attack = 1; e.Defense = (byte)scenario.Card; e.BattleDefense = (byte)scenario.Defense; e.Style = 0; e.BattleRage = 0; e.Level = actor.Level + 4; }
            session.State.Hand[0] = new(8, 8, 5); session.State.AttackRandom = scenario.Seed;
            session.State.Battle.RepeatedSide = 1; session.State.Battle.RepeatedTarget = 0; session.State.Battle.RepeatedCount = 0;
            Check(session.BattleOrderTargets(0, 0, 2).SequenceEqual(new[] { 0, 1, 2 }), "Captured drain chooses an ordinary living enemy without free self/all targeting");
            var record = actor.ToRecord(data); var target = session.State.Battle.Enemies[2].ToRecord(data);
            var action = data.ResolveAction(48, 2, 8); record.CardAttack = record.CardDefense = 8; record.Mode = 5; record.ActionId = action.ActionId; record.ActionMetadata = action.Metadata; record.ActionScale = action.Scale;
            var latch = new OriginalRandomState(scenario.Seed, 0).AdvanceAttack();
            var calculation = PcReferenceCombat.Calculate(rom, record, target, 71, 0, latch, 0, 1, false);
            var flags = ActionPropertyFlagConsumer.Apply(data.Actions.Single(a => a.Id == 45).Flags, calculation.Hits, calculation.Rank);
            var expected = PcReferenceCombat.OrdinaryKiDrain(rom, target, flags.HitCount, flags.Rank, 1, latch);
            var resources = JsonSerializer.Serialize(new { session.State.Zeni, session.State.Inventory, session.State.StoredParty, session.State.StoryFlags,
                Party = session.State.Party.Select(p => new { p.Id, p.Curve, p.RosterIdentity, p.Level, p.Experience, p.Hp, p.Bp, p.MaxHp, p.MaxKi }),
                Enemies = session.State.Battle.Enemies.Select(e => new { e.Id, e.Hp, e.Bp, e.MaxKi }) });
            Step(session, g => g.CommitRound([new(0, 0, 2, 2)])); drainRounds++;
            var events = session.State.Battle!.Events.Where(e => !e.EnemyActor && e.Actor == 0 && e.Action == 45).ToArray();
            var amount = scenario.Ki - expected.Ki;
            Check(events.Length == 1 && events[0].Target == 2 && session.State.Party[0].Ki == 0 && session.State.Battle.Enemies[2].Ki == expected.Ki &&
                events[0].Kind == (scenario.Weak ? PcBattleEventKind.Damage : PcBattleEventKind.KiDrain) && events[0].Damage == amount,
                $"Actual player Ki drain {scenario.Name}: expected targetKi{expected.Ki}/amount{amount}, actorKi0; actual targetKi{session.State.Battle.Enemies[2].Ki}/actorKi{session.State.Party[0].Ki}; {JsonSerializer.Serialize(session.State.Battle.Events)}");
            var afterResources = JsonSerializer.Serialize(new { session.State.Zeni, session.State.Inventory, session.State.StoredParty, session.State.StoryFlags,
                Party = session.State.Party.Select(p => new { p.Id, p.Curve, p.RosterIdentity, p.Level, p.Experience, p.Hp, p.Bp, p.MaxHp, p.MaxKi }),
                Enemies = session.State.Battle.Enemies.Select(e => new { e.Id, e.Hp, e.Bp, e.MaxKi }) });
            Check(resources == afterResources, $"Ki drain removes only selected target Ki and caster cost, without HP/healing, BP, roster, XP or economy mutation; before{resources}; after{afterResources}; events{JsonSerializer.Serialize(session.State.Battle.Events)}");
            Check(session.State.Battle.Enemies.Take(2).All(e => e.Ki == scenario.Ki), "Unselected enemy Ki is untouched");
            if (scenario.Name == "zero low byte") Check(amount == 256 && expected.Rank == 1, "Actual player cast reaches the source nonzero256 fallback");
            Drain(session);
        }
        var invalid = PcSession.Restore(content, acquired); invalid.State.Party[0].BattleFavorite = 0;
        Reject(invalid, new(0, 0, 2, PcSession.AllBattleTargets));
        invalid.State.Battle!.Enemies[2].Hp = 0; Reject(invalid, new(0, 0, 2, 2));
        return new { Passed = true, Checks = checks, SourceKiDrainCases = sourceCases, ActualCaptureRounds = captureRounds,
            ActualPlayerDrainRounds = drainRounds, SavedFutures = futures, PublicOrderRefusals = refusals,
            Scope = "Actual ordinary map24 group71 repeated Ginyu casts/reorder acquire Jeice2; source menu45/cost5/targets, current-Ki transfer clamp, retained defense product, no caster healing, max-Ki independence, zero-low-byte fallback, weak result and exact saved futures. Declared retained-Ginyu/stat components, no earned campaign claim." };
    }
}
