namespace DbzLotss.RemakeCore.Content.Effects;

public static class EffectVmPositionCommandExecutor
{
    public static EffectVmCommandExecutionResult Execute(ReadOnlySpan<byte> stream, int cursor, EffectVmControlState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        var command = EffectCommandDecoder.Decode(stream, cursor);
        if (command.Category != EffectCommandCategory.Position)
            throw new NotSupportedException($"Effect command ${command.CommandId:X2} is not a position command.");
        var length = command.EncodedLength ?? throw new NotSupportedException("Unknown position-command width.");
        var operands = command.OperandBytes;
        switch (command.CommandId)
        {
            case 0x0A: HideActor(state, operands[0]); break;
            case 0x0C:
                state.CurrentActorPositionX24 = Word(operands, 0);
                state.CurrentActorPositionY26 = Word(operands, 2);
                state.CurrentActorSubpixelX2E = state.CurrentActorSubpixelY2F = 0;
                break;
            case 0x0D:
                state.CurrentActorPositionX24 = Word(operands, state.CurrentActorSlotPointer == 0x1400 ? 0 : 2);
                state.CurrentActorAnchorX37 = state.CurrentActorPositionX24;
                break;
            case 0x12:
                state.CurrentActorPositionY26 = Word(operands, 0);
                state.CurrentActorSubpixelY2F = 0;
                break;
            case 0x13:
                state.CurrentActorPositionX24 = Word(operands, 0);
                state.CurrentActorSubpixelX2E = 0;
                break;
            case 0x1F:
                state.CurrentActorPositionY26 = Word(operands, (state.SideState17D2 & 1) == 0 ? 0 : 2);
                break;
            case 0x42:
                state.CurrentActorPositionX24 = 0x80;
                state.CurrentActorSubpixelX2E = 0;
                goto case 0x48;
            case 0x48:
                state.CurrentActorPositionY26 = 0x5F;
                state.CurrentActorSubpixelY2F = 0;
                break;
        }
        return EffectVmCommandExecutionResult.Advanced(cursor, cursor + length, length);
    }

    private static int Word(IReadOnlyList<byte> bytes, int index) => bytes[index] | (bytes[index + 1] << 8);

    private static void HideActor(EffectVmControlState state, byte selector)
    {
        var slot = selector switch
        {
            0 => state.CurrentActorSlotPointer,
            1 => state.CurrentActorSlotPointer == 0x1400 ? 0x1440 : 0x1400,
            2 => 0x1460,
            _ => 0x1480
        };
        // +27 is the high byte of Y, not a separate visibility flag.
        if (slot == state.CurrentActorSlotPointer)
        {
            state.CurrentActorPositionY26 = (state.CurrentActorPositionY26 & 255) | 0x100;
            return;
        }
        switch (slot)
        {
            case 0x1400: state.PrimaryDisplayLane1426Y = (state.PrimaryDisplayLane1426Y & 255) | 0x100; break;
            case 0x1440: state.SecondaryDisplayLane1466Y = (state.SecondaryDisplayLane1466Y & 255) | 0x100; break;
            case 0x1460: state.StagedDisplay1486Y = (state.StagedDisplay1486Y & 255) | 0x100; break;
            case 0x1480: state.StagedDisplay14A6Y = (state.StagedDisplay14A6Y & 255) | 0x100; break;
        }
    }
}
