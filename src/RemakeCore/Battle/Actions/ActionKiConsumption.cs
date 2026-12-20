namespace DbzLotss.RemakeCore.Battle.Actions;

/// <summary>The numeric KI debit at $85:9D0A..9D48, after the action resolves.</summary>
public static class ActionKiConsumption
{
    public static ActionKiConsumptionResult Apply(BattleRecord actor, ushort resolvedCost)
    {
        ArgumentNullException.ThrowIfNull(actor);
        if (actor.CurrentKi is < 0 or > ushort.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(actor), "Original KI is an unsigned 16-bit value.");
        var previous = actor.CurrentKi;
        actor.CurrentKi = Math.Max(0, previous - resolvedCost);
        // Caller owns the flow gate, cost lookup, surcharges, and exhausted-form restoration.
        return new(previous, actor.CurrentKi, resolvedCost);
    }
}

public sealed record ActionKiConsumptionResult(int PreviousKi, int CurrentKi, ushort Cost)
{
    public bool Exhausted => CurrentKi == 0;
}
