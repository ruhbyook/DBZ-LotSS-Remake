using System.Text.Json;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeCore.Battle.Power;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeCore.Random;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

internal static class PcCapturedSuperBlastChecks
{
    internal static object Run(PcContent content, byte[] rom)
    {
        var data = content.Data; var checks = 0; var futures = 0; var captureRounds = 0; var blastRounds = 0; var sourceCases = 0; var refusals = 0; var presentations = 0; var presentationTicks = 0;
        void Check(bool ok, string why) { if (!ok) throw new InvalidOperationException(why); checks++; }
        void Step(PcSession game, Action<PcSession> action)
        {
            var save = game.Save(); var copy = PcSession.Restore(content, save);
            Check(copy.Save() == save, "Captured Super Blast canonical predecessor"); action(game); action(copy);
            Check(game.Save() == copy.Save(), "Captured Super Blast exact saved future");
            Check(PcSession.Restore(content, game.Save()).Save() == game.Save(), "Captured Super Blast canonical successor"); futures++;
        }
        void Drain(PcSession game)
        { while (game.State.Battle is { } battle && battle.EventCursor < battle.Events.Count) Step(game, g => g.AdvanceEvent()); }
        void Reject(PcSession game, PcOrder order)
        {
            var save = game.Save(); try { game.CommitRound([order]); }
            catch (ArgumentException) { Check(game.Save() == save, "Invalid Super Blast order refuses atomically"); refusals++; return; }
            throw new InvalidOperationException("Invalid captured Super Blast order accepted");
        }
        var game = PcSession.New(content, skipOpening: true);
        game.State.Map = 24; game.State.X = game.State.Y = 128; game.State.WorldPlayerGroup = 2; game.State.TestAssisted = true;
        // A declared retained-Ginyu/stat component, not an earned route or a
        // direct edit to the target identity. Both public casts really execute.
        game.State.Party = [PcFighter.Create(data, 49, 7, 36), PcFighter.Create(data, 9, 1, 20)];
        Check(data.Map(24).Regions.Any(r => r.Groups.Contains(71)), "Actual regional Namek encounter71 supplies Jeice2");
        game.BeginBattle(71);
        Check(game.State.Battle!.Enemies.Select(e => e.Id).SequenceEqual(new[] { 45, 48, 48 }), "Real group71 physical bodies are unchanged");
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
            "A single cast keeps Ginyu49 and does not prove Jeice2 acquisition");
        Step(game, g => g.ReorderParty([1, 0])); PrepareCast(1);
        Step(game, g => g.CommitRound([new(1, 0, 4, 1)])); captureRounds++; Drain(game);
        Check(game.State.Party[0] is { Id: 48, Curve: 1, BodyChangeOrigin: 9 } && game.State.Party[1].Id == 49 &&
            game.State.Battle!.BodyChange is { State: 2, Player: 1 }, "Repeated cast/reorder acquires physical Jeice2 outside the newly bound menu alias");
        game.State.Hand[0] = new(8, 8, 5);
        Check(game.SupportedSkills(48).Contains(1) && game.AvailableSkills(0, 0).Contains(1) && game.SkillCost(0, 0, 1) == 6 &&
            game.SkillName(0, 0, 1) == data.Actions.Single(a => a.Id == 63).Name && data.ResolveAction(48, 1, 8) is { ActionId: 63, Metadata: 14, Scale: 30 },
            "Source82:BB8C counted manual slot1/raw3F is Super Blast, with83:888A cost6 and original coefficients");
        Check(game.BattleOrderTargets(0, 0, 1).SequenceEqual(new[] { 0, 1, 2 }), "Raw3F uses ordinary chosen-enemy targeting, not a forced self/group command");
        var acquired = game.Save();
        var low = PcSession.Restore(content, acquired); low.State.Party[0].Ki = 5;
        Check(!low.AvailableSkills(0, 0).Contains(1), "Super Blast requires all six Ki"); Reject(low, new(0, 0, 1, 2));
        var wrong = PcSession.Restore(content, acquired); wrong.State.Hand[0] = new(8, 8, 0);
        Check(!wrong.AvailableSkills(0, 0).Contains(1), "Super Blast requires the ordinary Ki card"); Reject(wrong, new(0, 0, 1, 2));
        Reject(PcSession.Restore(content, acquired), new(0, 0, 1, PcSession.AllBattleTargets));
        int SourceResultHp(BattleRecord target, BattleResultState result)
        {
            var memory = new EffectVmMemory(new byte[0x20000]);
            memory.WriteByte(0x14C2, 0); memory.WriteByte(0xB7, 63 + 31); memory.WriteByte(0xEA3, 71);
            memory.WriteByte(0x1400, 0x40); memory.WriteByte(0x1401, 48); memory.WriteByte(0x1420, 48);
            memory.WriteWord(0x1403, 60000); memory.WriteByte(0x1440, 0x40); memory.WriteByte(0x1441, target.CardId); memory.WriteByte(0x1460, target.CardId);
            memory.WriteWord(0x1443, target.CurrentHp); memory.WriteWord(0x144A, target.MaxHp);
            memory.WriteByte(0x14CC, result.HitCount); memory.WriteByte(0x14CD, result.Rank);
            memory.WriteWord(0x14CF, result.DamageLowWord); memory.WriteByte(0x14D1, result.DamageHigh);
            new OriginalBattleResultApplication(new OriginalEffectData(rom), memory).Apply();
            Check(memory.ReadWord(0x1527) == 0 && memory.ReadWord(0x1403) == 60000,
                "Source85:A5E6 effect5E has no G.bly21-only flag20 override for active Jeice2/30hex and does not hurt its caster");
            return memory.ReadWord(0x1443);
        }
        foreach (var v in new[] { (Attack: 8, Defense: 1, ActorBp: 5000L, TargetBp: 5000L, Latch: 22, Stop: true),
            (Attack: 8, Defense: 8, ActorBp: 5000L, TargetBp: 5000L, Latch: 22, Stop: false),
            (Attack: 1, Defense: 8, ActorBp: 5000L, TargetBp: 10000L, Latch: 15, Stop: false),
            (Attack: 1, Defense: 8, ActorBp: 1L, TargetBp: 0xFFFFFFL, Latch: 22, Stop: true),
            (Attack: 8, Defense: 1, ActorBp: 0xFFFFFFL, TargetBp: 1L, Latch: 22, Stop: true) })
        {
            var actor = data.CreateActor(48); var target = data.CreateActor(48);
            actor.CardAttack = (byte)v.Attack; actor.CardDefense = 8; actor.BaseBattlePower = v.ActorBp; actor.PriorityValue = 3;
            actor.ActionId = 63; actor.ActionMetadata = 14; actor.ActionScale = 30;
            target.CardAttack = 8; target.CardDefense = (byte)v.Defense; target.BaseBattlePower = v.TargetBp; target.PriorityValue = 0;
            target.CurrentHp = target.MaxHp = 60000; target.StatusCounter = v.Stop ? (byte)129 : (byte)0;
            var source = PcReferenceCombat.Calculate(rom, actor, target, 71, 0, (byte)v.Latch, 0, 1, false);
            var power = CardBattlePower.CalculateEffectiveBattlePower(actor); var opposing = CardBattlePower.CalculateEffectiveBattlePower(target);
            var hits = BattleResultAccumulator.Calculate(actor, target, power, opposing, 14, (byte)v.Latch, 0, 0, 1);
            var damage = DamageFormula.Calculate(new() { AttackerEffectiveBattlePower = power, DefenderEffectiveBattlePower = opposing,
                AttackCardValue = actor.CardAttack, DefenseCardValue = target.CardDefense, DefenseRepeatCounter = 1,
                AttackScale = 30, AttackScaleModifier = hits == 0 ? 1 : 0, DefenseScale = target.DefenseScale, TargetMaxHp = target.MaxHp, Entry = DamageFormulaEntry.ShiftBy3 });
            Check((hits, damage.Rank, Math.Min(0xFFFFFF, damage.Damage)) == (source.Hits, source.Rank, (long)source.Damage), "Existing native Super Blast hit/rank/damage matches original strong, defense, miss, weak and24-bit saturation vectors");
            var flags = ActionPropertyFlagConsumer.Apply(data.Actions.Single(a => a.Id == 63).Flags, source.Hits, source.Rank);
            var result = new BattleResultState(flags.HitCount, flags.Rank, source.Damage); var expectedHp = SourceResultHp(target, result);
            PostDamageController.Apply(target, result, BattleSide.Opponent, scenarioId: 71);
            Check(target.CurrentHp == expectedHp, "Jeice2 Super Blast reuses the ordinary source HP/KO result without G.bly's extra flag");
            sourceCases++;
        }
        void Blast(PcSession session, int targetIndex = 2)
        {
            var b = session.State.Battle!; var actor = session.State.Party[0]; var target = b.Enemies[targetIndex];
            // One declared stopped-opponent turn isolates this selectable skill.
            // Reapply it before a later cast, because129 retires through128 to0.
            foreach (var e in b.Enemies) { e.Status = 129; e.Attack = 1; e.Defense = 8; e.Style = 0; e.BattleRage = 0; e.Level = actor.Level + 20; }
            foreach (var p in session.State.Party.Skip(1)) p.Status = 129;
            actor.Status = 0; actor.BattleRage = 3; session.State.Hand[0] = new(8, 8, 5); session.State.AttackRandom = 1;
            var record = actor.ToRecord(data); record.CardAttack = record.CardDefense = 8; record.Mode = 5; record.ActionId = 63; record.ActionMetadata = 14; record.ActionScale = 30;
            var enemy = target.ToRecord(data); var repeat = new RepeatedTargetState(b.RepeatedSide, b.RepeatedTarget, b.RepeatedCount).Select(0, 0, (ushort)(target.FormationSlot * 32)).Count;
            var latch = new OriginalRandomState(1, 0).AdvanceAttack();
            var source = PcReferenceCombat.Calculate(rom, record, enemy, 71, 0, latch, 0, repeat, false);
            var flags = ActionPropertyFlagConsumer.Apply(data.Actions.Single(a => a.Id == 63).Flags, source.Hits, source.Rank);
            var expectedHp = SourceResultHp(enemy, new(flags.HitCount, flags.Rank, source.Damage));
            var hp = target.Hp; var ki = actor.Ki;
            var unchanged = JsonSerializer.Serialize(new { session.State.Zeni, session.State.Inventory, session.State.StoredParty, session.State.StoryFlags,
                Party = session.State.Party.Select(p => new { p.Id, p.Curve, p.RosterIdentity, p.Hp, p.Bp, p.Level, p.Experience, p.MaxHp, p.MaxKi }),
                Others = b.Enemies.Where((e, i) => i != targetIndex).Select(e => new { e.Id, e.Hp, e.Ki, e.Bp }) });
            Step(session, g => g.CommitRound([new(0, 0, 1, targetIndex)])); blastRounds++;
            b = session.State.Battle!; var events = b.Events.Where(e => !e.EnemyActor && e.Actor == 0 && e.Action == 63).ToArray();
            Check(events.Length == 1 && events[0].Target == targetIndex && events[0].Kind == PcBattleEventKind.Damage && events[0].Damage == hp - expectedHp &&
                events[0].Missed == (flags.HitCount == 0) && events[0].Ko == (expectedHp == 0) && b.Enemies[targetIndex].Hp == expectedHp && session.State.Party[0].Ki == ki - 6,
                $"Public Super Blast spends six Ki once and applies the ordinary source contact: expectedHP{expectedHp}/Ki{ki - 6}, actualHP{b.Enemies[targetIndex].Hp}/Ki{session.State.Party[0].Ki}; {JsonSerializer.Serialize(b.Events)}");
            Check(unchanged == JsonSerializer.Serialize(new { session.State.Zeni, session.State.Inventory, session.State.StoredParty, session.State.StoryFlags,
                Party = session.State.Party.Select(p => new { p.Id, p.Curve, p.RosterIdentity, p.Hp, p.Bp, p.Level, p.Experience, p.MaxHp, p.MaxKi }),
                Others = b.Enemies.Where((e, i) => i != targetIndex).Select(e => new { e.Id, e.Hp, e.Ki, e.Bp }) }), "Super Blast preserves caster HP, roster/resources, unselected enemies, levels, XP and economy");
            if (blastRounds == 1 && data.BattleArtwork is not null)
            {
                var index = b.Events.FindIndex(e => !e.EnemyActor && e.Actor == 0 && e.Action == 63 && e.Kind == PcBattleEventKind.Damage);
                while (b.EventCursor < index) Step(session, g => g.AdvanceEvent());
                Step(session, g => g.BeginBattlePresentation());
                var owner = session.State.Battle!.Presentation!;
                Check(owner.PlayerIdentity == 48 && owner.EnemyIdentity == target.Id && !owner.EnemyAttacks && target.Id != 48,
                    "Actual captured Super Blast snapshots player48 against a distinct retained enemy body, without reversing roles");
                if (b.SkillVisuals?.ContainsKey(index) == true) Check(owner.SkillClip is not null, "Existing qualified Super Blast artwork selects its retained clip when available");
                var save = session.Save(); var copy = PcSession.Restore(content, save);
                var pixels = PcBattleRenderer.Render(session);
                Check(pixels.SequenceEqual(PcBattleRenderer.Render(copy)) && session.Save() == save && copy.Save() == save,
                    "Actual native Super Blast rendering is read-only and resumes identical saved pixels");
                var resources = JsonSerializer.Serialize(new { session.State.Party, b.Enemies, session.State.Inventory, session.State.Zeni,
                    session.State.AttackRandom, session.State.DefenseRandom });
                while (session.BattlePresentationActive)
                {
                    Check(presentationTicks < 8192, "Single captured Super Blast presentation remains bounded");
                    Step(session, g => g.TickBattlePresentation()); presentationTicks++;
                }
                Check(b.EventCursor == index + 1 && resources == JsonSerializer.Serialize(new { session.State.Party, b.Enemies,
                    session.State.Inventory, session.State.Zeni, session.State.AttackRandom, session.State.DefenseRandom }),
                    "Complete native playback advances one event without repeating HP damage, Ki cost, inventory or random draws");
                presentations++;
            }
            Drain(session);
        }
        foreach (var scenario in new[] { (ActorBp: 5000L, TargetBp: 5000L, Hp: 60000), (ActorBp: 1L, TargetBp: 0xFFFFFFL, Hp: 60000), (ActorBp: 0xFFFFFFL, TargetBp: 1L, Hp: 125) })
        {
            var session = PcSession.Restore(content, acquired); var actor = session.State.Party[0]; actor.Bp = scenario.ActorBp; actor.Ki = 12;
            foreach (var e in session.State.Battle!.Enemies) { e.Hp = e.MaxHp = 60000; e.Ki = 0; e.Bp = scenario.TargetBp; }
            session.State.Battle.Enemies[2].Hp = scenario.Hp;
            var target = scenario.ActorBp == 5000 ? 0 : 2;
            Blast(session, target);
            if (scenario.ActorBp == 5000) Blast(PcSession.Restore(content, session.Save()), target);
        }
        var dead = PcSession.Restore(content, acquired); dead.State.Battle!.Enemies[2].Hp = 0; Reject(dead, new(0, 0, 1, 2));
        return new { Passed = true, Checks = checks, SourceVectors = sourceCases, ActualCaptureRounds = captureRounds, ActualSuperBlastRounds = blastRounds,
            SavedFutures = futures, PublicOrderRefusals = refusals, NativePresentations = presentations, NativePresentationTicks = presentationTicks,
            Scope = "Captured Jeice2 only: actual regional71 repeated Body Change/reorder acquisition; source manual63/cost6/chosen-enemy rules, ordinary5E damage excluding G.bly21 override, miss/weak/defense/saturation/KO vectors and real saved casts. Isolated assisted retained-Ginyu/stat components, no new normal-party feature or earned campaign claim." };
    }
}
