using System.Text.Json;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeRuntime;

internal static class PcOrdinaryVictoryCleanupChecks
{
    internal static object Run(PcContent content, byte[] rom)
    {
        var data = content.Data;
        var checks = 0; var futures = 0; var sourceRows = 0; var storedRows = 0;
        var actualRounds = 0; var paralysisAttempts = 0; var sourceCases = 0; var receipts = 0;
        void Check(bool ok, string why)
        { if (!ok) throw new InvalidOperationException(why); checks++; }
        void Step(PcSession game, Action<PcSession> action)
        {
            var save = game.Save(); var copy = PcSession.Restore(content, save);
            Check(copy.Save() == save, "Ordinary cleanup canonical save");
            action(game); action(copy);
            Check(game.Save() == copy.Save(), "Ordinary cleanup exact saved future");
            Check(PcSession.Restore(content, game.Save()).Save() == game.Save(), "Ordinary cleanup result restores canonically");
            futures++;
        }
        void Drain(PcSession game)
        { while (game.State.Battle is { } battle && battle.EventCursor < battle.Events.Count) Step(game, g => g.AdvanceEvent()); }
        PcFighter Ally(int id, int curve, int level)
        {
            var fighter = curve is >= 8 and <= 10 ? PcFighter.Create(data, id) : PcFighter.Create(data, id, curve, level);
            fighter.Curve = fighter.RosterIdentity = curve; fighter.Level = level;
            fighter.Bp = 12345; fighter.Hp = Math.Max(1, fighter.MaxHp / 2); fighter.Ki = Math.Min(7, fighter.MaxKi);
            return fighter;
        }
        PcSession Fixture(int encounter = 41)
        {
            var game = PcSession.New(content, skipOpening: true);
            game.State.Map = 11; game.State.WorldPlayerGroup = 1; game.State.X = 128; game.State.Y = 128;
            game.State.TestAssisted = true;
            game.State.Party = [Ally(9, 1, 20), Ally(1, 2, 20)];
            game.State.Inventory = Enumerable.Range(0, 24).Select(_ => new PcInventoryItem(13, 0)).ToList();
            game.State.Inventory[4] = new(15, 0) { Porunga = new(100, 128) };
            game.BeginBattle(encounter);
            return game;
        }
        void Win(PcSession game)
        { foreach (var enemy in game.State.Battle!.Enemies) enemy.Hp = 0; game.State.Phase = PcPhase.Victory; }
        int Reward(PcSession game) => game.State.Battle!.Enemies.Where(e => !e.Unavailable)
            .Sum(e => data.Actor(game.State.EnemyCardIdentities[e.FormationSlot]).Experience);
        // This source oracle runs only translated field/reward rules. It has no
        // processor, original instruction execution, player file or device.
        EffectVmMemory SourceAfterRewards(PcSession game)
        {
            var memory = new EffectVmMemory(new byte[0x20000]);
            memory.WriteByte(0x1A0, game.State.Map); memory.WriteByte(0x1BB, game.State.Party.Count);
            var reward = Reward(game);
            void Write(int address, PcFighter fighter, bool grant)
            {
                var record = fighter.ToRecord(data);
                // Rewards restore the battle's retained base power before XP;
                // the later 05:97C9 exit then keeps only the high flag pair.
                if ((record.SlotFlags & 0xC0) == 0xC0 && fighter.BattlePowerBackup is { } basePower)
                    record.BaseBattlePower = basePower;
                record.SlotFlags = (byte)(record.SlotFlags & 0xC0);
                var experience = fighter.Experience;
                if (grant && reward > 0 && fighter.Hp > 0 && !fighter.Unavailable && fighter.BattlePresent && fighter.Curve is { } curve && fighter.Id != 74)
                {
                    experience = Math.Min(0xFFFFFF, experience + reward);
                    var leveled = PcReferenceCombat.LevelUp(rom, record, curve, experience);
                    record.Level = checked((byte)leveled.Level); record.CurrentHp = leveled.Hp; record.CurrentKi = leveled.Ki;
                    record.MaxHp = leveled.MaxHp; record.MaxKi = leveled.MaxKi; record.BaseBattlePower = leveled.Bp;
                }
                memory.WriteByte(address, record.SlotFlags); memory.WriteByte(address + 1, record.CardId);
                memory.WriteByte(address + 2, record.Level); memory.WriteWord(address + 3, record.CurrentHp); memory.WriteWord(address + 5, record.CurrentKi);
                memory.WriteWord(address + 7, (int)record.BaseBattlePower); memory.WriteByte(address + 9, (int)(record.BaseBattlePower >> 16));
                memory.WriteWord(address + 10, record.MaxHp); memory.WriteWord(address + 12, record.MaxKi);
                memory.WriteByte(address + 14, record.PriorityValue); memory.WriteWord(address + 15, experience); memory.WriteByte(address + 17, experience >> 16);
                memory.WriteByte(address + 18, record.ActionId); memory.WriteByte(address + 19, record.ActionCursor);
                memory.WriteByte(address + 20, record.CardAttack); memory.WriteByte(address + 21, record.CardDefense); memory.WriteByte(address + 22, record.Mode);
                memory.WriteByte(address + 23, record.Defense); memory.WriteByte(address + 25, record.StatusCounter);
                memory.WriteByte(address + 27, record.FavoriteCardStyle); memory.WriteByte(address + 28, record.OriginalRosterIndex);
            }
            foreach (var fighter in game.State.StoredParty) Write(0x2800 + fighter.Curve!.Value * 32, fighter, false);
            for (var i = 0; i < game.State.Party.Count; i++) Write(0xB00 + i * 32, game.State.Party[i], true);
            memory.WriteByte(0x1B2, game.State.Inventory.Count);
            for (var i = 0; i < game.State.Inventory.Count; i++)
            { memory.WriteByte(0x100 + i * 2, game.State.Inventory[i].Id); memory.WriteByte(0x101 + i * 2, game.State.Inventory[i].Attributes); }
            PcNamekFairyReference.Reload(rom, memory);
            return memory;
        }
        void Compare(PcSession game, EffectVmMemory memory)
        {
            void Row(PcFighter fighter, int at, bool stored)
            {
                var record = fighter.ToRecord(data);
                Check((fighter.Id, fighter.Level, fighter.Hp, fighter.Ki, fighter.MaxHp, fighter.MaxKi, fighter.Bp, fighter.Experience) ==
                    (memory.ReadByte(at + 1), memory.ReadByte(at + 2), memory.ReadWord(at + 3), memory.ReadWord(at + 5), memory.ReadWord(at + 10), memory.ReadWord(at + 12), (long)memory.ReadLong(at + 7), memory.ReadLong(at + 15)),
                    "Ordinary field cleanup preserves exact source identity, earned levels and resource words");
                Check(record.SlotFlags == memory.ReadByte(at) && record.PriorityValue == memory.ReadByte(at + 14) &&
                    record.Defense == memory.ReadByte(at + 23) && record.FavoriteCardStyle == memory.ReadByte(at + 27) &&
                    fighter.QueuedAction == memory.ReadByte(at + 18) && fighter.ActionCursor == memory.ReadByte(at + 19) && fighter.Status == memory.ReadByte(at + 25),
                    $"Ordinary cleanup physical row {(stored ? "stored" : "active")} {at:X4}, id {fighter.Id}, curve {fighter.Curve}, roster {fighter.RosterIdentity}: " +
                    $"actual flags/rage/def/favorite/action/cursor/status {record.SlotFlags}/{record.PriorityValue}/{record.Defense}/{record.FavoriteCardStyle}/{fighter.QueuedAction}/{fighter.ActionCursor}/{fighter.Status}; " +
                    $"source {memory.ReadByte(at)}/{memory.ReadByte(at + 14)}/{memory.ReadByte(at + 23)}/{memory.ReadByte(at + 27)}/{memory.ReadByte(at + 18)}/{memory.ReadByte(at + 19)}/{memory.ReadByte(at + 25)}");
                if (stored) storedRows++; else sourceRows++;
            }
            Check(game.State.Phase == PcPhase.Field && game.State.Battle is null && game.State.Party.Count == memory.ReadByte(0x1BB), "Ordinary victory returns field with source compacted count");
            for (var i = 0; i < game.State.Party.Count; i++) Row(game.State.Party[i], 0xB00 + i * 32, false);
            foreach (var fighter in game.State.StoredParty) Row(fighter, 0x2800 + fighter.Curve!.Value * 32, true);
            for (var i = 0; i < game.State.Inventory.Count; i++)
                Check(game.State.Inventory[i].Id == memory.ReadByte(0x100 + i * 2) && game.State.Inventory[i].Attributes == memory.ReadByte(0x101 + i * 2), "Ordinary return refreshes exact field item attributes in place");
            sourceCases++;
        }
        string Stable(PcSession game) => JsonSerializer.Serialize(new { game.State.Hand, game.State.Zeni, game.State.AttackRandom, game.State.DefenseRandom,
            game.State.Ticks, game.State.X, game.State.Y, game.State.Facing, game.State.Map, game.State.Flying, game.State.StoryFlags });
        foreach (var variant in Enumerable.Range(0, 4))
        {
            var game = Fixture();
            game.State.Party = [Ally(9, 1, 10), Ally(10, 3, 12), Ally(35, 9, 15), Ally(12, 5, 12), Ally(36, 10, 15),
                new() { Id = 84, Curve = 12, RosterIdentity = 12, Level = 0, Hp = 51, MaxHp = 51, Ki = 6, MaxKi = 6 }, Ally(15, 7, 21)];
            var reward = Reward(game);
            game.State.Party[0].Experience = data.Curves.Single(c => c.Id == 1).Levels.Single(l => l.Level == 11).Experience - reward;
            game.State.Party[1].Hp = 0;
            game.State.Party[3].Unavailable = true;
            for (var i = 0; i < game.State.Party.Count; i++)
            {
                var fighter = game.State.Party[i]; fighter.BattleDefense = checked((byte)(90 + i)); fighter.BattleFavorite = 7;
                fighter.BattleRage = checked((byte)(40 + i)); fighter.Status = checked((byte)(129 + (variant + i) % 4));
                fighter.QueuedAction = 3; fighter.ActionCursor = 5; fighter.StatusGate = checked((byte)(1 << (i % 3)));
                fighter.BodyFlags = (byte)((fighter.ToRecord(data).SlotFlags & 0xC0) | 0x30);
            }
            if ((variant & 1) != 0) game.ReorderParty([6, 1, 4, 3, 2, 5, 0]);
            var previous = Ally(10, 3, 10); previous.Hp = 0; previous.Unavailable = true;
            game.State.StoredParty = [Ally(0, 0, 20), previous];
            var casualtyXp = game.State.Party.Single(p => p.Curve == 3).Experience;
            Win(game); var expected = SourceAfterRewards(game); var stable = Stable(game);
            var porunga = game.State.Inventory[4].Porunga; var gates = game.State.Party.ToDictionary(p => p.Curve!.Value, p => p.StatusGate);
            Step(game, g => g.CompleteVictory()); Compare(game, expected);
            Check(Stable(game) == stable && game.State.Inventory[4].Porunga == porunga, "Cleanup preserves hand, random streams, clocks, location, economy, flags and partial wishes");
            Check(game.State.Party.Concat(game.State.StoredParty).Where(p => gates.ContainsKey(p.Curve!.Value)).All(p => p.StatusGate == gates[p.Curve!.Value]), "Field record cleanup does not invent a separate status-gate scratch reset");
            var survivor = game.State.Party.Single(p => p.Curve == 1);
            var storedCasualty = game.State.StoredParty.Single(p => p.Curve == 3);
            Check(survivor.Level == 11 && storedCasualty.Experience == casualtyXp,
                $"Living XP/level healing precedes cleanup; casualty keeps prior XP and replaces old stored identity: survivor level {survivor.Level}, stored XP {storedCasualty.Experience}, prior casualty XP {casualtyXp}");
            Check(game.State.Party.Where(p => p.Curve is 9 or 10).All(p => p.ToRecord(data).PriorityValue == 3), "Both fixed Namek companions use source curve-zero field Rage rather than actor default two");
        }
        // 06:E837 normalizes 3A even on a KO. The existing pre-reward
        // RestoreBattlePower owns that conversion before this cleanup helper.
        foreach (var knockedOut in new[] { false, true })
        {
            var game = Fixture();
            var goku = Ally(58, 0, 20); goku.BattleRage = 42; goku.BattleDefense = 90; goku.BattleFavorite = 7;
            if (knockedOut) goku.Hp = 0;
            game.State.Party = [goku, Ally(1, 2, 20)];
            Win(game); var expected = SourceAfterRewards(game);
            Step(game, g => g.CompleteVictory()); Compare(game, expected);
            var normalized = knockedOut ? game.State.StoredParty.Single(p => p.Curve == 0) : game.State.Party.Single(p => p.Curve == 0);
            Check(normalized.Id == 57, "Living and stored KO 3A bodies return as source 39 identity");
        }
        // The persistent +1C byte owns the storage destination; a native
        // borrowed-body curve hint must not overwrite a different saved ally.
        var borrowed = Fixture();
        var casualty = Ally(1, 2, 7); casualty.Hp = 0; casualty.RosterIdentity = 3;
        casualty.BattleDefense = 91; casualty.BattleFavorite = 7;
        borrowed.State.Party.Add(casualty);
        var storedPiccolo = Ally(1, 2, 12); storedPiccolo.Hp = 0; storedPiccolo.Unavailable = true;
        borrowed.State.StoredParty = [storedPiccolo, Ally(10, 3, 12)];
        Win(borrowed); var borrowedSource = SourceAfterRewards(borrowed);
        Step(borrowed, g => g.CompleteVictory()); Compare(borrowed, borrowedSource);
        Check(borrowed.State.StoredParty.Single(p => p.Curve == 2).Level == 12 &&
            borrowed.State.StoredParty.Single(p => p.Curve == 3) is { Id: 1, RosterIdentity: 3, Level: 7 },
            "KO source roster identity chooses its stored slot without replacing the other body's native curve slot");
        // Keep an actual Paralyze Beam outcome pending across an ally's final
        // strike. The original status must remain until field re-entry, then
        // must not cause a skipped turn in the following ordinary encounter.
        PcSession? paralyzed = null;
        for (var seed = 0; seed < 64 && paralyzed is null; seed++)
        {
            var game = Fixture(); game.State.AttackRandom = checked((ushort)seed);
            foreach (var fighter in game.State.Party) { fighter.MaxHp = fighter.Hp = 60000; fighter.Bp = 1000; }
            var foe = game.State.Battle!.Enemies.First(e => e.Id == 22);
            foreach (var enemy in game.State.Battle.Enemies) enemy.Hp = 0;
            foe.Hp = foe.MaxHp = 60000; foe.Bp = 100000; foe.Ki = 200; foe.Attack = 8; foe.Defense = 8; foe.Style = 5;
            game.State.Hand[0] = new(1, 8, 0);
            var foeIndex = game.State.Battle.Enemies.IndexOf(foe);
            Step(game, g => g.CommitRound([new(0, 0, 0, foeIndex)])); actualRounds++; paralysisAttempts++;
            var beam = game.State.Battle.Events.Any(e => e.EnemyActor && e.Kind == PcBattleEventKind.Paralysis && !e.Missed);
            if (beam && game.State.Party[0].Status >= 129) paralyzed = game;
        }
        Check(paralyzed is not null, "Actual ordinary Namek Bund casts a retained Paralyze Beam");
        var native = paralyzed!; Drain(native);
        var beforeStatus = native.State.Party[0].Status;
        native.State.Party[1].Bp = 1000000; native.State.Hand[0] = new(8, 8, 0);
        foreach (var enemy in native.State.Battle!.Enemies.Where(e => e.Hp > 0))
        { enemy.Hp = 1; enemy.Bp = 1; enemy.Ki = 0; enemy.Attack = 1; enemy.Defense = 1; enemy.Style = 0; }
        var target = native.State.Battle.Enemies.FindIndex(e => e.Hp > 0);
        Step(native, g => g.CommitRound([new(1, 0, 0, target)])); actualRounds++;
        Check(native.State.Phase == PcPhase.Victory && native.State.Party[0].Status == beforeStatus, "Native ally final strike leaves the other fighter's paralysis pending before field cleanup");
        Drain(native); var sourceNative = SourceAfterRewards(native); var resources = Stable(native);
        Step(native, g => g.CompleteVictory()); Compare(native, sourceNative);
        Check(native.State.Party[0].Status == 0 && Stable(native) == resources, "Victory field re-entry clears actual paralysis without consuming resources");
        Step(native, g => g.BeginBattle(41));
        foreach (var enemy in native.State.Battle!.Enemies) { enemy.Hp = enemy.MaxHp = 60000; enemy.Bp = 1000; enemy.Ki = 0; enemy.Attack = 1; enemy.Defense = 8; enemy.Style = 0; }
        native.State.Hand[0] = new(8, 8, 0);
        Step(native, g => g.CommitRound([new(0, 0, 0, 0)])); actualRounds++;
        Check(!native.State.Battle.Events.Any(e => !e.EnemyActor && e.Actor == 0 && e.Kind == PcBattleEventKind.StatusSkipped) &&
            native.State.Battle.Events.Any(e => !e.EnemyActor && e.Actor == 0 && e.Kind == PcBattleEventKind.Damage), "Formerly paralyzed fighter attacks in the next real ordinary battle");
        // The item receipt stays ahead of XP and cleanup. The final ack owns
        // the sole compaction/resource transition and survives save/load.
        var drop = Fixture(); drop.State.Inventory = [new(15, 0) { Porunga = new(100, 128) }];
        var dropEncounter = data.Encounters.First(e => e.Id != 5 && e.Slots.Where(i => i is not null).Sum(i => data.Actor(i!.Value).Experience) > 0 && data.BattleDropChoices[e.Id][0].Length > 0);
        drop.State.Battle = null; drop.State.Phase = PcPhase.Field; drop.BeginBattle(dropEncounter.Id);
        drop.State.Party[0].Status = 131; drop.State.Party[1].Hp = 0; drop.State.AttackRandom = 0; Win(drop);
        var pendingXp = drop.State.Party[0].Experience;
        Step(drop, g => g.CompleteVictory());
        Check(drop.State.Battle?.RewardReceipt is not null && drop.State.Party.Count == 2 && drop.State.Party[0].Status == 131 && drop.State.Party[0].Experience == pendingXp, "Confirmed reward receipt precedes XP/status cleanup and casualty compaction");
        while (drop.State.Battle?.RewardReceipt is not null) { Step(drop, g => g.AdvanceEvent()); receipts++; }
        Check(drop.State.Party.Count == 1 && drop.State.StoredParty.Any(p => p.Curve == 2) && drop.State.Party[0].Status == 0 && drop.State.Inventory[0].Porunga == new PcPorungaStock(100, 128),
            "Final saved reward acknowledgment cleans once and preserves partial wishes");
        return new { Passed = true, Checks = checks, SourceCleanupCases = sourceCases, ActiveSourceRows = sourceRows, StoredSourceRows = storedRows,
            SavedFutures = futures, ActualNativeRounds = actualRounds, ParalysisAttempts = paralysisAttempts, ItemReceipts = receipts,
            Scope = "Ordinary Namek Paralyze Beam, native victory/next fight, source field cleanup and KO storage order, XP before cleanup, exact resources/partial cards and saved futures. Declared isolated battle/stat fixtures; no earned campaign claim." };
    }
}
