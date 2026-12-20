using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Random;

internal static class AutomaticTargetRegression
{
    private static readonly byte[] Attributes = Enumerable.Range(0, 128).Select(index => index == 16 ? (byte)0x89 : (byte)index).ToArray();
    private static readonly byte[] Weights = [32, 32, 32, 32, 32, 32, 32, 32, 19, 32, 32, 32, 32, 32, 32, 32];

    public static void PoliciesAndRng()
    {
        var actor = new BattleRecord();
        BattleRecord[] targets = [Target(3, 255, 10), Target(4, 512, 20)];
        var random = new OriginalRandomState(0, 123);
        var selected = Choose(0x54);
        Equal(4, selected.Policy); Equal(0, selected.PreferredIndex); Equal(17, random.Attack);
        random = new(10, 123);
        selected = Choose(0x54);
        Equal(5, selected.Policy); Equal(1, selected.PreferredIndex); Equal(67, random.Attack);
        random = new(0, 123);
        Equal(1, Choose(0x77).PreferredIndex);
        random = new(0, 123);
        Equal(0, Choose(0x88).PreferredIndex);
        random = new(1, 123);
        selected = Choose(0x11);
        Equal(1, selected.PreferredIndex); Equal(2, selected.RandomAdvances); Equal(127, random.Attack);
        random = new(1, 123);
        Equal(1, Choose(0x22).PreferredIndex);
        Equal(123, random.Defense);
        foreach (byte policy in new byte[] { 0, 3, 6 })
        {
            random = new(1, 123);
            Equal(1, Choose((byte)(policy * 17)).PreferredIndex);
            Equal(127, random.Attack);
        }
        OriginalAutomaticTargetResult Choose(byte policy) => OriginalAutomaticTarget.Select(policy,
            BattleSide.Opponent, actor, targets, Weights, Attributes, random);
    }

    public static void ClassAndBodySwitch()
    {
        var actor = new BattleRecord { ActionId = 0x2E, BaseBattlePower = 30, CardAttack = 5, Mode = 5 };
        BattleRecord[] targets = [Target(9, 100, 10), Target(16, 100, 20)];
        var random = new OriginalRandomState(0, 0);
        var result = Choose(0xAA);
        Equal(0, result.PreferredIndex); Equal(2, result.RandomAdvances);
        targets[0].SlotFlags = 0;
        random = new(0, 0);
        result = Choose(0xAA);
        Equal(1, result.PreferredIndex); Equal(1, result.RandomAdvances);
        targets[0].SlotFlags = 0x40;
        random = new(0, 0);
        result = Choose(0xBB);
        Equal(3, result.ActionOverride!.Value); Equal(2, result.RandomAdvances);
        actor.BaseBattlePower = 15;
        random = new(0, 0);
        result = Choose(0xBB);
        Equal(1, result.PreferredIndex); Equal(1, result.RandomAdvances);
        if (result.ActionOverride is not null) throw new Exception("Body Switch was replaced despite a stronger target.");
        actor.CardAttack = 9;
        random = new(0, 0);
        result = Choose(0xBB);
        Equal(0, result.PreferredIndex); Equal(1, result.RandomAdvances);
        actor.ActionId = 0;
        random = new(0, 0);
        Equal(2, Choose(0xBB).RandomAdvances);
        OriginalAutomaticTargetResult Choose(byte policy) => OriginalAutomaticTarget.Select(policy,
            BattleSide.Opponent, actor, targets, Weights, Attributes, random);
    }

    public static void FailureDoesNotConsumeRandom()
    {
        var random = new OriginalRandomState(0, 123);
        try
        {
            OriginalAutomaticTarget.Select(0x22, BattleSide.Player, new(), [Target(0, 100, 10)], [], Attributes, random);
            throw new Exception("Invalid weight table accepted.");
        }
        catch (InvalidDataException) { }
        if (random.Snapshot() != new OriginalRandomSnapshot(0, 123)) throw new Exception("Failed policy consumed random state.");
    }

    private static BattleRecord Target(byte card, int hp, long bp) =>
        new() { SlotFlags = 0x40, Control = 0xF0, CardId = card, CurrentHp = hp, BaseBattlePower = bp };
    private static void Equal(int expected, int actual)
    {
        if (expected != actual) throw new Exception($"Expected {expected}, actual {actual}.");
    }
}
