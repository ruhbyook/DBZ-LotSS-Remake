using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeRuntime;

internal static class PcEffectSelectedPrivateRngChecks
{
    internal static object Run(string modulePath)
    {
        var checks = 0;
        void Check(bool value, string reason)
        {
            checks++;
            if (!value) throw new InvalidDataException(reason);
        }
        var module = PcNativeBattleGraphics.Load(File.ReadAllBytes(modulePath));
        var player = new EffectSelectedSkillRecord(0, -1, BattleRecordSnapshot.FromRecord(new BattleRecord
        {
            CardId = 59, SlotFlags = 0xC0, Level = 48, CurrentHp = 730, MaxHp = 800,
            CurrentKi = 185, MaxKi = 189, BaseBattlePower = 4999999, Control = 0x80,
            FavoriteCardStyle = 6
        }));
        var enemy = new EffectSelectedSkillRecord(0, 0, BattleRecordSnapshot.FromRecord(new BattleRecord
        {
            CardId = 56, SlotFlags = 0xC0, Level = 48, CurrentHp = 1573, MaxHp = 2000,
            CurrentKi = 472, MaxKi = 500, BaseBattlePower = 6000000, Control = 0x80,
            ActionId = 49, FavoriteCardStyle = 3
        }));
        var environment = new EffectOrdinarySkillEnvironment(24, 1, 86, 0, 0, false, 22746, 750, false);
        var captured = new EffectSelectedSkillResult(new BattleResultState(0, 2, 3), 1, 47, 0, 0x40, 1);
        var cases = new List<object>();
        foreach (var (attack, defense) in new (ushort?, ushort?)[]
            { (null, null), (0xBEEF, null), (null, 0x1234), (0xBEEF, 0x1234), (0, 0), (65535, 65535) })
        {
            var result = captured with { AttackSeed = attack, DefenseSeed = defense };
            var input = new EffectOrdinarySkillInput([player], [enemy], 0, 0, true, 49, 0x50, result, environment);
            var initialized = EffectOrdinarySkillInitializer.Initialize(module.Data, input);
            Check(initialized.Memory.ReadWord(0x2F) == (attack ?? 47), "Private attack word was truncated, overwritten or advanced during setup.");
            Check(initialized.Memory.ReadWord(0x31) == (defense ?? 0), "Private defense word was truncated, overwritten or advanced during setup.");
            Check(initialized.Memory.ReadWord(0x4F) == 22746 && initialized.Memory.ReadWord(0x51) == 750,
                "Seeding private visual RNG advanced presentation clocks.");
            Check(input.Result.Latch == 47 && captured.AttackSeed is null && captured.DefenseSeed is null,
                "Private RNG seeding changed captured latch or legacy defaults.");
            cases.Add(new { AttackSeed = attack, DefenseSeed = defense,
                InitializedAttackWord = initialized.Memory.ReadWord(0x2F), InitializedDefenseWord = initialized.Memory.ReadWord(0x31) });
        }
        return new { Passed = true, Checks = checks, Cases = cases,
            LegacyNullDefaultsPreserved = true, LatchEqualityRequired = false,
            PrivateSeedsAssignedWithoutAdvance = true, GameplayRngServicePresent = false,
            SyntheticTypedInitializerFixture = true, GameplayCommands = 0 };
    }
}
