using DbzLotss.RemakeCore.Battle;

internal static class TargetFallbackRegression
{
    public static void SlotsAndParticipation()
    {
        var targets = Enumerable.Range(0, 9).Select(_ => new BattleRecord()).ToArray();
        targets[1].SlotFlags = 0x40;
        targets[1].Control = 0xF0;
        targets[4].SlotFlags = 0x40;
        targets[4].Control = 0x80;
        targets[7].SlotFlags = 0xC0;
        targets[7].Control = 0x70;
        Equal(4, OriginalTargetFallback.Find(targets, BattleSide.Player, 2));
        Equal(1, OriginalTargetFallback.Find(targets, BattleSide.Player, 5));
        Equal(1, OriginalTargetFallback.Find(targets, BattleSide.Player, 1));
        Equal(1, OriginalTargetFallback.Find(targets[..5], BattleSide.Opponent, 0));
        Equal(4, OriginalTargetFallback.Find(targets[..5], BattleSide.Opponent, 2));
        targets[1].Control = 0;
        Equal(4, OriginalTargetFallback.Find(targets, BattleSide.Player, 0));
        Equal(1, OriginalTargetFallback.Find(targets[..5], BattleSide.Opponent, 0));
        targets[1].SlotFlags = targets[4].SlotFlags = 0;
        Equal(null, OriginalTargetFallback.Find(targets, BattleSide.Player, 0));
        Equal(null, OriginalTargetFallback.Find(targets[..5], BattleSide.Opponent, 4));
        // These assembly gates use presence/control, not HP or the combined $C0 mask.
        targets[4].SlotFlags = 0x40;
        targets[4].CurrentHp = 0;
        Equal(4, OriginalTargetFallback.Find(targets[..5], BattleSide.Opponent, 0));
    }

    private static void Equal(int? expected, int? actual)
    {
        if (expected != actual) throw new Exception($"Expected target {expected}, actual {actual}.");
    }
}
