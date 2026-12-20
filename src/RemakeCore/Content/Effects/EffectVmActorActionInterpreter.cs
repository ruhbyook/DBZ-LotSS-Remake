using DbzLotss.RemakeCore.Battle;

namespace DbzLotss.RemakeCore.Content.Effects;

/// <summary>The actor-local mini-interpreter at $85:DEC3, run after the main effect tick.</summary>
public static class EffectVmActorActionInterpreter
{
    public static int ExecuteTick(ReadOnlySpan<byte> bank1D, EffectVmControlState state, int maxInstructions = 64)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (maxInstructions <= 0) throw new ArgumentOutOfRangeException(nameof(maxInstructions));
        if ((state.CurrentActorAction2C & 0x80) == 0) return 0;
        var action = state.CurrentActorAction2C & 0x7F;
        if (action >= 5) throw new NotSupportedException("Actor actions beyond the five verified table entries are not connected.");
        var primary = state.CurrentActorSlotPointer == 0x1460 ||
            BattleModeFlags.IsActiveExchangeSlotPointer(state.CurrentActorSlotPointer, state.PresentationSide14C2);
        var table = (primary ? 0x908C : 0x9183) + action * 2;
        if (bank1D.Length <= table + 1) throw new ArgumentException("Missing actor action table.", nameof(bank1D));
        var start = bank1D[table] | (bank1D[table + 1] << 8);
        for (var executed = 1; executed <= maxInstructions; executed++)
        {
            // DEC3 publishes the table root, not root + cursor, on every interpreter re-entry.
            state.Memory?.WriteWord(0, start);
            state.Memory?.WriteByte(2, 0x1D);
            var cursor = (start + (state.ActorState30 & 255)) & 0xFFFF;
            if (cursor >= bank1D.Length) throw new ArgumentException("Actor action cursor exceeds its bank.", nameof(bank1D));
            var opcode = bank1D[cursor];
            if (opcode == 0)
            {
                state.CurrentActorAction2C = 0;
                state.ActorState30 = 255;
                return executed;
            }
            if (opcode is 1 or 3 or 0x22)
            {
                if (cursor + 1 >= bank1D.Length) throw new ArgumentException("Truncated actor action operand.", nameof(bank1D));
                var operand = bank1D[cursor + 1];
                switch (opcode)
                {
                    case 1:
                        state.Memory?.WriteByte(4, operand);
                        state.CurrentActorActionDelay2D = (state.CurrentActorActionDelay2D + 1) & 255;
                        if (state.CurrentActorActionDelay2D >= operand) Advance(state, 2);
                        return executed;
                    case 3:
                        state.CurrentActorPose21 = operand | 0x80;
                        state.ActorPoseWriteCount++;
                        break;
                    case 0x22:
                        state.Memory?.WriteByte(4, operand);
                        EffectVmImpactCommandExecutor.Execute(new byte[] { 0x22, operand }, 0, state);
                        break;
                }
                Advance(state, 2);
            }
            else
            {
                Advance(state, opcode);
                return executed;
            }
        }
        throw new InvalidOperationException("Actor action exhausted its same-tick instruction budget.");
    }

    private static void Advance(EffectVmControlState state, int count)
    {
        state.ActorState30 = (state.ActorState30 + count) & 255;
        state.CurrentActorActionDelay2D = 0;
    }
}
