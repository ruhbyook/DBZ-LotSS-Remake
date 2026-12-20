namespace DbzLotss.RemakeCore.Content.Effects;

public static class EffectVmVideoCommandExecutor
{
    public static EffectVmCommandExecutionResult Execute(ReadOnlySpan<byte> stream, int cursor, EffectVmControlState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        var command = EffectCommandDecoder.Decode(stream, cursor);
        if (command.CommandId == 0x82)
        {
            // 05:CC04 stores the operand in shared1506,then CA8D/DD51
            // consumes two bytes and continues in the same actor update.
            state.ImpactLaneMask1506 = command.OperandBytes[0];
            return EffectVmCommandExecutionResult.Advanced(cursor, cursor + 2, 2);
        }
        if (command.CommandId == 0x2C)
        {
            // 05:DCB2 writes the selected BG display register and continues the stream in this frame.
            var write = state.VideoRegisterWrite ?? throw new NotSupportedException("Video command requires retained register writes.");
            write(0x2106 + command.OperandBytes[0], command.OperandBytes[1]);
            return EffectVmCommandExecutionResult.Advanced(cursor, cursor + 3, 3);
        }
        if (command.CommandId == 0x46)
        {
            // 05:D3C1 calls 05:B11D, selecting the portrait from
            // $14C2 bit zero, then consumes this one-byte command.
            var side = state.PresentationSide14C2 & 1;
            state.EffectSubphaseB6 = side + 3;
            var refresh = state.PortraitRefresh ?? throw new NotSupportedException("Portrait refresh requires the original portrait resources.");
            refresh(side, 0xFE);
            state.ActorCommandTimer2B = 0;
            return EffectVmCommandExecutionResult.Advanced(cursor, cursor + 1, 1, continuesSameTick: false);
        }
        if (command.CommandId == 0x38)
        {
            // 05:D485 loads one operand; A=1 at CA8D advances two bytes, despite older notes saying three.
            state.ImpactPositionVariant14D4 = command.OperandBytes[0];
            return EffectVmCommandExecutionResult.Advanced(cursor, cursor + 2, 2);
        }
        if (command.CommandId == 0x32)
        {
            // 05:DCC2: nonzero flash clears BG tier records and requests the white palette entry.
            state.EffectPhaseB0 = 0x10;
            state.ScreenFlash153D = command.OperandBytes[0];
            if (state.ScreenFlash153D != 0)
            {
                state.LastImpactTier1502 = state.LastImpactTier1503 = state.LastImpactTier1504 = state.LastImpactTier1505 = 0;
                state.BackdropColor0200 = 0xFFFF;
                state.PresentationDirtyCounter0715 = (state.PresentationDirtyCounter0715 + 1) & 255;
            }
            return EffectVmCommandExecutionResult.Advanced(cursor, cursor + 2, 2);
        }
        if (command.CommandId == 0x4E)
        {
            var refresh = state.PortraitRefresh ?? throw new NotSupportedException("Portrait refresh requires the original portrait resources.");
            refresh(command.OperandBytes[0], command.OperandBytes[1]);
            state.ActorCommandTimer2B = 0;
            return EffectVmCommandExecutionResult.Advanced(cursor, cursor + 3, 3, continuesSameTick: false);
        }
        if (command.CommandId != 0x3F) throw new NotSupportedException("Unsupported video command.");
        PrepareTransfer(state);
        var page = command.OperandBytes[0];
        state.GraphicsTransferDestination0801 = (state.GraphicsTransferDestination0801 + (page << 8)) & 0xFFFF;
        state.GraphicsTransferSource0803 = (page << 9) & 0xFFFF;
        state.GraphicsTransferLength0806 = 0x800;
        // 05:DBD0..DBE5 stages the page in DP00/01, then doubles that word.
        state.Memory?.WriteWord(0, (page << 9) & 0xFFFF);
        return EffectVmCommandExecutionResult.Returned(cursor, cursor + 2, 2);
    }

    public static void PrepareTransfer(EffectVmControlState state)
    {
        var lane = state.ImpactLane1541 & 255;
        var activeSlot = (state.PresentationSide14C2 & 1) == 0 ? 0x1400 : 0x1440;
        state.GraphicsTransferDestination0801 = lane switch
        {
            0x10 => activeSlot == 0x1400 ? 0 : 0x1000,
            0x11 => activeSlot == 0x1440 ? 0 : 0x1000,
            _ => ((lane + 1) & 15) << 12
        };
        state.GraphicsTransferLength0806 = Math.Min(state.ImpactGraphicsLength89 & 0xFFFF, 0x800);
        state.GraphicsTransferSource0803 = 0;
        state.GraphicsTransferBank0805 = 0x7F;
        state.GraphicsTransferState0800 = 0x80;
        state.GraphicsTransferPending0808 = 0;
        EffectVmImpactCommandExecutor.RecordCurrentTier(state);
    }
}

public sealed partial class EffectVmControlState
{
    public int ImpactLaneMask1506 { get => ReadByte(0x1506); set => WriteByte(0x1506, value); }
}
