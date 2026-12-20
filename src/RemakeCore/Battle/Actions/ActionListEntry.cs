namespace DbzLotss.RemakeCore.Battle.Actions;

public sealed class ActionListEntry
{
    public ActionListEntry(
        byte selectorKey,
        byte actionId,
        int kiCost = 0,
        byte metadata = 0,
        byte scale = 0,
        bool isValid = true)
    {
        SelectorKey = selectorKey;
        ActionId = actionId;
        KiCost = kiCost;
        Metadata = metadata;
        Scale = scale;
        IsValid = isValid;
    }

    public byte SelectorKey { get; }

    public byte ActionId { get; }

    public int KiCost { get; }

    public byte Metadata { get; }

    public byte Scale { get; }

    public bool IsValid { get; }
}
