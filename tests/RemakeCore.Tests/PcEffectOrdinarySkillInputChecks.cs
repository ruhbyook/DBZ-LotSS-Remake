using System.Text.Json;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeCore.Content.Effects;

internal static class PcEffectOrdinarySkillInputChecks
{
    internal static object Run()
    {
        var checks = 0;
        var refusals = 0;
        void Check(bool value, string reason)
        {
            checks++;
            if (!value) throw new InvalidDataException(reason);
        }
        void Reject(Action action, string reason)
        {
            var refused = false;
            try { action(); }
            catch (ArgumentException) { refused = true; }
            Check(refused, reason);
            refusals++;
        }
        var record = new BattleRecord { SlotFlags = 0xC0, CardId = 59, Level = 48,
            CurrentHp = 730, MaxHp = 800, CurrentKi = 185, MaxKi = 189, BaseBattlePower = 4999999,
            Control = 0x80, ActionId = 3, FavoriteCardStyle = 6, OriginalRosterIndex = 4 };
        record.Statuses["source-status"] = 4;
        record.Flags.Add("captured");
        var snapshot = BattleRecordSnapshot.FromRecord(record);
        var player = new EffectSelectedSkillRecord(4, -1, snapshot);
        var before = JsonSerializer.Serialize(player.Snapshot);
        snapshot.CardId = 0;
        snapshot.CurrentHp = 1;
        snapshot.Statuses.Clear();
        snapshot.Flags.Clear();
        record.CardId = 1;
        Check(JsonSerializer.Serialize(player.Snapshot) == before, "Input retained a caller-owned battle snapshot or its containers.");
        var exposed = player.Snapshot;
        exposed.CurrentHp = 2;
        exposed.Statuses.Clear();
        exposed.Flags.Clear();
        Check(JsonSerializer.Serialize(player.Snapshot) == before, "Returned snapshot changed the owned input record.");
        var foe = new EffectSelectedSkillRecord(1, 2, BattleRecordSnapshot.FromRecord(new BattleRecord
            { CardId = 56, Control = 0x80, ActionId = 49, SlotFlags = 0xC0, CurrentHp = 2000, MaxHp = 2000 }));
        EffectSelectedSkillRecord[] party = [player];
        EffectSelectedSkillRecord[] enemies = [foe];
        var result = new EffectSelectedSkillResult(new BattleResultState(0, 2, 3, 255), 1, 47, 0, 0x40, 1, 7);
        var environment = new EffectOrdinarySkillEnvironment(24, 1, 86, 0, 0, false, 22746, 750, false);
        EffectOrdinarySkillInput Input(IEnumerable<EffectSelectedSkillRecord> p, IEnumerable<EffectSelectedSkillRecord> e,
            int selectedPlayer = 4, int selectedEnemy = 1, bool enemy = true) =>
            new(p, e, selectedPlayer, selectedEnemy, enemy, 49, 0x50, result, environment);
        var input = Input(party, enemies);
        party[0] = foe;
        enemies[0] = player;
        Check(input.Party.Single().Index == 4 && input.Party.Single().Snapshot.CardId == 59 &&
            input.Enemies.Single().Index == 1 && input.Enemies.Single().Formation == 2,
            "Input roster changed after caller array replacement.");
        var changedEnvironment = environment with { Clock4F = 1, Clock51 = 2 };
        var changedResult = result with { Modifier = 4, BranchSelector14C1 = 8 };
        Check(input.Environment.Clock4F == 22746 && input.Environment.Clock51 == 750 &&
            input.Result.Modifier == 1 && input.Result.BranchSelector14C1 == 7 &&
            changedEnvironment.Clock4F == 1 && changedResult.Modifier == 4,
            "Immutable environment/result replacement changed existing input.");
        Check(EffectOrdinarySkillInitializer.Supports(input) &&
            EffectOrdinarySkillInitializer.Supports(Input([player], [foe], enemy: false)),
            "Ordinary entry shape should support either selected side.");
        Check(!EffectOrdinarySkillInitializer.Supports(null), "Null input was reported supported.");

        Reject(() => new EffectSelectedSkillRecord(-1, 0, player.Snapshot), "Negative physical index was accepted.");
        Reject(() => new EffectSelectedSkillRecord(9, 0, player.Snapshot), "Physical index beyond captured roster capacity was accepted.");
        Reject(() => new EffectSelectedSkillRecord(0, -2, player.Snapshot), "Formation below party sentinel was accepted.");
        Reject(() => new EffectSelectedSkillRecord(0, 9, player.Snapshot), "Formation beyond captured roster capacity was accepted.");
        Reject(() => new EffectSelectedSkillRecord(0, 0, null!), "Null snapshot was accepted.");
        Reject(() => Input([player, player], [foe]), "Duplicate party physical index was accepted.");
        Reject(() => Input([player], [foe, foe]), "Duplicate enemy physical index was accepted.");
        var sameFormation = new EffectSelectedSkillRecord(2, 2, foe.Snapshot);
        Reject(() => Input([player], [foe, sameFormation]), "Duplicate persistent enemy formation was accepted.");
        Reject(() => Input([player], [new EffectSelectedSkillRecord(1, -1, foe.Snapshot)]), "Enemy party-only formation sentinel was accepted.");
        Reject(() => Input([player], [foe], selectedPlayer: 0), "Missing selected player reference was accepted.");
        Reject(() => Input([player], [foe], selectedEnemy: 0), "Missing selected enemy reference was accepted.");
        Reject(() => Input(null!, [foe]), "Null party was accepted.");
        Reject(() => Input([player], null!), "Null enemies were accepted.");
        Reject(() => Input([null!], [foe]), "Null physical row was accepted.");

        var entryCases = 0;
        int[] specialized = [0x44, 0x4B, 0x52, 0x5F, 0x5A, 0x54, 0x55, 0x59, 0x2A, 0x68];
        for (var effect = 0; effect < 256; effect++)
            foreach (var control in new byte[] { 0x80, 0x88 })
                foreach (var flow in new byte[] { 0, 2, 4, 0x40, 0x44, 0x54, 0xC0, 0xC4 })
                    foreach (var staged in new byte[] { 0, 1, 2, 255 })
                    {
                        var expected = effect >= 0x20 && effect < 0x70 && !specialized.Contains(effect) &&
                            control == 0x80 && (flow & 0x44) != 0x44 && staged != 2;
                        Check(EffectOrdinarySkillInitializer.SupportsEntry((byte)effect, control, flow, staged) == expected,
                            "Shared entry predicate differs from the existing source branch.");
                        entryCases++;
                    }
        Check(EffectOrdinarySkillInitializer.SupportsEntry(0x4D, 0x80, 0x40, 0) &&
            !EffectOrdinarySkillInitializer.SupportsImmediateEntry(0x4D, 0x80, 0x40, 0) &&
            !EffectOrdinarySkillInitializer.SupportsGroupedEntry(0x4D, 0x44, 0),
            "Body Switch retains its ordinary source entry and excludes immediate/grouped entry.");
        return new { Passed = true, Checks = checks, ExistingContractRefusals = refusals,
            EntryShapeCases = entryCases, CallerSnapshotAndContainerOwnership = true,
            PhysicalSlotAndFormationPreserved = true, CoreInputDirectJsonContractIntroduced = false,
            GameplayCommands = 0, SyntheticCapturedRecords = true, LargeResidencyQualified = false };
    }
}
