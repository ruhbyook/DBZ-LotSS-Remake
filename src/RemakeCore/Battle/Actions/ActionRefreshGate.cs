namespace DbzLotss.RemakeCore.Battle.Actions;

public static class ActionRefreshGate
{
    public const byte ClearedValue = 0x00;
    public const byte ActiveValue = 0x80;
    public const byte RequiredPlayerSkillMode = 0x05;
    public const byte MissingSelectorMessageId = 0x17;

    public static byte Clear()
    {
        return ClearedValue;
    }

    public static bool IsSignedActive(byte gate)
    {
        return (gate & 0x80) != 0;
    }

    public static bool IsNonZero(byte gate)
    {
        return gate != 0;
    }

    public static ActionRefreshGateResumeResult EvaluateResumePath(byte dp47, byte localSelector)
    {
        if (!IsSignedActive(dp47))
        {
            return new ActionRefreshGateResumeResult(false, ClearedValue, localSelector, null);
        }

        if (localSelector == 0)
        {
            return new ActionRefreshGateResumeResult(false, ClearedValue, localSelector, MissingSelectorMessageId);
        }

        return new ActionRefreshGateResumeResult(true, ActiveValue, 0, null);
    }

    public static bool ShouldRefreshPlayerSkillAction(byte gate, BattleRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);
        return IsSignedActive(gate) && record.Mode == RequiredPlayerSkillMode;
    }

    public static ActionRefreshGateRefreshResult TryRefreshPlayerSkillAction(
        byte gate,
        BattleRecord record,
        ActionSelectionCatalog catalog,
        IActionResolver? resolver = null)
    {
        ArgumentNullException.ThrowIfNull(record);
        ArgumentNullException.ThrowIfNull(catalog);

        if (!ShouldRefreshPlayerSkillAction(gate, record))
        {
            return new ActionRefreshGateRefreshResult(false, null);
        }

        var selection = ActionSelector.SelectAutomaticAction(
            BattleSide.Player,
            record,
            catalog,
            resolver);
        return new ActionRefreshGateRefreshResult(true, selection);
    }
}

public sealed class ActionRefreshGateResumeResult
{
    public ActionRefreshGateResumeResult(bool activated, byte gateValue, byte localSelector, byte? queuedMessageId)
    {
        Activated = activated;
        GateValue = gateValue;
        LocalSelector = localSelector;
        QueuedMessageId = queuedMessageId;
    }

    public bool Activated { get; }

    public byte GateValue { get; }

    public byte LocalSelector { get; }

    public byte? QueuedMessageId { get; }
}

public sealed class ActionRefreshGateRefreshResult
{
    public ActionRefreshGateRefreshResult(bool refreshed, ActionSelectionResult? selection)
    {
        Refreshed = refreshed;
        Selection = selection;
    }

    public bool Refreshed { get; }

    public ActionSelectionResult? Selection { get; }
}
