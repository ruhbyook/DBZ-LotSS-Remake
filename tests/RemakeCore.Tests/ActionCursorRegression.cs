using DbzLotss.RemakeCore.Battle.Actions;

internal static class ActionCursorRegression
{
    public static void ScheduleAndRetries()
    {
        byte[] schedule = [1, 1, 2, 0xFF, 0xFF, 0xFF];
        byte[] selectors = [0, 5, 0x38, 0xFF];
        var costs = new byte[256];
        costs[5] = 8;
        costs[0x38] = 4;
        Equal(new(1, 1, 1, false), Select(0, 8));
        Equal(new(1, 2, 1, false), Select(1, 8));
        Equal(new(2, 3, 1, false), Select(2, 8));
        Equal(new(1, 1, 1, false), Select(3, 8));
        Equal(new(1, 1, 1, false), Select(255, 8));
        Equal(new(2, 3, 3, false), Select(0, 4));
        Equal(new(0, 3, 17, true), Select(0, 3));
        Equal(new(0, 0, 1, false), OriginalActionCursor.Select(0, schedule, 255, selectors, costs, 0));
        // Cost belongs to encoded $38, not its expanded beam/barrage action.
        costs[2] = costs[3] = 99;
        Equal(new(2, 3, 3, false), Select(0, 4));

        OriginalCursorResult Select(byte cursor, int ki) =>
            OriginalActionCursor.Select(1, schedule, cursor, selectors, costs, ki);
    }

    public static void AffordabilityWindow()
    {
        var costs = new byte[256];
        costs[5] = 8;
        costs[0xFF] = 6;
        if (OriginalActionCursor.HasAffordableSkill([0, 5, 2], costs, 4))
            throw new Exception("Original precheck must exclude physical and the final list slot.");
        if (!OriginalActionCursor.HasAffordableSkill([0, 5, 2], costs, 8))
            throw new Exception("Affordable interior skill rejected.");
        if (OriginalActionCursor.HasAffordableSkill([0, 0, 2], costs, 0))
            throw new Exception("Zero Ki must fail even for zero-cost interior entries.");
        if (!OriginalActionCursor.HasAffordableSkill([0, 0xFF, 2], costs, 6))
            throw new Exception("Raw byte cost window was replaced with concrete skill filtering.");
        if (OriginalActionCursor.HasAffordableSkill([0], costs, 10))
            throw new Exception("Physical-only list offered a skill.");
        if (!OriginalActionCursor.HasAffordableSkill([0, 5], costs, 8))
            throw new Exception("Two-entry list must evaluate its first skill before the count check.");
    }

    private static void Equal(OriginalCursorResult expected, OriginalCursorResult actual)
    {
        if (expected != actual) throw new Exception($"Expected {expected}, actual {actual}.");
    }
}
