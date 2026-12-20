namespace DbzLotss.RemakeCore.Battle.Power;

public static class EnemyBattlePowerSetup
{
    public static int Adjust(int templateBp, byte randomLatchAfterAdvance, IReadOnlyList<ushort> offsets)
    {
        if (templateBp is < 0 or > 0xFFFFFF) throw new ArgumentOutOfRangeException(nameof(templateBp));
        ArgumentNullException.ThrowIfNull(offsets);
        if (offsets.Count != 8) throw new ArgumentException("The original BP offset table has eight words.", nameof(offsets));
        // $86:E969 produces packed decimal. Setup subtracts the packed low byte as a binary word.
        var lastTwoDigits = templateBp % 100;
        var packed = (lastTwoDigits / 10 << 4) | lastTwoDigits % 10;
        var firstSubtract = (templateBp & 0xFFFF) - packed;
        var lowWord = firstSubtract & 0xFFFF;
        var offset = offsets[packed & 7];
        var highByte = templateBp >> 16;
        int result;
        if ((randomLatchAfterAdvance & 1) != 0)
        {
            result = lowWord - offset - (firstSubtract < 0 ? 1 : 0);
            highByte -= result < 0 ? 1 : 0;
        }
        else
        {
            result = lowWord + offset;
            highByte += result > 0xFFFF ? 1 : 0;
        }
        return ((highByte & 0xFF) << 16) | (result & 0xFFFF);
    }
}
