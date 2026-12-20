using System.Text.Json;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeCore.Battle.Power;

internal static class PcCombatChecks
{
    internal static string[] Run(PcContent content, byte[] rom)
    {
        void Check(bool value, string name) { if (!value) throw new InvalidOperationException(name); }
        void Reject(Action action, string name)
        { try { action(); } catch (Exception ex) when (ex is ArgumentException or InvalidDataException or InvalidOperationException) { return; } throw new InvalidOperationException("Accepted " + name); }
        var data = content.Data; var reference = new OriginalEffectData(rom);
        for (var id = 0; id < 128; id++)
        {
            Check(data.Combat.ProgressProfiles[id] == ((reference.ReadByte(0x0D8269 + id / 2) >> (id % 2 == 0 ? 4 : 0)) & 15), "Converted progress profile");
            Check(data.Combat.TargetPolicies[id] == reference.ReadByte(0x0D8370 + id), "Converted target policy");
        }
        for (var i = 0; i < 24; i++) Check(data.Combat.ProgressDeltas[i] == reference.ReadByte(0x05A03E + i), "Converted progress delta");
        for (var i = 0; i < 40; i++) Check(data.Combat.TargetWeights[i] == reference.ReadByte(0x05B3ED + i), "Converted target weight");
        var compared = 0;
        foreach (var actorId in new[] { 0, 1, 2 }) foreach (var skill in data.Actor(actorId).Skills.Where(s => s.Selector != 255 && s.Selector != 4))
        foreach (var attack in new byte[] { 1, 4, 8 }) foreach (var stage in new byte[] { 0, 1, 2, 3 }) foreach (var latch in new byte[] { 0, 15 })
        {
            var source = data.CreateActor(actorId, actorId == 0 ? 0 : actorId == 1 ? 2 : null, 3); var target = actorId == 2 ? data.CreateActor(0, 0, 3) : data.CreateActor(2);
            var action = data.ResolveAction(actorId, skill.Slot, attack);
            source.CardAttack = attack; source.CardDefense = 5; source.Mode = 5; source.ActionId = action.ActionId;
            source.ActionMetadata = action.Metadata; source.ActionScale = action.Scale;
            target.CardAttack = 5; target.CardDefense = 6; target.Mode = 7;
            var power = CardBattlePower.CalculateEffectiveBattlePower(source) & 0xFFFFFF;
            var targetPower = CardBattlePower.CalculateEffectiveBattlePower(target) & 0xFFFFFF;
            var hits = BattleResultAccumulator.Calculate(source, target, power, targetPower, action.Metadata, latch, 0, stage, 1);
            var modifier = AttackScaleSetup.Evaluate(action.ActionId, false, stage, latch, 0).Modifier;
            var damage = DamageFormula.Calculate(new() { AttackerEffectiveBattlePower = power, DefenderEffectiveBattlePower = targetPower,
                AttackCardValue = attack, DefenseCardValue = target.CardDefense, DefenseRepeatCounter = 1, AttackScale = action.Scale,
                AttackScaleModifier = hits == 0 ? 1 : modifier, DefenseScale = target.DefenseScale, TargetMaxHp = target.MaxHp, Entry = DamageFormulaEntry.ShiftBy3 });
            var rank = damage.Rank;
            if (actorId != 2) rank = stage < 2 ? rank & 1 : stage == 2 ? rank < 2 ? 1 : 3 : rank;
            var original = PcReferenceCombat.Calculate(rom, source, target, 5, stage, latch, modifier, 1, actorId == 2);
            Check(original.Hits == hits && original.Rank == rank && original.Damage == damage.Damage, $"Original calculation {actorId}/{skill.Slot}/{attack}/{stage}/{latch}: ref {original} pc {hits}/{rank}/{damage.Damage}");
            compared++;
        }
        PcSession Fixture()
        {
            var game = PcSession.New(content, skipOpening: true);
            game.State.Party = [PcFighter.Create(data, 0, 0, 1), PcFighter.Create(data, 1, 2, 1)];
            var npc = game.VisibleNpcs.Single(n => n.TriggerScript == 1);
            game.State.X = npc.X; game.State.Y = npc.Y + npc.HalfHeight + 7; game.Move(0, -1);
            game.State.Battle!.Enemies[0].Attack = 2; game.State.Battle.Enemies[0].Defense = 2; game.State.Battle.Enemies[0].Style = 3;
            return game;
        }
        void Round(PcSession game, PcOrder[] orders)
        {
            var saved = game.Save(); var copy = PcSession.Restore(content, saved);
            game.CommitRound(orders); copy.CommitRound(orders); Check(game.Save() == copy.Save(), "Saved committed combat future");
            var cursorChecks = 0;
            while (game.State.Battle!.EventCursor < game.State.Battle.Events.Count)
            {
                Check(PcSession.Restore(content, game.Save()).Save() == game.Save(), "Canonical event/hold save");
                Check(game.AdvanceEvent() == copy.AdvanceEvent(), "Saved combat event future"); cursorChecks++;
            }
            Check(cursorChecks > 0 && game.Save() == copy.Save(), "Combat events finish identically");
        }
        var growth = PcSession.New(content, skipOpening: true); growth.BeginBattle(8);
        Check(growth.State.Battle!.Enemies.Select(e => e.FormationSlot).SequenceEqual(new[] { 1, 2, 3, 4 }), "Original even-count enemy formation slots");
        var earned = growth.State.Battle!.Enemies.Sum(e => data.Actor(e.Id).Experience);
        var levelResults = new List<PcReferenceCombat.LevelResult>();
        foreach (var fighter in growth.State.Party)
        {
            fighter.Hp = 1; fighter.Ki = 0;
            fighter.Experience = data.Curves.Single(c => c.Id == fighter.Curve).Levels.Single(l => l.Level == 3).Experience - earned;
            levelResults.Add(PcReferenceCombat.LevelUp(rom, fighter.ToRecord(data), fighter.Curve!.Value, fighter.Experience + earned));
        }
        // Isolated reward-state fixture verifies real progression, without an earned route claim.
        foreach (var e in growth.State.Battle.Enemies) e.Hp = 0;
        growth.State.Phase = PcPhase.Victory; PcBattleDropChecks.FinishVictory(growth);
        for (var i = 0; i < 2; i++)
        {
            var p = growth.State.Party[i]; var expected = levelResults[i];
            Check(p.Level == expected.Level && p.Hp == expected.Hp && p.Ki == expected.Ki && p.MaxHp == expected.MaxHp && p.MaxKi == expected.MaxKi && p.Bp == expected.Bp,
                "Original additive BP/Ki, absolute HP and full level-up restoration");
        }
        var held = Fixture(); held.State.TestAssisted=true;held.State.Inventory.Add(new(26,132));held.UseBattleItem(held.State.Inventory.Count-1,-1); held.State.Hand[0] = new(8, 8, 1); held.State.Hand[1] = new(1, 1, 2);
        var gokuKi = held.State.Party[0].Ki;
        Round(held, [new(0, 0, PcSession.GrabSkill, 0), new(1, 1, 0, 0)]);
        Check(held.State.Battle!.RaditzStage == PcRaditzStage.Held && held.PlanningPlayers.SequenceEqual(new[] { 1 }), "Goku stays committed while holding");
        Check(held.State.Party[0].Ki == gokuKi && held.State.Battle.Events.Any(e => e.Kind == PcBattleEventKind.Grab) &&
            held.State.Battle.Events.Any(e => e.Kind == PcBattleEventKind.HoldDamage && e.Damage is >= 4 and <= 11), "Free grab and Raditz hold damage");
        held.State.Hand[0] = new(8, 8, 5); var piccoloKi = held.State.Party[1].Ki;
        var before = held.Save(); Reject(() => held.CommitRound([new(0, 1, 0, 0), new(1, 0, 4, 0)]), "reassigning held Goku"); Check(held.Save() == before, "Held order rejection atomic");
        Round(held, [new(1, 0, 4, 0)]);
        Check(held.State.Phase == PcPhase.Victory && held.State.Battle!.Enemies[0].Hp == 0 && held.State.Party[0].Hp == 0 && held.State.Party[1].Hp > 0, "Held Special Beam Cannon defeats Raditz and sacrifices Goku");
        Check(held.State.Party[1].Ki == piccoloKi - 10 && held.State.Battle.Events.Any(e => e.Kind == PcBattleEventKind.Sacrifice), "Beam Ki and sacrifice event");
        var xp = held.State.Party[1].Experience; var savedVictory = PcSession.Restore(content, held.Save());
        PcBattleDropChecks.FinishVictory(held); PcBattleDropChecks.FinishVictory(savedVictory);
        Check(held.Save() == savedVictory.Save() && held.State.Party[1].Experience == xp + 250 && held.State.Party[0].Experience == 0 &&
            held.State.StoryFlags.Contains("raditz:goku-sacrificed") && held.State.Story?.Stage == PcStoryStage.RaditzAftermath, "Raditz reward once and explicit aftermath boundary");
        before = held.Save(); Reject(held.CompleteVictory, "duplicate Raditz XP"); Check(before == held.Save(), "Duplicate XP rejection atomic");

        var free = Fixture(); free.State.Hand[0] = new(8, 8, 1); free.State.Hand[1] = new(7, 7, 5);
        var enemyHp = free.State.Battle!.Enemies[0].Hp;
        Round(free, [new(0, 0, 0, 0), new(1, 1, 4, 0)]);
        Check(free.State.Battle!.Enemies[0].Hp == enemyHp && free.State.Party[0].Hp > 0, "Pre-grab Raditz damage is rank restricted");
        var illegal = Fixture(); illegal.State.Hand[0] = new(8, 8, 5); illegal.State.Party[1].Ki = 9;
        before = illegal.Save(); Reject(() => illegal.CommitRound([new(0, 1, 0, 0), new(1, 0, 4, 0)]), "unaffordable beam"); Check(before == illegal.Save(), "Ki rejection atomic");
        illegal.State.Party[1].Ki = 20; illegal.State.Hand[0] = new(8, 8, 2); before = illegal.Save();
        Reject(() => illegal.CommitRound([new(0, 1, 0, 0), new(1, 0, 4, 0)]), "beam without Ki card"); Check(before == illegal.Save(), "Card style rejection atomic");
        var broken = Fixture(); broken.State.TestAssisted=true;broken.State.Inventory.Add(new(26,132));broken.UseBattleItem(broken.State.Inventory.Count-1,-1); broken.State.Hand[0] = new(8, 8, 1); broken.State.Hand[1] = new(1, 1, 2);
        Round(broken, [new(0, 0, PcSession.GrabSkill, 0), new(1, 1, 0, 0)]); broken.State.Party[0].Hp = 1;
        broken.State.Hand[0] = new(1, 1, 2); broken.State.Battle!.Enemies[0].Attack = 8;
        Round(broken, [new(1, 0, 0, 0)]);
        Check(broken.State.Battle!.RaditzStage == PcRaditzStage.Released && broken.State.Battle.Holder is null && broken.State.Party[0].Hp == 0, "Goku death releases the hold");
        var tie = Fixture(); tie.State.Hand[0] = new(4, 1, 1); tie.State.Hand[1] = new(4, 8, 2); tie.State.Battle!.Enemies[0].Attack = 4; tie.State.Battle.Enemies[0].Defense = 4;
        tie.CommitRound([new(0, 0, 0, 0), new(1, 1, 0, 0)]);
        Check(tie.State.Battle.Events[0].Actor == 1 && !tie.State.Battle.Events[0].EnemyActor, "Defense card breaks attack-rank priority ties");
        var solar = Fixture(); solar.State.AttackRandom = 3;
        solar.State.Hand[0] = new(8, 8, 5); solar.State.Hand[1] = new(1, 1, 2);
        var solarCost = solar.SkillCost(0, 0, 4); var solarKi = solar.State.Party[0].Ki;
        Round(solar, [new(0, 0, 4, 0), new(1, 1, 0, 0)]);
        Check(solar.State.Battle!.Events.Any(e => e.Kind == PcBattleEventKind.SolarFlare && !e.Missed) &&
            solar.State.Battle.Events.Any(e => e.Kind == PcBattleEventKind.StatusSkipped && e.EnemyActor) &&
            solar.State.Party[0].Ki == solarKi - solarCost, "Solar Flare applies source stun, skipped enemy action and Ki cost");
        var corrupt = Fixture(); var bad = JsonSerializer.Deserialize<PcSave>(corrupt.Save())!;
        bad.Battle!.RaditzStage = PcRaditzStage.Held; bad.Battle.Holder = 1;
        Reject(() => PcSession.Restore(content, JsonSerializer.Serialize(bad)), "wrong holder identity");
        return [$"Converted combat profiles/targets and {compared} pure translated hit/damage/staging calculations match development reference rules.",
            "Player BP/Ki level increments and full HP/Ki restoration match the existing pure translated progression routine.",
            "Goku grab locks his orders; Raditz chips the holder; saved beam/cost/sacrifice/XP futures match and invalid orders spend nothing.",
            "Pre-grab damage remains restricted, Ki-card/affordability gates reject atomically, holder death releases and defense breaks priority ties.",
            "Raditz combat reward enters the PC aftermath owner; full campaign, counter/followup, remaining AI and presentation acceptance remain open."];
    }
}
