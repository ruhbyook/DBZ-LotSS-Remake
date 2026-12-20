namespace DbzLotss.RemakeCore.Battle.Actions;

public static class ActionSelector
{
    public const int MaxSelectionTrials = 16;

    public static ActionSelectionResult SelectAutomaticAction(
        BattleSide side,
        BattleRecord record,
        ActionSelectionCatalog catalog,
        IActionResolver? resolver = null)
    {
        ArgumentNullException.ThrowIfNull(record);
        ArgumentNullException.ThrowIfNull(catalog);

        resolver ??= IdentityActionResolver.Instance;

        var list = catalog.GetList(record.CardId);
        var cursor = record.ActionCursor;

        for (var trial = 0; trial < MaxSelectionTrials; trial++)
        {
            var selectedIndex = cursor % list.Entries.Count;
            var entry = list.Entries[selectedIndex];
            cursor = (byte)((selectedIndex + 1) % list.Entries.Count);
            record.ActionCursor = cursor;

            if (!entry.IsValid)
            {
                continue;
            }

            var actionId = resolver.ResolveAction(side, record, entry);
            if (actionId == 0xFF)
            {
                continue;
            }

            if (entry.KiCost > record.CurrentKi)
            {
                continue;
            }

            record.ActionId = actionId;
            record.ActionMetadata = entry.Metadata;
            record.ActionScale = entry.Scale;

            return new ActionSelectionResult(
                actionId,
                selectedIndex,
                trial + 1,
                usedFallback: false,
                entry.Metadata,
                entry.Scale);
        }

        record.ActionId = 0;
        record.ActionMetadata = 0;
        record.ActionScale = 0;

        return new ActionSelectionResult(
            actionId: 0,
            selectedIndex: -1,
            trials: MaxSelectionTrials,
            usedFallback: true,
            metadata: 0,
            scale: 0);
    }

    public static void InvalidateSelectedAction(BattleRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);
        record.ActionId = 0;
    }

    public static void ResetActionState(BattleRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);
        record.ActionId = 0;
        record.ActionCursor = 0;
        record.StatusCounter = 0;
    }
}
