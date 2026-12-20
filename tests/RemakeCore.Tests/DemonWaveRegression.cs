using DbzLotss.RemakeCore.Battle.Damage;

internal static class DemonWaveRegression
{
    public static void StagedResult()
    {
        for (var high = 0; high < 256; high++)
        for (var staged = 0; staged < 256; staged++)
        {
            var input = new BattleResultState(0, 0, high << 16 | 0x1234, 0x9A);
            var actual = DemonWavePrepass.Apply(input, (byte)staged);
            Equal(staged == 2 ? 3 : 0, actual.HitCount);
            Equal(staged == 2 ? 3 : 0, actual.Rank);
            Equal(high << 16 | (staged == 2 ? 0xFFFF : 0x1234), actual.Damage24);
            Equal(0x9A, actual.Companion);
            Equal(high << 16 | 0x1234, input.Damage24);
            if (staged != 2 && !ReferenceEquals(input, actual))
                throw new Exception("Inactive staged prepass replaced the result.");
        }
    }

    private static void Equal(int expected, int actual)
    {
        if (expected != actual) throw new Exception($"Expected {expected}, actual {actual}.");
    }
}
