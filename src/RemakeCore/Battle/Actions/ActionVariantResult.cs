namespace DbzLotss.RemakeCore.Battle.Actions;

public sealed class ActionVariantResult
{
    public ActionVariantResult(byte actionId, byte selectorKey, int sideDataIndexDelta)
    {
        ActionId = actionId;
        SelectorKey = selectorKey;
        SideDataIndexDelta = sideDataIndexDelta;
    }

    public byte ActionId { get; }

    public byte SelectorKey { get; }

    public int SideDataIndexDelta { get; }
}
