namespace DbzLotss.RemakeCore.Battle.Damage;

public readonly record struct AttackScaleSetupResult(byte Modifier, byte FlowFlags);

/// <summary>The $05:B7AC setup helper reads the current latch without advancing RNG.</summary>
public static class AttackScaleSetup
{
    public static bool AppliesTo(int actionId) => actionId is 0x03 or 0x07 or 0x0F or 0x37;

    public static AttackScaleSetupResult Evaluate(int actionId, bool targetIsFlagged, byte stagedMode,
        byte randomLatch, byte flowFlags)
    {
        if (!AppliesTo(actionId)) return new(0, flowFlags);
        var nextFlags = (byte)(flowFlags | 2);
        if (targetIsFlagged) return new(1, nextFlags);
        if (stagedMode == 2) return new(4, nextFlags);
        var nibble = randomLatch & 15;
        var modifier = nibble switch { < 3 => 1, < 9 => 2, < 13 => 3, _ => 4 };
        return new((byte)modifier, nextFlags);
    }
}
