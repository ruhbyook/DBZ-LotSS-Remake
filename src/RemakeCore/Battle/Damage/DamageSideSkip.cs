namespace DbzLotss.RemakeCore.Battle.Damage;

public static class DamageSideSkip
{
    public const int ControlLatchBit = 0x04;
    public const int ArmedBit = 0x80;

    public static DamageSkipMask DecodeMask(int raw1700)
    {
        return (DamageSkipMask)(raw1700 & 0x03);
    }

    public static bool IsArmed(int raw1700)
    {
        return (raw1700 & ArmedBit) != 0;
    }

    public static bool IsControlLatchSet(int raw1700)
    {
        return (raw1700 & ControlLatchBit) != 0;
    }

    public static bool IsProtected(DamageExchangeSlot targetSlot, int raw1700)
    {
        return IsProtected(targetSlot, DecodeMask(raw1700));
    }

    public static bool IsProtected(DamageExchangeSlot targetSlot, DamageSkipMask mask)
    {
        return targetSlot switch
        {
            DamageExchangeSlot.Slot1400 => (mask & DamageSkipMask.Slot1400) != 0,
            DamageExchangeSlot.Slot1440 => (mask & DamageSkipMask.Slot1440) != 0,
            _ => false
        };
    }

    public static int ResetRawValue()
    {
        return 0;
    }
}
