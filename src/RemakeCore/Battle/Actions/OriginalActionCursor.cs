namespace DbzLotss.RemakeCore.Battle.Actions;

public readonly record struct OriginalCursorResult(int ListIndex, byte NextCursor, int Attempts, bool FellBack);

/// <summary>$83:8E7B/$8EC8 with the six-slot profile mapping at $83:8F15.</summary>
public static class OriginalActionCursor
{
    public static OriginalCursorResult Select(byte profile, IReadOnlyList<byte> schedule, byte cursor,
        IReadOnlyList<byte> selectors, IReadOnlyList<byte> rawCosts, int currentKi)
    {
        ArgumentNullException.ThrowIfNull(schedule);
        ArgumentNullException.ThrowIfNull(selectors);
        ArgumentNullException.ThrowIfNull(rawCosts);
        if (schedule.Count != 6 || selectors.Count == 0 || rawCosts.Count != 256)
            throw new ArgumentException("Invalid original selector tables.");
        // The countdown starts at $10 and loops on BPL, including the zero iteration.
        for (var attempt = 1; attempt <= 17; attempt++)
        {
            var index = 0;
            if (profile != 0)
            {
                if (cursor >= 6) cursor = 0;
                if (schedule[cursor] == 0xFF) cursor = 0;
                index = schedule[cursor];
            }
            if (index >= selectors.Count) throw new InvalidDataException("Selector profile references a missing action slot.");
            if (currentKi >= rawCosts[selectors[index]])
                return new(index, unchecked((byte)(cursor + 1)), attempt, false);
            cursor = unchecked((byte)(cursor + 1));
        }
        return new(0, unchecked((byte)(cursor + 1)), 17, true);
    }

    public static bool HasAffordableSkill(IReadOnlyList<byte> selectors, IReadOnlyList<byte> rawCosts, int currentKi)
    {
        ArgumentNullException.ThrowIfNull(selectors);
        ArgumentNullException.ThrowIfNull(rawCosts);
        if (rawCosts.Count != 256) throw new ArgumentException("Raw cost window must cover byte selectors.");
        if (currentKi == 0 || selectors.Count <= 1) return false;
        // The first read at offset 2 is unconditional; the count check follows it.
        for (var index = 1; index < Math.Max(2, selectors.Count - 1); index++)
            if (currentKi >= rawCosts[selectors[index]]) return true;
        return false;
    }
}
