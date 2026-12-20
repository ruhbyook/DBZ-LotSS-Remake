using System.Text.Json;
using DbzLotss.RemakeRuntime;

internal static class PcDoubleKnockoutChecks
{
    internal static object Run(PcContent content)
    {
        var data = content.Data;
        var checks = 0; var futures = 0; var rounds = 0; var refusedRewards = 0;
        void Check(bool ok, string why)
        { if (!ok) throw new InvalidOperationException(why); checks++; }
        void Step(PcSession game, Action<PcSession> action)
        {
            var saved = game.Save(); var copy = PcSession.Restore(content, saved);
            Check(copy.Save() == saved, "Goodbye/suicide canonical save");
            action(game); action(copy);
            Check(game.Save() == copy.Save(), "Goodbye/suicide exact saved future");
            Check(PcSession.Restore(content, game.Save()).Save() == game.Save(), "Goodbye/suicide outcome remains a valid save");
            futures++;
        }
        void Drain(PcSession game)
        { while (game.State.Battle is { } battle && battle.EventCursor < battle.Events.Count) Step(game, g => g.AdvanceEvent()); }
        PcSession Goodbye(bool ally, bool lethal)
        {
            var game = PcSession.New(content, skipOpening: true);
            game.State.Map = 11; game.State.WorldPlayerGroup = 1; game.State.X = 128; game.State.Y = 128;
            game.State.TestAssisted = true;
            // Actor70 and these resources are the retained original QA096
            // snapshots' actual story-derived Chiaotzu form, not a new route.
            var chiaotzu = PcFighter.Create(data, 70, 6, 37);
            chiaotzu.Hp = chiaotzu.MaxHp = 468;
            chiaotzu.Ki = chiaotzu.MaxKi = 108;
            chiaotzu.Bp = lethal ? 21495 : 1;
            game.State.Party = [chiaotzu];
            if (ally) game.State.Party.Add(PcFighter.Create(data, 57, 0, 37));
            game.State.Inventory = [];
            game.BeginBattle(41);
            foreach (var enemy in game.State.Battle!.Enemies)
            {
                enemy.Hp = 0; enemy.Ki = 0; enemy.Bp = lethal ? 1 : 15000;
                enemy.Attack = enemy.Defense = 1; enemy.Style = 0;
                enemy.Status = 0x81; // Isolate caster resources from later retaliation.
            }
            game.State.Battle.Enemies[0].Hp = lethal ? 1 : 60000;
            game.State.Battle.Enemies[0].MaxHp = 60000;
            game.State.Hand[0] = new(8, 4, 5);
            game.State.Hand[1] = new(1, 1, 6);
            return game;
        }
        foreach (var ally in new[] { false, true })
        {
            var game = Goodbye(ally, true);
            var experience = game.State.Party.Select(p => p.Experience).ToArray();
            Check(game.AvailableSkills(0, 0).Contains(3) && game.SkillCost(0, 0, 3) == 16,
                "Retained Chiaotzu form publicly selects source Goodbye for16 Ki");
            PcOrder[] orders = ally ? [new(0, 0, 3, 0), new(1, 1, 0, game.BattleOrderTargets(1, 1, 0).Single())] : [new(0, 0, 3, 0)];
            Step(game, g => g.CommitRound(orders)); rounds++;
            Check(game.State.Battle!.Events.Any(e => !e.EnemyActor && e.Actor == 0 && e.Action == 27 &&
                    e.Kind == PcBattleEventKind.Damage && e.Ko) &&
                !game.State.Battle.Events.Any(e => !e.EnemyActor && e.Kind == PcBattleEventKind.SelfDestruct),
                "Lethal source3A records the enemy defeat without a fabricated caster self-KO");
            Check(game.State.Party[0] is { Hp: 468, Ki: 92 } && game.State.Phase == PcPhase.Victory,
                "Lethal Goodbye retains the original468 HP/92 Ki and reaches victory");
            Check(game.State.Party.Select(p => p.Experience).SequenceEqual(experience), "Victory rewards still wait for event completion");
            Drain(game); Step(game, g => g.CompleteVictory());
            // An ordinary reward roll may append item receipts. Confirm them
            // through saved futures before checking the final field roster.
            Drain(game);
            Check(game.State.Phase == PcPhase.Field && game.State.Battle is null && game.State.Party.Count == (ally ? 2 : 1) &&
                game.State.Party.Any(p => p.Curve == 6 && p.Hp > 0 && !p.Unavailable) &&
                !game.State.StoredParty.Any(p => p.Curve == 6 && p.Hp == 0),
                "Solo and matched-ally Goodbye victories retain Chiaotzu in the active field party");
            Check(game.State.Party.All(p => p.Experience > experience[p.Curve == 6 ? 0 : 1]),
                "Living Goodbye caster and ally receive their ordinary victory rewards");
        }
        var nonlethal = Goodbye(false, false);
        Step(nonlethal, g => g.CommitRound([new(0, 0, 3, 0)])); rounds++;
        Check(nonlethal.State.Battle!.Events.Any(e => !e.EnemyActor && e.Actor == 0 && e.Action == 27 && e.Kind == PcBattleEventKind.Damage) &&
            nonlethal.State.Battle.Enemies[0].Hp > 0 && nonlethal.State.Phase == PcPhase.Battle,
            "Original low-BP nonlethal Goodbye leaves a live opponent");
        Check(nonlethal.State.Party[0] is { Hp: 468, Ki: 92 } &&
            !nonlethal.State.Battle.Events.Any(e => !e.EnemyActor && e.Kind == PcBattleEventKind.SelfDestruct),
            "Nonlethal source3A consumes16 Ki without killing its caster");
        Drain(nonlethal);

