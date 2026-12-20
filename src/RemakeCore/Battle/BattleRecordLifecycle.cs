namespace DbzLotss.RemakeCore.Battle;

public static class BattleRecordLifecycle
{
    private const byte KaiokenCardState = 0x3A;
    private const byte RestoredKaiokenCardState = 0x39;
    private const byte CleanupCardState = 0x4A;

    public static void ResetPlayerLongRecord(BattleRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);

        record.SlotFlags = BattleRecordFlags.ClearResetTransientBits(record.SlotFlags);
        ResetActionAndStatus(record);

        if (record.CardId == KaiokenCardState)
        {
            record.CardId = RestoredKaiokenCardState;
        }

        if (record.CardId == CleanupCardState)
        {
            record.SlotFlags = 0;
        }
    }

    public static void ResetOpponentLongRecord(BattleRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);

        ResetActionAndStatus(record);
    }

    public static void CopyIn(BattleRecord sourceLongRecord, BattleRecord exchangeSlot)
    {
        ArgumentNullException.ThrowIfNull(sourceLongRecord);
        ArgumentNullException.ThrowIfNull(exchangeSlot);

        BattleRecordSnapshot.FromRecord(sourceLongRecord).ApplyTo(exchangeSlot);
    }

    public static void CopyBackPreservingActionId(BattleRecord exchangeSlot, BattleRecord destinationLongRecord)
    {
        ArgumentNullException.ThrowIfNull(exchangeSlot);
        ArgumentNullException.ThrowIfNull(destinationLongRecord);

        var actionId = destinationLongRecord.ActionId;
        BattleRecordSnapshot.FromRecord(exchangeSlot).ApplyTo(destinationLongRecord);
        destinationLongRecord.ActionId = actionId;
    }

    private static void ResetActionAndStatus(BattleRecord record)
    {
        record.StatusCounter = 0;
        record.ActionId = 0;
        record.ActionCursor = 0;
    }
}
