using System.Text.Json;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeRuntime;

internal static class PcCapturedDrainChecks
{
    internal static object Run(PcContent content, byte[] rom)
    {
        var data = content.Data;
        var checks = 0; var futures = 0; var captureRounds = 0; var drainRounds = 0; var guards = 0; var refusals = 0; var sourceCases = 0;
        void Check(bool ok, string why)
        { if (!ok) throw new InvalidOperationException(why); checks++; }
        void Step(PcSession game, Action<PcSession> action)
        {
            var save = game.Save(); var copy = PcSession.Restore(content, save);
            Check(copy.Save() == save, "Captured drain canonical save");
            action(game); action(copy);
            Check(game.Save() == copy.Save(), "Captured drain exact saved future");
            Check(PcSession.Restore(content, game.Save()).Save() == game.Save(), "Captured drain result is an ordinary valid native save");
            futures++;
        }
        void Drain(PcSession game)
        { while (game.State.Battle is { } battle && battle.EventCursor < battle.Events.Count) Step(game, g => g.AdvanceEvent()); }
        void RejectOrder(PcSession game, PcOrder order)
        {
            var save = game.Save();
            try { game.CommitRound([order]); }
            catch (ArgumentException) { Check(game.Save() == save, "Unavailable captured skill refuses atomically"); refusals++; return; }
            throw new InvalidOperationException("Unavailable captured drain order was accepted");
        }
        var game = PcSession.New(content, skipOpening: true);
        game.State.Map = 24; game.State.X = game.State.Y = 128; game.State.WorldPlayerGroup = 2;
        game.State.TestAssisted = true;
        // Begin with the previously supported retained-Ginyu component. These
        // controlled stats isolate public commands, not an earned campaign.
        game.State.Party = [PcFighter.Create(data, 49, 7, 36), PcFighter.Create(data, 9, 1, 20)];
        game.BeginBattle(75);
        Check(game.State.Battle!.Enemies.Select(e => e.Id).SequenceEqual(new[] { 50, 51 }), "Actual ordinary map24 group75 contains Gur and Gur2");
        void PrepareCast(int captain)
        {
            foreach (var fighter in game.State.Party)
            { fighter.Hp = fighter.MaxHp = 60000; fighter.Ki = fighter.MaxKi = 250; fighter.Bp = 1; fighter.Status = 129; }
            game.State.Party[captain].Bp = 0x700000; game.State.Party[captain].Status = 0;
            foreach (var enemy in game.State.Battle!.Enemies)
            { enemy.Hp = enemy.MaxHp = 60000; enemy.Ki = enemy.MaxKi = 250; enemy.Bp = 1; enemy.Status = 129; enemy.Attack = enemy.Defense = 1; enemy.Style = 0; }
            game.State.Hand[0] = new(8, 8, 5);
        }
        PrepareCast(0);
        Check(game.AvailableSkills(0, 0).Contains(4), "Retained Ginyu publicly chooses Body Change");
        Step(game, g => g.CommitRound([new(0, 0, 4, 1)])); captureRounds++; Drain(game);
        Check(game.State.Party[0].Id == 49 && game.State.Party.All(p => p.Id != 50) && game.State.Battle!.BodyChange is { State: 2, Player: 0 },
            "First cast keeps the Ginyu identity and binds slot zero; it does not prove Gur capture");
        Step(game, g => g.ReorderParty([1, 0]));
        Check(game.State.Party[1].Id == 49 && game.State.Battle!.BodyChange!.Player == 0, "Public party reorder moves Ginyu while source binding remains at physical zero");
        PrepareCast(1);
        Step(game, g => g.CommitRound([new(1, 0, 4, 0)])); captureRounds++; Drain(game);
        Check(game.State.Party[0] is { Id: 50, Curve: 1, BodyChangeOrigin: 9, Hp: > 0 } && game.State.Party[1].Id == 49 &&
            game.State.Battle!.BodyChange is { State: 2, Player: 1 },
            "Actual repeated cast prepass transfers Gur into the previously bound ally slot");
        game.State.Hand[0] = new(8, 8, 5); // Fresh planning card after both committed casts.
        var captured = game.State.Party[0];
        Check(game.PlanningPlayers.Contains(0) && captured.BattlePresent && captured.ToRecord(data).OriginalRosterIndex == 1,
            "Captured Gur remains a public order recipient with the original physical roster identity");
        Check(game.SupportedSkills(50).Contains(2) && game.AvailableSkills(0, 0).Contains(2) && game.SkillCost(0, 0, 2) == 10 &&
            game.SkillName(0, 0, 2) == data.Actions.Single(a => a.Id == 47).Name,
            "Captured Gur exposes original Drain HP slot2, label and Ki cost");
        Check(game.BattleOrderTargets(0, 0, 2).SequenceEqual(new[] { 0, 1 }), "Drain uses ordinary living enemy targets without a free ally/self/all target");
        var captureSave = game.Save();
        var tooLittleKi = PcSession.Restore(content, captureSave); tooLittleKi.State.Party[0].Ki = 9;
        Check(!tooLittleKi.AvailableSkills(0, 0).Contains(2), "Captured Drain requires the original ten Ki"); RejectOrder(tooLittleKi, new(0, 0, 2, 1));
        var wrongCard = PcSession.Restore(content, captureSave); wrongCard.State.Hand[0] = new(8, 8, 0);
        Check(!wrongCard.AvailableSkills(0, 0).Contains(2), "Captured Drain requires a Ki card"); RejectOrder(wrongCard, new(0, 0, 2, 1));
        RejectOrder(PcSession.Restore(content, captureSave), new(0, 0, 2, -1));
        // Six focused source outcomes pin healing, tiny/weak/miss refusal and
        // the source's uncapped, word-sized addition. No instruction execution.
        foreach (var vector in new[] { (Hp: 100, Target: 1000, Hit: 1, Rank: 3), (Hp: 60000, Target: 1000, Hit: 1, Rank: 3),
            (Hp: 65530, Target: 1000, Hit: 1, Rank: 3), (Hp: 100, Target: 3, Hit: 1, Rank: 1),
            (Hp: 100, Target: 1000, Hit: 0, Rank: 3), (Hp: 100, Target: 1000, Hit: 1, Rank: 1) })
        {
            var actor = new BattleRecord { CardId = 50, CurrentHp = vector.Hp };
            var target = new BattleRecord { CurrentHp = vector.Target };
            var amount = PcGuardSkills.DrainHp(actor, target, new BattleResultState(vector.Hit, vector.Rank, 0));
            var expected = PcReferenceCombat.GuardResult(rom, 47, 50, vector.Hp, vector.Target, 1000, vector.Hit, vector.Rank);
            Check((actor.CurrentHp, target.CurrentHp, amount) == (expected.ActorHp, expected.TargetHp, expected.Damage),
                "Existing native drain owner matches source healing, over-cap addition, wrap and weak/miss/tiny outcomes"); sourceCases++;
        }
        void PrepareDrain(PcSession session, int hp, int maximum, int targetHp, bool weak = false)
        {
            var actor = session.State.Party[0]; actor.Hp = hp; actor.MaxHp = maximum; actor.Ki = actor.MaxKi = 250;
            actor.Bp = weak ? 1 : 0x700000; actor.Status = 0; actor.ActionCursor = 0;
            foreach (var enemy in session.State.Battle!.Enemies)
            { enemy.Hp = enemy.MaxHp = 1000; enemy.Bp = 1; enemy.Ki = 0; enemy.Status = 129; enemy.Attack = 1; enemy.Defense = 1; enemy.Style = 0; }
            session.State.Battle.Enemies[1].Hp = targetHp;
            if (weak) session.State.Battle.Enemies[1].Bp = 0xFFFFFF;
            session.State.Hand[0] = new(8, 8, 5);
            // First selected latch22 ends Gur's turn (profile2) and fails the
            // physical follow-up gate against this retained level36 target.
            session.State.AttackRandom = 1;
        }
        PcSession? overCap = null;
        foreach (var scenario in new[] { (Name: "ordinary", Hp: 100, Max: 60000, Target: 1000, Weak: false),
            (Name: "over-cap", Hp: 60000, Max: 60000, Target: 1000, Weak: false),
            (Name: "word-wrap", Hp: 65530, Max: 65530, Target: 1000, Weak: false),
            (Name: "tiny-target", Hp: 100, Max: 60000, Target: 3, Weak: false),
            (Name: "weak", Hp: 100, Max: 60000, Target: 1000, Weak: true) })
        {
            var session = PcSession.Restore(content, captureSave);
            PrepareDrain(session, scenario.Hp, scenario.Max, scenario.Target, scenario.Weak);
            var beforeKi = session.State.Party[0].Ki;
            var unrelated = JsonSerializer.Serialize(new { session.State.Zeni, session.State.Inventory, session.State.StoredParty, session.State.StoryFlags,
                Party = session.State.Party.Select(p => new { p.Id, p.Curve, p.RosterIdentity, p.Experience, p.Level, p.MaxHp, p.MaxKi }) });
            Step(session, g => g.CommitRound([new(0, 0, 2, 1)])); drainRounds++;
            var events = session.State.Battle!.Events.Where(e => e.Kind == PcBattleEventKind.HpDrain && !e.EnemyActor && e.Actor == 0).ToArray();
            var amount = scenario.Weak || scenario.Target < 4 ? 0 : scenario.Target >> 2;
            Check(events.Length == 1 && events[0].Action == 47 && events[0].Target == 1 && events[0].Damage == amount &&
                session.State.Party[0].Hp == ((scenario.Hp + amount) & 65535) && session.State.Battle.Enemies[1].Hp == scenario.Target - amount &&
                session.State.Party[0].Ki == beforeKi - 10,
                $"Public captured drain {scenario.Name}: one source HP transfer and one Ki debit; events {JsonSerializer.Serialize(session.State.Battle.Events)}");
            Check(unrelated == JsonSerializer.Serialize(new { session.State.Zeni, session.State.Inventory, session.State.StoredParty, session.State.StoryFlags,
                Party = session.State.Party.Select(p => new { p.Id, p.Curve, p.RosterIdentity, p.Experience, p.Level, p.MaxHp, p.MaxKi }) }),
                "Public drain preserves roster ownership, levels, maxima, XP, economy, stock and quest state");
            Drain(session);
            if (scenario.Name == "over-cap") { Check(session.State.Party[0].Hp > session.State.Party[0].MaxHp, "Actual source healing exceeds the borrowed body's max HP"); overCap = session; }
        }
        Check(overCap is not null, "Over-cap captured continuation is available");
        var retained = overCap!;
        // A typed stored-party snapshot is a separate declared component, so
        // the source physical HP also survives later story roster retention.
        var snapshot = JsonSerializer.Deserialize<PcFighter>(JsonSerializer.Serialize(retained.State.Party[0]))!;
        retained.State.StoredParty.Add(snapshot);
        var storedSave = retained.Save(); var restored = PcSession.Restore(content, storedSave);
        Check(restored.Save() == storedSave && restored.State.StoredParty.Single(p => p.Curve == 1).Hp == 60250,
            "Source over-cap HP roundtrips in the ordinary stored-roster contract too");
        PrepareDrain(restored, 60250, 60000, 750);
        Step(restored, g => g.CommitRound([new(0, 0, 2, 1)])); drainRounds++; Drain(restored);
        Check(restored.State.Party[0].Hp == 60437 && restored.State.StoredParty.Single(p => p.Curve == 1).Hp == 60250,
            "Saved over-cap player continues a real drain without mutating the retained snapshot");
        void InvalidHp(Action<PcSave> edit)
        {
            var state = JsonSerializer.Deserialize<PcSave>(storedSave)!; edit(state);
            try { PcSession.Restore(content, JsonSerializer.Serialize(state)); }
            catch (InvalidDataException error) when (error.Message == "Invalid saved fighter.") { guards++; return; }
            throw new InvalidOperationException("Unqualified over-cap fighter was accepted");
        }
        InvalidHp(s => s.Party[0].BodyChangeOrigin = null);
        InvalidHp(s => s.Party[0].Id = 51);
        InvalidHp(s => s.Party[0].Hp = 65536);
        InvalidHp(s => s.StoredParty.Single(p => p.Curve == 1).BodyChangeOrigin = null);
        return new { Passed = true, Checks = checks, SourceDrainCases = sourceCases, ActualCaptureRounds = captureRounds,
            ActualDrainRounds = drainRounds, SavedFutures = futures, InvalidHpGuards = guards, PublicOrderRefusals = refusals,
            Scope = "Public repeated Ginyu casts plus party reorder acquire Gur50; original HP Drain selection/target/Ki rules, source quarter transfer, over-cap/wrap and exact active/stored saved futures. Declared isolated retained-Ginyu/stat components; no earned campaign claim." };
    }
}
