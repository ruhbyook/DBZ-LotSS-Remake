namespace DbzLotss.RemakeCore.Battle.Damage;

public static class ActionPropertyFlagConsumer
{
    public const byte ForceHitCountBit = 0x04;
    public const byte PreserveZeroRankBit = 0x20;

    public static ActionPropertyFlagResult Apply(byte propertyFlags, int hitCount, int rank)
    {
        var adjustedHitCount = Math.Max(0, hitCount);
        var adjustedRank = Math.Max(0, rank);
        var forcedHitCount = false;
        var forcedRankFloor = false;

        if ((propertyFlags & ForceHitCountBit) != 0)
        {
            adjustedHitCount = 1;
            forcedHitCount = true;
        }

        if (adjustedRank == 0 && (propertyFlags & PreserveZeroRankBit) == 0)
        {
            adjustedRank = 1;
            forcedRankFloor = true;
        }

        return new ActionPropertyFlagResult(
            adjustedHitCount,
            adjustedRank,
            forcedHitCount,
            forcedRankFloor);
    }
}
