namespace DbzLotss.RemakeCore.Battle;

public static class StatusCounterMechanics
{
    public static byte ResolveSharedAmount(long sourceEffectiveBp, long targetEffectiveBp, byte randomLatch)
    {
        // $85:B740 subtracts target BP from source BP. BCS at $85:A967 selects the first table.
        return (randomLatch & 3) switch
        {
            0 => 1,
            1 when sourceEffectiveBp >= targetEffectiveBp => 2,
            _ => 0
        };
    }

    public static void Apply(BattleRecord target, byte statusBit, byte amount)
    {
        ArgumentNullException.ThrowIfNull(target);
        if (statusBit == 0) throw new ArgumentOutOfRangeException(nameof(statusBit));
        if (amount > 0x7F) throw new ArgumentOutOfRangeException(nameof(amount));
        target.StatusCounter = (byte)((target.OriginalStatusGate & statusBit) != 0
            ? Math.Min(0xFF, (target.StatusCounter | 0x80) + amount)
            : amount | 0x80);
        target.OriginalStatusGate = statusBit;
    }
}
