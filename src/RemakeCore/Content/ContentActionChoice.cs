namespace DbzLotss.RemakeCore.Content;

public sealed class ContentActionChoice
{
    public ContentActionChoice(
        int index,
        byte runtimeActionId,
        string actionRef,
        string type,
        string target,
        int kiCost,
        bool isAffordable,
        byte metadata,
        byte scale)
    {
        Index = index;
        RuntimeActionId = runtimeActionId;
        ActionRef = actionRef;
        Type = type;
        Target = target;
        KiCost = kiCost;
        IsAffordable = isAffordable;
        Metadata = metadata;
        Scale = scale;
    }

    public int Index { get; }

    public byte RuntimeActionId { get; }

    public string ActionRef { get; }

    public string Type { get; }

    public string Target { get; }

    public int KiCost { get; }

    public bool IsAffordable { get; }

    public byte Metadata { get; }

    public byte Scale { get; }
}
