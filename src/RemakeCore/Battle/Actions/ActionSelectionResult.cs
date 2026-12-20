namespace DbzLotss.RemakeCore.Battle.Actions;

public sealed class ActionSelectionResult
{
    public ActionSelectionResult(
        byte actionId,
        int selectedIndex,
        int trials,
        bool usedFallback,
        byte metadata,
        byte scale)
    {
        ActionId = actionId;
        SelectedIndex = selectedIndex;
        Trials = trials;
        UsedFallback = usedFallback;
        Metadata = metadata;
        Scale = scale;
    }

    public byte ActionId { get; }

    public int SelectedIndex { get; }

    public int Trials { get; }

    public bool UsedFallback { get; }

    public byte Metadata { get; }

    public byte Scale { get; }
}
