using System.Text.Json;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Random;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeRuntime;

internal static class PcCapturedPowerChecks
{
    internal static object Run(PcContent content, byte[] rom)
    {
        var data = content.Data;
        var checks = 0; var futures = 0; var captureRounds = 0; var powerRounds = 0; var sourceCases = 0; var refusals = 0; var sharedRounds = 0;
        void Check(bool ok, string why)
        { if (!ok) throw new InvalidOperationException(why); checks++; }
        void Step(PcSession game, Action<PcSession> action)
        {
            var save = game.Save(); var copy = PcSession.Restore(content, save);
            Check(copy.Save() == save, "Captured power canonical save");
            action(game); action(copy);
            Check(game.Save() == copy.Save(), "Captured power exact saved future");
            Check(PcSession.Restore(content, game.Save()).Save() == game.Save(), "Captured power result remains a valid native save");
            futures++;
        }
        void Drain(PcSession game)
        { while (game.State.Battle is { } b && b.EventCursor < b.Events.Count) Step(game, g => g.AdvanceEvent()); }
        void Reject(PcSession game, PcOrder order)
        {
            var save = game.Save();
            try { game.CommitRound([order]); }
            catch (ArgumentException) { Check(game.Save() == save, "Unavailable captured power command refuses atomically"); refusals++; return; }
            throw new InvalidOperationException("Invalid captured power command was accepted");
        }
        var game = PcSession.New(content, skipOpening: true);
        game.State.Map = 24; game.State.X = game.State.Y = 128; game.State.WorldPlayerGroup = 2; game.State.TestAssisted = true;
        // The retained-Ginyu starting component and controlled stats isolate
        // public commands. Neither a single cast nor these edits are an earned route.
        game.State.Party = [PcFighter.Create(data, 49, 7, 36), PcFighter.Create(data, 9, 1, 20)];
        game.BeginBattle(75);
        Check(game.State.Battle!.Enemies.Select(e => e.Id).SequenceEqual(new[] { 50, 51 }), "Ordinary group75 contains the actual Gur and Gur2 bodies");
        void PrepareCast(int captain)
        {
            foreach (var p in game.State.Party) { p.Hp = p.MaxHp = 60000; p.Ki = p.MaxKi = 250; p.Bp = 1; p.Status = 129; }
            game.State.Party[captain].Bp = 0x700000; game.State.Party[captain].Status = 0;
            foreach (var e in game.State.Battle!.Enemies)
            { e.Hp = e.MaxHp = 60000; e.Ki = e.MaxKi = 250; e.Bp = 1; e.Status = 129; e.Attack = e.Defense = 1; e.Style = 0; }
            game.State.Hand[0] = new(8, 8, 5);
        }
        PrepareCast(0); Step(game, g => g.CommitRound([new(0, 0, 4, 0)])); captureRounds++; Drain(game);
        Check(game.State.Party[0].Id == 49 && game.State.Party.All(p => p.Id != 51) && game.State.Battle!.BodyChange is { State: 2, Player: 0 },
            "First Ginyu cast retains49 and binds physical zero, without falsely claiming Gur2 acquisition");
        Step(game, g => g.ReorderParty([1, 0])); PrepareCast(1);
        Step(game, g => g.CommitRound([new(1, 0, 4, 1)])); captureRounds++; Drain(game);
        Check(game.State.Party[0] is { Id: 51, Curve: 1, BodyChangeOrigin: 9 } && game.State.Party[1].Id == 49 &&
            game.State.Battle!.BodyChange is { State: 2, Player: 1 },
            "Repeated public cast transfers Gur2 to the previous physical zero; the current source menu alias now belongs to slot1");
        game.State.Hand[0] = new(8, 8, 5);
        Check(game.SupportedSkills(51).Contains(2) && game.AvailableSkills(0, 0).Contains(2) && game.SkillCost(0, 0, 2) == 10 &&
            data.ResolveAction(51, 2, 8).ActionId == 44 && game.SkillName(0, 0, 2) == data.Actions.Single(a => a.Id == 44).Name,
            "Captured physical Gur2 offers its counted source menu slot2, selector44, original label and ten Ki");
        var capturedSave = game.Save();
        var lowKi = PcSession.Restore(content, capturedSave); lowKi.State.Party[0].Ki = 9;
        Check(!lowKi.AvailableSkills(0, 0).Contains(2), "Power-up still requires ten Ki"); Reject(lowKi, new(0, 0, 2, 0));
        var physical = PcSession.Restore(content, capturedSave); physical.State.Hand[0] = new(8, 8, 0);
        Check(!physical.AvailableSkills(0, 0).Contains(2), "Power-up requires the ordinary Ki card"); Reject(physical, new(0, 0, 2, 0));
        // Existing pure source result owner supplies zero-hit/weak/normal and
        // half/quarter/saturation cases; no original instruction execution.
        foreach (var id in new[] { 51, 47 })
        foreach (var bp in new long[] { 0, 1, 3, 40, 0xAAAAAB, 0xFFFFFF })
        foreach (var outcome in new[] { (Hit: 0, Rank: 0), (Hit: 1, Rank: 1), (Hit: 1, Rank: 3) })
        {
            var actor = new BattleRecord { CardId = (byte)id, BaseBattlePower = bp };
            PcGuardSkills.BoostPower(actor);
            var expected = PcReferenceCombat.GuardResult(rom, 44, id, 100, 100, bp, outcome.Hit, outcome.Rank);
            Check(actor.BaseBattlePower == expected.Power && expected.ActorHp == 100 && expected.TargetHp == 100 && expected.Flags != 0,
                "Source44 unconditionally boosts the active body by Gur2 half/Jeice quarter, saturates, and leaves HP alone");
            var blocked = PcReferenceCombat.GuardResult(rom, 44, id, 100, 100, expected.Power, outcome.Hit, outcome.Rank, expected.Flags);
            Check(blocked.Power == expected.Power && blocked.Flags == expected.Flags, "Already-used source target slot blocks a repeated boost"); sourceCases++;
        }
        // Force a single terminal Gur2 action, keeping all other participants
        // asleep. Priority and terminal-latch selection are declared fixture controls.
        var terminalSeed = (ushort)Enumerable.Range(0, 65536).First(seed =>
        {
            var random = new OriginalRandomState((ushort)seed, 0); var latch = random.AdvanceAttack();
            return data.Combat.ProgressDeltas[data.Combat.ProgressProfiles[51] * 4 + (latch & 3)] == 0x70;
        });
        void PreparePower(PcSession session, long bp)
        {
            foreach (var p in session.State.Party) { p.Status = 129; p.Hp = p.MaxHp = 60000; }
            var actor = session.State.Party[0]; actor.Bp = bp; actor.Ki = actor.MaxKi = 250; actor.Status = 0; actor.BattleRage = 255; actor.BattleFavorite = 0;
            foreach (var e in session.State.Battle!.Enemies)
            { e.Hp = e.MaxHp = 60000; e.Bp = 0xFFFFFF; e.Ki = 0; e.Status = 129; e.Attack = e.Defense = 1; e.Style = 0; e.BattleRage = 0; }
            session.State.Hand[0] = new(8, 8, 5); session.State.AttackRandom = terminalSeed;
        }
        void Power(PcSession session, int target, long expected)
        {
            // One skipped source turn retires129 through128 to native zero.
            // Reapply this isolated-opponents fixture for each paid cast;
            // preserve the same body BP, resources and live shared once-mask.
            foreach (var p in session.State.Party.Skip(1)) p.Status = 129;
            foreach (var e in session.State.Battle!.Enemies)
            { e.Status = 129; e.Attack = e.Defense = 1; e.Style = 0; }
            session.State.Hand[0] = new(8, 8, 5); session.State.AttackRandom = terminalSeed;
            var actor = session.State.Party[0]; var ki = actor.Ki;
            var resources = JsonSerializer.Serialize(new { session.State.Zeni, session.State.Inventory, session.State.StoredParty, session.State.StoryFlags,
                Party = session.State.Party.Select(p => new { p.Id, p.Curve, p.RosterIdentity, p.Level, p.Experience, p.Hp, p.MaxHp, p.MaxKi, p.BattlePowerBackup }),
                Enemies = session.State.Battle!.Enemies.Select(e => new { e.Id, e.Hp, e.Bp }) });
            Step(session, g => g.CommitRound([new(0, 0, 2, target)])); powerRounds++;
            var events = session.State.Battle!.Events.Where(e => e.Kind == PcBattleEventKind.PowerBoost && !e.EnemyActor && e.Actor == 0).ToArray();
            Check(events.Length == 1 && events[0].Action == 44 && events[0].Target == target && !events[0].Missed && events[0].Damage == 0 &&
                session.State.Party[0].Bp == expected && session.State.Party[0].Ki == ki - 10,
                $"Public power-up applies the selected slot exactly once regardless weak attack: expected BP{expected}/Ki{ki - 10}, actual BP{session.State.Party[0].Bp}/Ki{session.State.Party[0].Ki}; {JsonSerializer.Serialize(session.State.Battle.Events)}");
            var afterResources = JsonSerializer.Serialize(new { session.State.Zeni, session.State.Inventory, session.State.StoredParty, session.State.StoryFlags,
                Party = session.State.Party.Select(p => new { p.Id, p.Curve, p.RosterIdentity, p.Level, p.Experience, p.Hp, p.MaxHp, p.MaxKi, p.BattlePowerBackup }),
                Enemies = session.State.Battle.Enemies.Select(e => new { e.Id, e.Hp, e.Bp }) });
            Check(resources == afterResources, $"Power-up preserves both bodies' HP, enemy BP, roster/resources, XP and field power backup; before {resources}; after {afterResources}; events {JsonSerializer.Serialize(session.State.Battle.Events)}");
            Drain(session);
        }
        foreach (var bp in new long[] { 1, 40, 0xAAAAAB, 0xFFFFFF })
        {
            var session = PcSession.Restore(content, capturedSave); PreparePower(session, bp);
            Check(session.BattleOrderTargets(0, 0, 2).SequenceEqual(new[] { 0, 1 }), "Power-up uses ordinary chosen-enemy targets without a free self/group target");
            Reject(session, new(0, 0, 2, -1));
            Power(session, 1, Math.Min(0xFFFFFF, bp + (bp >> 1)));
            Check(session.State.Battle!.EnemyPowerBoosted!.SetEquals(new[] { session.State.Battle.Enemies[1].FormationSlot }), "Player cast records the chosen enemy physical slot, not player zero");
        }
        var retained = PcSession.Restore(content, capturedSave); PreparePower(retained, 40);
        Power(retained, 0, 60);
        Power(retained, 0, 60); // Legal paid cast; source once-mask refuses only the second mutation.
        retained.State.Hand[0] = new(8, 8, 5);
        Check(retained.AvailableSkills(0, 0).Contains(2), "Already-used target does not erase the original selectable skill");
        Power(retained, 1, 90);
        Check(retained.State.Battle!.EnemyPowerBoosted!.SetEquals(retained.State.Battle.Enemies.Select(e => e.FormationSlot)), "Different selected enemy slot permits a second body boost using the same shared mask");
        var deadTarget = PcSession.Restore(content, capturedSave); PreparePower(deadTarget, 40); deadTarget.State.Battle!.Enemies[0].Hp = 0;
        Check(!deadTarget.BattleOrderTargets(0, 0, 2).Contains(0), "Defeated enemies cannot be selected for power-up"); Reject(deadTarget, new(0, 0, 2, 0));
        // The repeated prepass copies enemy40 presence into captured slot0.
        // Source01:FE7E restores onlyC0: this living/selectable40 body retains
        // its earned90BP. Use the bound C0 ally to win without overwriting it.
        Check(retained.State.Party[0].ToRecord(data).SlotFlags == 0x40 && retained.State.Party[0].Bp == 90 &&
            retained.State.Party[0].Hp > 0 && retained.State.Party[0].CanReceiveOrders && retained.State.Party[0].BattlePresent,
            $"Actual captured Gur2 is the living selectable40 source case; {JsonSerializer.Serialize(retained.State.Party[0])}");
        retained.State.Party[1].Bp = 0xFFFFFF; retained.State.Party[1].Status = 0;
        foreach (var e in retained.State.Battle!.Enemies) { e.Hp = 1; e.Bp = 1; e.Status = 129; }
        retained.State.Hand[0] = new(8, 8, 7);
        Step(retained, g => g.CommitRound([new(1, 0, 0, PcSession.AllBattleTargets)])); Drain(retained);
        Check(retained.State.Phase == PcPhase.Victory, "Captured party can win its actual ordinary battle");
        var beforeExit = retained.State.Party.Select(p => new { Flags = p.ToRecord(data).SlotFlags, p.Id, p.Curve, p.Level, p.Bp, p.BattlePowerBackup }).ToArray();
        Check(beforeExit[0].Flags == 0x40 && beforeExit[0].Bp == 90 && (beforeExit[1].Flags & 0xC0) == 0xC0,
            $"Actual victory retains both captured40 and restored boundC0 source cases; {JsonSerializer.Serialize(beforeExit)}");
        Step(retained, g => g.CompleteVictory());
        Check(retained.State.Phase == PcPhase.Field && retained.State.Battle is null && retained.State.Party[0].Id == 51,
            "Ordinary source field return preserves the acquired Gur2 body");
        for (var i = 0; i < beforeExit.Length; i++)
        {
            var before = beforeExit[i]; var fighter = retained.State.Party[i];
            var baseline = (before.Flags & 0xC0) == 0xC0 ? before.BattlePowerBackup ?? throw new InvalidOperationException("Missing C0 battle power backup") : before.Bp;
            var fieldPower = (baseline + data.Curves.Single(c => c.Id == before.Curve).Levels
                .Where(l => l.Level > before.Level && l.Level <= fighter.Level).Sum(l => (long)l.Bp)) & 0xFFFFFF;
            Check(fighter.Bp == fieldPower && fighter.BattlePowerBackup is null,
                $"Source physical flag-conditioned BP restore precedes earned increments; slot{i}, before{JsonSerializer.Serialize(before)}, expected{fieldPower}, actual{JsonSerializer.Serialize(fighter)}");
        }
        var fieldSave = retained.Save();
        foreach (var enemyFirst in new[] { false, true })
        {
            var session = PcSession.Restore(content, fieldSave); session.BeginBattle(75);
            foreach (var p in session.State.Party) { p.Hp = p.MaxHp = 60000; p.Status = 129; p.BattleRage = 0; }
            var actor = session.State.Party[0]; actor.Status = 0; actor.Bp = 40; actor.Ki = 10; actor.BattleFavorite = 0; actor.BattleRage = enemyFirst ? (byte)0 : (byte)255;
            var b = session.State.Battle!; b.Enemies[0].Hp = 0;
            var foe = b.Enemies[1]; foe.Hp = 30000; foe.MaxHp = 60000; foe.Bp = 40; foe.Ki = 10; foe.Status = 0;
            foe.Attack = enemyFirst ? (byte)8 : (byte)4; foe.Defense = 8; foe.Style = 5; foe.BattleRage = enemyFirst ? (byte)255 : (byte)0;
            session.State.Hand[0] = new(8, 8, 5); session.State.AttackRandom = terminalSeed;
            Check(foe.Id == 51 && b.EnemyPowerBoosted is null, "Fresh ordinary battle retains real enemy Gur2 and resets the previous target mask");
            Step(session, g => g.CommitRound([new(0, 0, 2, 1)])); sharedRounds++;
            b = session.State.Battle!;
            var boosts = b.Events.Where(e => e.Kind == PcBattleEventKind.PowerBoost && e.Action == 44).ToArray();
            Check(boosts.Length == 2 && boosts[0].EnemyActor == enemyFirst && boosts[1].EnemyActor != enemyFirst &&
                session.State.Party[0].Bp == (enemyFirst ? 40 : 60) && b.Enemies[1].Bp == (enemyFirst ? 60 : 40) &&
                session.State.Party[0].Ki == 0 && b.Enemies[1].Ki == 0 && b.EnemyPowerBoosted!.SetEquals(new[] { foe.FormationSlot }),
                $"Actual opposing power-ups share the selected physical slot in either order; enemyFirst{enemyFirst}, playerBP{session.State.Party[0].Bp}, foeBP{b.Enemies[1].Bp}, {JsonSerializer.Serialize(b.Events)}");
            Drain(session);
        }
        return new { Passed = true, Checks = checks, SourcePowerCases = sourceCases, ActualCaptureRounds = captureRounds,
            ActualPlayerPowerRounds = powerRounds, ActualSharedEnemyRounds = sharedRounds, SavedFutures = futures, PublicOrderRefusals = refusals,
            Scope = "Public repeated Ginyu casts plus reorder acquire Gur2; counted original manual skill44, ten-Ki chosen-enemy command, unconditional half/saturation, per-enemy shared once-mask, paid repeat refusal, source C0 restore/40 retention on ordinary field return and exact saved futures. Controlled isolated retained-Ginyu/stat components; no earned campaign claim." };
    }
}
