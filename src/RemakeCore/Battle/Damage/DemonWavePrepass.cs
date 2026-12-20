namespace DbzLotss.RemakeCore.Battle.Damage;

/// <summary>The effect-$28 branch at $05:A394, before action-property corrections.</summary>
public static class DemonWavePrepass
{
    public static BattleResultState Apply(BattleResultState result, byte stagedMode)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (stagedMode != 2) return result;
        // The original writes a 16-bit $FFFF, leaving the third damage byte untouched.
        return new(3, 3, (result.Damage24 & 0xFF0000) | 0xFFFF, result.Companion);
    }
}