        // A genuine double KO remains defeat: original enemy effect2C/raw13,
        // not Goodbye/raw27. This preserves the source defeat-before-victory rule.
        var doubleKo = PcSession.New(content, seed: 0x3471, skipOpening: true);
        doubleKo.State.TestAssisted = true;
        doubleKo.State.Party = [PcFighter.Create(data, 0, 0, 1)];
        doubleKo.State.Party[0].Hp = 1; doubleKo.State.Party[0].Bp = 1;
        doubleKo.State.Hand[0] = new(1, 8, 0);
        doubleKo.State.Inventory = Enumerable.Range(0, 24).Select(_ => new PcInventoryItem(13, 0)).ToList();
        doubleKo.BeginBattle(18);
        var suicide = doubleKo.State.Battle!.Enemies.Single();
        suicide.Hp = 19; suicide.MaxHp = 60000; suicide.Bp = 100000;
        suicide.Attack = suicide.Defense = 8; suicide.Style = 5;
        var xp = doubleKo.State.Party[0].Experience; var level = doubleKo.State.Party[0].Level;
        var inventory = JsonSerializer.Serialize(doubleKo.State.Inventory); var zeni = doubleKo.State.Zeni;
        Step(doubleKo, g => g.CommitRound([new(0, 0, 0, 0)])); rounds++;
        Check(doubleKo.State.Battle.Events.Any(e => e.EnemyActor && e.Action == 13 && e.Kind == PcBattleEventKind.Damage && e.Ko) &&
            doubleKo.State.Battle.Events.Any(e => e.EnemyActor && e.Kind == PcBattleEventKind.SelfDestruct) &&
            doubleKo.State.Party[0].Hp == 0 && doubleKo.State.Battle.Enemies.Single().Hp == 0,
            "True source2C enemy suicide still defeats its target and itself");
        Check(doubleKo.State.Phase == PcPhase.Defeat, "True simultaneous defeat retains player-defeat precedence");
        Drain(doubleKo); var rejected = doubleKo.Save();
        try { doubleKo.CompleteVictory(); throw new InvalidOperationException("True double KO admitted rewards"); }
        catch (InvalidOperationException error) when (error.Message != "True double KO admitted rewards") { refusedRewards++; }
        Check(doubleKo.Save() == rejected && doubleKo.State.Party[0].Experience == xp && doubleKo.State.Party[0].Level == level &&
            JsonSerializer.Serialize(doubleKo.State.Inventory) == inventory && doubleKo.State.Zeni == zeni &&
            doubleKo.State.Battle!.RewardReceipt is null && !doubleKo.State.Battle.RewardsGranted,
            "True double-KO defeat rejects all rewards and field return atomically");
        return new { Passed = true, Checks = checks, SavedFutures = futures, ActualNativeRounds = rounds, DoubleKoRewardsRefused = refusedRewards,
            Scope = "Source2C/raw13 suicide retained; source3A/raw27 Goodbye preserves its caster in lethal solo, matched ally and nonlethal public rounds; canonical futures, ordinary rewards and genuine enemy-suicide double-KO defeat. Declared isolated fixtures reuse original QA096 resources; no earned campaign, full hidden-state synchronization, original BP artifact or audio claim." };
    }
}
