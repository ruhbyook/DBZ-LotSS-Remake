namespace DbzLotss.RemakeCore.Battle.Damage;

public static class KoSideMarker
{
    public const byte None = 0x00;
    public const byte Idle = 0x80;
    public const byte SpecialFirstSide = 0x81;
    public const byte SlotFlag20 = 0x82;
    public const byte Defeated = 0x83;

    public static KoSideMarkerState Reset()
    {
        return new KoSideMarkerState(None, None);
    }

    public static KoSideMarkerState MarkDefeated(DamageExchangeSlot targetSlot)
    {
        return targetSlot == DamageExchangeSlot.Slot1400
            ? new KoSideMarkerState(Defeated, None)
            : new KoSideMarkerState(None, Defeated);
    }

    public static byte ComputeSingleSlotMarker(byte slotFlags)
    {
        if ((slotFlags & 0x24) == 0x24)
        {
            return Defeated;
        }

        return (slotFlags & 0x20) != 0 ? SlotFlag20 : Idle;
    }

    public static byte ConsumeForRefresh(byte marker)
    {
        return marker == Idle ? None : marker;
    }
}
