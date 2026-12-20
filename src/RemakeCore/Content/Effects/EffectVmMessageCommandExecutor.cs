namespace DbzLotss.RemakeCore.Content.Effects;

public static class EffectVmMessageCommandExecutor
{
    public static EffectVmCommandExecutionResult Execute(ReadOnlySpan<byte> stream, int cursor, EffectVmControlState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        var command = EffectCommandDecoder.Decode(stream, cursor);
        if (command.CommandId == 0x65)
        {
            // 05:D118 chooses visual $0137/$0138 from the actor's card class
            // and second card byte, then launches 05:93A9.
            var lookup = state.CardAttributeLookup ?? throw new NotSupportedException("Card attribute lookup requires original card data.");
            var threshold = (lookup((byte)(state.CurrentActorId01 & 0x7F)) & 0x7F) == 9 ? 0x30 : 0x2F;
            state.VisualCardThresholdScratch04 = threshold;
            var visualId = state.CurrentActorCard02 >= threshold ? 0x138 : 0x137;
            var launch = state.VisualScriptStart ?? throw new NotSupportedException("Visual script launch requires the original visual runtime.");
            launch(visualId);
            return EffectVmCommandExecutionResult.Advanced(cursor, cursor + 1, 1);
        }
        if (command.CommandId != 0x4F) throw new NotSupportedException("Unsupported effect message command.");
        var start = state.VisualMessageStart ?? throw new NotSupportedException("Effect message launch requires the original message runtime.");
        start(command.OperandBytes[0] | command.OperandBytes[1] << 8);
        return EffectVmCommandExecutionResult.Advanced(cursor, cursor + 3, 3);
    }
}
