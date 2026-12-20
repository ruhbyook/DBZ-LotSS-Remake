namespace DbzLotss.RemakeCore.Battle;

public static class TurnControl
{
    public const byte TerminalMask = 0x70;
    public const byte PreserveOutsideTerminalMask = 0x8F;
    public const byte HighNibbleMask = 0xF0;
    public const byte LowSetupMask = 0x07;
    public const byte OptionalSetupBit = 0x08;
    public const byte StagedTransferMarker = 0xF0;
    public const byte StatusStopVisualId = 0x55;

    public static byte AddSaturating70(byte currentControl, byte delta)
    {
        var currentSubfield = currentControl & TerminalMask;
        var requested = currentSubfield + delta;
        var clamped = requested > TerminalMask ? TerminalMask : requested;
        return (byte)((currentControl & PreserveOutsideTerminalMask) | clamped);
    }

    public static bool IsTerminal70(byte control)
    {
        return (control & TerminalMask) == TerminalMask;
    }

    public static byte MarkTerminal70(byte control)
    {
        return (byte)(control | TerminalMask);
    }

    public static byte RefreshActionSetupBits(byte currentControl, byte optionalSetupBits = 0)
    {
        return (byte)((currentControl & HighNibbleMask) | LowSetupMask | (optionalSetupBits & OptionalSetupBit));
    }

    public static bool IsHighMarker(byte control)
    {
        return (control & 0x80) != 0;
    }

    public static bool IsStagedTransferMarker(byte control)
    {
        return control == StagedTransferMarker;
    }

    public static byte MarkStagedTransferDestination()
    {
        return StagedTransferMarker;
    }

    public static byte ClearStagedTransferSource()
    {
        return 0;
    }

    public static StatusTurnResult ConsumeStatusTurn(BattleRecord activeSlot)
    {
        ArgumentNullException.ThrowIfNull(activeSlot);

        var previous = activeSlot.StatusCounter;
        if ((previous & 0x80) == 0)
        {
            return new StatusTurnResult(false, null, previous, previous);
        }

        var decremented = unchecked((byte)(previous - 1));
        if ((decremented & 0x80) != 0)
        {
            activeSlot.StatusCounter = decremented;
        }

        return new StatusTurnResult(true, StatusStopVisualId, previous, activeSlot.StatusCounter);
    }
}
