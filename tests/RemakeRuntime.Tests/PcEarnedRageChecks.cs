using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Random;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

internal static class PcEarnedRageChecks
{
    internal static object Run(PcContent content, byte[] rom)
    {
        var data = content.Data;
        var source = new OriginalEffectData(rom);
        var checks = 0; var futures = 0; var increases = 0; var decreases = 0;
        var derived = 0; var priorities = 0; var rounds = 0; var guards = 0;
        var ids = new[] { 0, 9, 1, 10, 11, 12, 13, 15 };
        void Check(bool ok, string why)
        { if (!ok) throw new InvalidOperationException(why); checks++; }
        void Step(PcSession game, Action<PcSession> action)
        {
            var saved = game.Save(); var copy = PcSession.Restore(content, saved);
            Check(copy.Save() == saved, "Earned Rage canonical save");
            action(game); action(copy);
            Check(game.Save() == copy.Save(), "Earned Rage exact saved future");
            Check(PcSession.Restore(content, game.Save()).Save() == game.Save(), "Earned Rage canonical result");
            futures++;
        }
        PcLevel Row(int identity, int level) => data.Curves.Single(c => c.Id == identity).Levels.Single(l => l.Level == level);
        int SourceRage(int identity, int level) => source.ReadByte(0x020000 + source.ReadWord(0x02C13B + identity * 2) + (level - 1) * 11 + 10);
        PcSession Fixture(int identity, int start, int target, bool retained = true)
        {
            var game = PcSession.New(content, skipOpening: true);
            game.State.TestAssisted = true;
            var player = PcFighter.Create(data, ids[identity], identity, start);
            player.RosterIdentity = identity; player.Bp = 10000;
            player.BattleRage = retained ? checked((byte)Row(identity, start).Rage) : null;
            game.State.Party = [player];
            // A full declared bag bypasses unrelated item receipts. These are
            // isolated reward/stat fixtures, never an earned campaign route.
            game.State.Inventory = Enumerable.Range(0, 24).Select(_ => new PcInventoryItem(28, 0)).ToList();
            game.BeginBattle(18);
            var reward = game.State.Battle!.Enemies.Sum(e => data.Actor(e.Id).Experience);
            Check(reward > 0, "Rage fixture uses a positive-XP ordinary encounter");
            player.Experience = Row(identity, target).Experience - reward;
            Check(player.Experience >= 0, "Rage reward threshold has valid prior XP");
            return game;
        }
        void DefeatedOutcome(PcSession game)
        {
            foreach (var enemy in game.State.Battle!.Enemies) enemy.Hp = 0;
            game.State.Phase = PcPhase.Victory;
        }
        void Priority(PcFighter fighter, int oldRage)
        {
            var actor = fighter.ToRecord(data);
            actor.CardAttack = actor.CardDefense = 5; actor.Control = 128;
            var rival = new BattleRecord { SlotFlags = 64, CurrentHp = 10, CardAttack = 5, CardDefense = 5, PriorityValue = checked((byte)oldRage), Control = 128 };
            var random = new OriginalRandomState(123, 456); var before = random.Attack;
            var selection = OriginalTurnPriority.Select([actor], [rival], random);
            var expected = actor.PriorityValue > oldRage ? BattleSide.Player : BattleSide.Opponent;
            Check(selection.Actor is { } chosen && chosen.Side == expected && selection.RandomTieBreaks == 0 && random.Attack == before,
                "Earned Rage resolves equal attack/defense priority without a stale-Rage random tie");
            priorities++;
        }
        foreach (var identity in Enumerable.Range(0, 8))
        {
            var curve = data.Curves.Single(c => c.Id == identity);
            foreach (var next in curve.Levels.Where(l => l.Level > (identity == 7 ? 17 : 1) && l.Level <= data.Combat.LevelCaps[identity]))
            {
                var old = Row(identity, next.Level - 1);
                if (old.Rage == next.Rage) continue;
                Check(next.Rage == SourceRage(identity, next.Level), "Resolved earned Rage matches original level row");
                foreach (var retained in new[] { true, false })
                {
                    var game = Fixture(identity, old.Level, next.Level, retained); DefeatedOutcome(game);
                    Step(game, g => g.CompleteVictory());
                    var player = game.State.Party.Single();
                    Check(game.State.Phase == PcPhase.Field && player.Level == next.Level && player.ToRecord(data).PriorityValue == next.Rage,
                        $"Earned level replaces physical Rage at identity {identity}, level {next.Level}");
                    Check(player.BattleRage == (retained ? (byte?)next.Rage : null), "Derived Rage remains implicit; retained Rage follows earned level");
                    Priority(player, old.Rage);
                    if (!retained) derived++;
                }
                if (next.Rage > old.Rage) increases++; else decreases++;
            }
        }
        // A single victory can cross several Rage rows, so the last level owns
        // the retained byte. The resulting priority must survive a new battle.
        var multiple = Fixture(0, 7, 22); DefeatedOutcome(multiple);
        Step(multiple, g => g.CompleteVictory());
        Check(multiple.State.Party[0].Level == 22 && multiple.State.Party[0].BattleRage == SourceRage(0, 22), "Multiple earned levels retain final source Rage");
        Step(multiple, g => g.BeginBattle(18));
        Check(multiple.State.Party[0].ToRecord(data).PriorityValue == SourceRage(0, 22), "Earned Rage survives the next battle entry");
        foreach (var scenario in new[] { (Identity: 0, From: 7, To: 8), (Identity: 2, From: 8, To: 9), (Identity: 3, From: 7, To: 8) })
        {
            var game = Fixture(scenario.Identity, scenario.From, scenario.To);
            game.State.Hand[0] = new(8, 8, 0);
            foreach (var enemy in game.State.Battle!.Enemies)
            { enemy.Hp = 1; enemy.Bp = 1; enemy.Ki = 0; enemy.Attack = 1; enemy.Defense = 1; enemy.Style = 0; }
            Step(game, g => g.CommitRound([new(0, 0, 0, 0)])); rounds++;
            Check(game.State.Phase == PcPhase.Victory && game.State.Battle!.Events.Any(e => e.Kind == PcBattleEventKind.Damage && !e.EnemyActor), "Actual native attack reaches Rage-boundary victory");
            while (game.State.Battle!.EventCursor < game.State.Battle.Events.Count) Step(game, g => g.AdvanceEvent());
            Step(game, g => g.CompleteVictory());
            var player = game.State.Party.Single();
            Check(player.Level == scenario.To && player.BattleRage == SourceRage(scenario.Identity, scenario.To), "Actual native victory applies source earned Rage");
            Priority(player, Row(scenario.Identity, scenario.From).Rage);
        }
        foreach (var mode in new[] { "no-level", "cap", "ko", "unavailable" })
        {
            var level = mode == "cap" ? data.Combat.LevelCaps[0] : 7;
            var game = Fixture(0, level, level); var player = game.State.Party[0];
            // XP does not level these records. Field re-entry independently
            // restores living Rage; occupied KO records keep theirs in storage.
            player.BattleRage = 42;
            var removed = mode is "ko" or "unavailable";
            if (removed) game.State.Party.Add(PcFighter.Create(data, 1, 2, 3));
            if (mode == "ko") player.Hp = 0;
            if (mode == "unavailable") player.Unavailable = true;
            DefeatedOutcome(game); Step(game, g => g.CompleteVictory());
            var result = removed ? game.State.StoredParty.Single(p => p.Curve == 0) : game.State.Party[0];
            Check(result.Level == level && result.BattleRage == (removed ? 42 : SourceRage(0, level)),
                "No-level/capped field normalization follows source; KO storage preserves physical Rage"); guards++;
        }
        Check(increases > 0 && decreases > 0 && derived > 0 && rounds == 3, "Both Rage directions, derived baseline and native victories covered");
        return new { Passed = true, Checks = checks, UpwardBoundaries = increases, DownwardBoundaries = decreases, DerivedBoundaries = derived,
            SavedFutures = futures, PriorityConsequences = priorities, ActualNativeRounds = rounds, PreservationGuards = guards,
            Scope = "Source level-row Rage, retained overrides, native victory/XP, multiple levels, equal-card initiative and saved futures. Declared isolated stats/outcomes; no earned campaign claim or player files." };
    }
}
