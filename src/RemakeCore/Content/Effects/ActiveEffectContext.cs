namespace DbzLotss.RemakeCore.Content.Effects;

public static class ActiveEffectContext
{
    public const int RoshiSpecialContextId = 0x05;
    public const int CompletionClearContextId = 0x13;
    public const int CompletionSelectorValue = 0x20;
    public const int ForcedContextId = 0x1B;
    public const int EntrySelectionAssetSelector = 0x90;

    public static ActiveEffectContextSelection SelectEntry(byte entryId)
    {
        return new ActiveEffectContextSelection(
            entryId,
            mirroredContextId: entryId,
            clear0724: true,
            clear0733: true,
            assetSelector: EntrySelectionAssetSelector);
    }

    public static int ForceContext()
    {
        return ForcedContextId;
    }

    public static ActiveEffectContextCompletion CompleteIfContext13(int contextId)
    {
        return contextId == CompletionClearContextId
            ? new ActiveEffectContextCompletion(true, 0, CompletionSelectorValue)
            : new ActiveEffectContextCompletion(false, contextId, null);
    }

    public static bool IsSpecialEligibleGroup(int contextId)
    {
        return contextId is 0x16 or 0x17 or 0x18 or 0x1A ||
            contextId is >= 0x21 and <= 0x27;
    }

    public static bool IsRoshiSpecialCase(int contextId)
    {
        return contextId == RoshiSpecialContextId;
    }

    public static bool ShouldSetRoshiContextFlag(int contextId)
    {
        return !IsRoshiSpecialCase(contextId);
    }
}

public sealed class ActiveEffectContextSelection
{
    public ActiveEffectContextSelection(
        int contextId,
        int mirroredContextId,
        bool clear0724,
        bool clear0733,
        int assetSelector)
    {
        ContextId = contextId;
        MirroredContextId = mirroredContextId;
        Clear0724 = clear0724;
        Clear0733 = clear0733;
        AssetSelector = assetSelector;
    }

    public int ContextId { get; }

    public int MirroredContextId { get; }

    public bool Clear0724 { get; }

    public bool Clear0733 { get; }

    public int AssetSelector { get; }
}

public sealed class ActiveEffectContextCompletion
{
    public ActiveEffectContextCompletion(bool completed, int contextId, int? selectorValue)
    {
        Completed = completed;
        ContextId = contextId;
        SelectorValue = selectorValue;
    }

    public bool Completed { get; }

    public int ContextId { get; }

    public int? SelectorValue { get; }
}
