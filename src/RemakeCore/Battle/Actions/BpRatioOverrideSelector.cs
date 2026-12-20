using DbzLotss.RemakeCore.Random;

namespace DbzLotss.RemakeCore.Battle.Actions;

public static class BpRatioOverrideSelector
{
    public const byte SideBitSetEffectId = 0x13;
    public const byte SideBitClearEffectId = 0x14;

    public static bool CanSelectOrdinaryNonzero(BattleRecord active, BattleRecord opposing, byte rngByte)
    {
        ArgumentNullException.ThrowIfNull(active);
        ArgumentNullException.ThrowIfNull(opposing);

        if (active.EffectiveBattlePower <= 0 || opposing.EffectiveBattlePower <= 0)
        {
            return false;
        }

        return active.EffectiveBattlePower >= opposing.EffectiveBattlePower * 2 &&
               (rngByte & 0x03) == 0;
    }

    public static byte SelectEffectForSideBit(int sideState17D2)
    {
        return (sideState17D2 & 0x01) != 0 ? SideBitSetEffectId : SideBitClearEffectId;
    }

    public static byte? TrySelectOrdinaryNonzero(
        BattleRecord active,
        BattleRecord opposing,
        IRandomSource random,
        int sideState17D2)
    {
        ArgumentNullException.ThrowIfNull(random);

        return CanSelectOrdinaryNonzero(active, opposing, random.NextByte())
            ? SelectEffectForSideBit(sideState17D2)
            : null;
    }
}
