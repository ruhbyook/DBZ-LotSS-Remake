namespace DbzLotss.RemakeCore.Battle;

public static class BattleRecordFlags
{
    public const byte Present = 0x40;
    public const byte HighMarker = 0x80;
    public const byte Transient08 = 0x08;
    public const byte TransientActionSetup = 0x10;
    public const byte Transient20 = 0x20;
    public const byte ResetPreserveMask = 0xC7;
    public const byte HighFlagsMask = 0xC0;
    public const byte CopyExcludedActor54 = 0x54;
    public const byte CopyExcludedActor61 = 0x61;

    public static bool HasPresent(byte flags)
    {
        return (flags & Present) != 0;
    }

    public static bool HasHighMarker(byte flags)
    {
        return (flags & HighMarker) != 0;
    }

    public static bool HasPlayerPriorityPresence(byte flags)
    {
        return (flags & HighFlagsMask) == HighFlagsMask;
    }

    public static byte ClearResetTransientBits(byte flags)
    {
        return (byte)(flags & ResetPreserveMask);
    }

    public static byte ClearActionSetupTransientBit(byte flags)
    {
        return (byte)(flags & ~TransientActionSetup);
    }

    public static byte KeepHighFlagsOnly(byte flags)
    {
        return (byte)(flags & HighFlagsMask);
    }

    public static byte MarkStagedPresent(byte flags)
    {
        return (byte)(flags | HighFlagsMask);
    }

    public static byte ClearPresent(byte flags)
    {
        return (byte)(flags & ~Present);
    }

    public static void RemoveRecord(BattleRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);

        record.SlotFlags = ClearPresent(record.SlotFlags);
        record.CurrentHp = 0;
    }

    public static bool IsLivingPresent(BattleRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);

        return HasPresent(record.SlotFlags) && record.CurrentHp > 0;
    }

    public static bool IsCopySourceEligible(BattleRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);

        return HasPresent(record.SlotFlags) &&
            record.CardId is not CopyExcludedActor54 and not CopyExcludedActor61;
    }

    public static BattleRecord? SelectStrongestCopySource(IEnumerable<BattleRecord> records)
    {
        ArgumentNullException.ThrowIfNull(records);

        BattleRecord? selected = null;
        foreach (var record in records)
        {
            // The scan at 85:D330 skips only a strictly smaller HP value. An equal
            // value replaces the selection with this later physical record.
            if (IsCopySourceEligible(record) && (selected is null || record.CurrentHp >= selected.CurrentHp))
                selected = record;
        }
        return selected;
    }
}
