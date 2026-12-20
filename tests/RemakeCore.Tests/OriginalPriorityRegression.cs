using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Random;
using DbzLotss.RemakeCore.Battle.Events;

internal static class OriginalPriorityRegression
{
    public static void CombinedScan()
    {
        var goku = Record(5, 4, 2);
        var piccolo = Record(4, 8, 20);
        var enemy = Record(6, 1, 0);
        var rng = new OriginalRandomState(0, 123);
        var result = OriginalTurnPriority.Select([goku, piccolo], [enemy], rng);
        Equal(new(BattleSide.Opponent, 0), result.Actor);
        if (result.PlayerCandidates != 2 || result.AcceptedCandidates != 2 || result.AcceptedOpponents != 1)
            throw new Exception("Combined counts differ.");
        enemy.CardAttack = 3;
        Equal(new(BattleSide.Player, 0), OriginalTurnPriority.Select([goku, piccolo], [enemy], rng).Actor);
        if (rng.Attack != 0 || rng.Defense != 123) throw new Exception("Non-ties advanced RNG.");
        goku.SlotFlags = 0x40;
        Equal(new(BattleSide.Player, 0), OriginalTurnPriority.Select([goku], [enemy], rng).Actor);
        goku.Control = 0xF8;
        Equal(new(BattleSide.Opponent, 0), OriginalTurnPriority.Select([goku], [enemy], rng).Actor);
        goku.Control = 0;
        Equal(null, OriginalTurnPriority.Select([goku], [enemy], rng).Actor);
        goku.Control = 0x80;
        enemy.CardAttack = 8;
        enemy.Control = 0x70;
        Equal(new(BattleSide.Player, 0), OriginalTurnPriority.Select([goku], [enemy], rng).Actor);
    }

    public static void ExactTies()
    {
        var record = Record(5, 4, 2);
        var rng = new OriginalRandomState(0, 123);
        Equal(new(BattleSide.Player, 0), OriginalTurnPriority.Select([record, record], [], rng).Actor);
        if (rng.Attack != 17) throw new Exception("Tie did not advance the attack stream exactly once.");
        rng = new(10, 123);
        var result = OriginalTurnPriority.Select([record], [record], rng);
        Equal(new(BattleSide.Opponent, 0), result.Actor);
        if (rng.Attack != 67 || rng.Defense != 123 || result.RandomTieBreaks != 1)
            throw new Exception("Cross-side tie has incorrect RNG behavior.");
        rng = new(0, 123);
        Equal(null, OriginalTurnPriority.Select([Record(0, 0, 0)], [], rng).Actor);
    }

    private static BattleRecord Record(byte attack, byte defense, byte rage) => new()
    {
        SlotFlags = 0xC0, Control = 0x80, CardAttack = attack, CardDefense = defense, PriorityValue = rage
    };

    private static void Equal(BattleActorRef? expected, BattleActorRef? actual)
    {
        if (expected != actual) throw new Exception($"Expected {expected}, actual {actual}.");
    }
}
