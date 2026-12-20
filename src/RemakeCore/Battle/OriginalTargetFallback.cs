namespace DbzLotss.RemakeCore.Battle;

/// <summary>Forward/wrapping target validation at $85:ADF4 and $85:AE5A.</summary>
public static class OriginalTargetFallback
{
    public static int? Find(IReadOnlyList<BattleRecord> targets, BattleSide targetSide, int preferredIndex)
    {
        ArgumentNullException.ThrowIfNull(targets);
        var capacity = targetSide switch
        {
            BattleSide.Player => 9,
            BattleSide.Opponent => 5,
            _ => throw new ArgumentOutOfRangeException(nameof(targetSide))
        };
        if (targets.Count > capacity || (uint)preferredIndex >= capacity)
            throw new ArgumentOutOfRangeException(nameof(preferredIndex), "Outside original battle slots.");
        for (var scanned = 0; scanned < capacity; scanned++)
        {
            var index = (preferredIndex + scanned) % capacity;
            if (index >= targets.Count) continue;
            var record = targets[index];
            if (BattleRecordFlags.HasPresent(record.SlotFlags) &&
                (targetSide == BattleSide.Opponent || record.ControlIsNegative)) return index;
        }
        // The original loops forever on an invalid empty roster. The host must handle battle end.
        return null;
    }
}
