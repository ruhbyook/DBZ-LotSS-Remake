using DbzLotss.RemakeCore.Battle.Damage;

internal static class AttackScaleSetupRegression
{
    public static void BucketsAndGates()
    {
        byte[] expected = [1, 1, 1, 2, 2, 2, 2, 2, 2, 3, 3, 3, 3, 4, 4, 4];
        for (var action = 0; action < 256; action++)
        for (var latch = 0; latch < 256; latch++)
        {
            var grouped = action is 3 or 7 or 15 or 55;
            var actual = AttackScaleSetup.Evaluate(action, false, 0, (byte)latch, 0xC1);
            Equal(grouped ? expected[latch & 15] : 0, actual.Modifier);
            Equal(grouped ? 0xC3 : 0xC1, actual.FlowFlags);
            var staged = AttackScaleSetup.Evaluate(action, false, 2, (byte)latch, 0);
            Equal(grouped ? 4 : 0, staged.Modifier);
            var flagged = AttackScaleSetup.Evaluate(action, true, 2, (byte)latch, 0);
            Equal(grouped ? 1 : 0, flagged.Modifier);
        }
    }

    private static void Equal(int expected, int actual)
    {
        if (expected != actual) throw new Exception($"Expected {expected}, actual {actual}.");
    }
}
