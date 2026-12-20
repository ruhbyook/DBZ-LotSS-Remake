namespace DbzLotss.RemakeCore.Content.Effects;

public static class EffectVmObjectSlotCommandExecutor
{
    public static EffectVmCommandExecutionResult Execute(ReadOnlySpan<byte> stream, int cursor, EffectVmControlState state)
    {
        var command = EffectCommandDecoder.Decode(stream, cursor);
        if (command.CommandId is not (0x6A or 0x6B or 0x6C or 0x6D or 0x70 or 0x71 or 0x72 or
            0x73 or 0x74 or 0x75 or 0x76 or 0x77 or 0x78))
            throw new NotSupportedException("Unsupported object-slot command.");
        var m = state.Memory ?? throw new NotSupportedException("Object-slot commands require retained WRAM.");
        var slot = command.OperandBytes[0] & 0x7F;
        if (slot is not (0 or 0x10) && command.CommandId is not (0x77 or 0x78))
            throw new NotSupportedException("Unmapped original object slot.");
        var row = 0x1507 + slot;
        var paired = 0x1560 + slot / 2;
        var length = command.EncodedLength!.Value;
        if (command.CommandId == 0x77)
        {
            // 85:CDF7 selects the same decrement/gate tail as 71, with
            // operand threshold in DP05 and advance-minus-one in DP06.
            // Both DEC instructions are byte-width and preserve row+7.
            m.WriteByte(6, 2);
            var timer = (m.ReadByte(row + 6) - 2) & 255;
            m.WriteByte(row + 6, timer);
            return (timer & 0xFE) == command.OperandBytes[1]
                ? EffectVmCommandExecutionResult.Advanced(cursor, cursor + length, length)
                : EffectVmCommandExecutionResult.Waiting(cursor, length);
        }
        if (command.CommandId == 0x75)
        {
            m.WriteByte(row + 10, command.OperandBytes[1]);
            return EffectVmCommandExecutionResult.Advanced(cursor, cursor + length, length);
        }
        if (command.CommandId == 0x76)
        {
            m.WriteWord(row + 4, m.ReadByte(row + 8) != 0 ? 0xFFB0 : 0x0050);
            return EffectVmCommandExecutionResult.Advanced(cursor, cursor + length, length);
        }
        if (command.CommandId == 0x78)
        {
            // 85:CC92 decrements the low timer byte, then BRA at CC9E
            // enters command74 at CCC8, retaining its three operands.
            m.WriteByte(row + 6, m.ReadByte(row + 6) - 4);
        }
        if (command.CommandId is 0x73 or 0x74 or 0x78)
        {
            // 05:CD02/CCC8 move the background record using the shared signed Mode7 vector scaler.
            var direction = m.ReadByte(row + 8);
            var mirrored = command.CommandId is 0x74 or 0x78;
            var reversed = (direction ^ (mirrored ? 0x40 : 0)) != 0;
            if (m.ReadByte(row + 5) == 0x81)
            {
                m.WriteWord(row + 4, (direction != 0) ^ mirrored ? 0xFF40 : 0x00C0); m.WriteByte(row + 11, 0);
            }
            EffectVmActorMovement.ScaleRawVector(command.OperandBytes[1] << 4, state);
            m.WriteWord(row + 4, m.ReadWord(row + 4) + (reversed ? 1 : -1) * state.ScaledVectorDeltaWord14CA);
            var counter = (m.ReadByte(row + 11) + 1) & 255; m.WriteByte(row + 11, counter);
            var product = EffectVmActorMovement.MultiplyWithScratch(state.ScaledVectorDeltaWord14C9, counter, state);
            if ((product >> 16) == 0 && ((product >> 8) & 255) < command.OperandBytes[2])
                return EffectVmCommandExecutionResult.Waiting(cursor, length);
            m.WriteByte(row + 11, 0); state.ActorCommandTimer2B = 0;
            return EffectVmCommandExecutionResult.Advanced(cursor, cursor + length, length, continuesSameTick: false);
        }
        if (command.CommandId == 0x6D)
        {
            m.WriteByte(row + 2, command.OperandBytes[1]);
            return EffectVmCommandExecutionResult.Advanced(cursor, cursor + length, length);
        }
        if (command.CommandId == 0x72)
        {
            // IDA85:CD81 calls CE4C's signed position step, then D566's
            // byte actor counter gate. This timer belongs to the actor,
            // not the object record. DD51 returns after advancing3 bytes.
            m.WriteWord(row + 4,m.ReadWord(row + 4)+((m.ReadWord(0x4F)&2)==0?-2:2));
            var actorThreshold=command.OperandBytes[1];m.WriteByte(4,actorThreshold);
            state.ActorCommandTimer2B=(state.ActorCommandTimer2B+1)&255;
            if(state.ActorCommandTimer2B<actorThreshold)return EffectVmCommandExecutionResult.Waiting(cursor,length);
            state.ActorCommandTimer2B=0;
            return EffectVmCommandExecutionResult.Advanced(cursor,cursor+length,length,continuesSameTick:false);
        }
        if (command.CommandId == 0x71)
        {
            // 05:CDEE: byte-width decrements preserve the high timer byte; finish at even timer zero.
            m.WriteByte(5, 0); m.WriteByte(6, 1); m.WriteByte(row + 6, m.ReadByte(row + 6) - 2);
            return (m.ReadByte(row + 6) & 0xFE) == 0
                ? EffectVmCommandExecutionResult.Advanced(cursor, cursor + length, length)
                : EffectVmCommandExecutionResult.Waiting(cursor, length);
        }
        if (command.CommandId == 0x70)
        {
            // 05:CD96: preserve the high timer byte and resume an inactive slot at stage five.
            m.WriteByte(row + 6, command.OperandBytes[1]);
            m.WriteWord(row + 4, command.OperandBytes[2] | command.OperandBytes[3] << 8);
            if (m.ReadByte(row) == 0) m.WriteByte(row, 5);
            return EffectVmCommandExecutionResult.Advanced(cursor, cursor + length, length);
        }
        if (command.CommandId == 0x6A)
        {
            var attribute = state.CardAttributeLookup?.Invoke((byte)(state.CurrentActorId01 & 127))
                ?? throw new NotSupportedException("Object setup requires original actor classes.");
            var extra = (attribute & 127) == 9 ? 2 : 0;
            m.WriteByte(0, extra); m.WriteByte(row, 1);
            var mode = extra | command.OperandBytes[2]; m.WriteByte(row + 1, mode);
            if ((mode & 1) != 0) m.WriteByte(paired, 0);
            m.WriteByte(row + 2, 0); m.WriteByte(row + 3, command.OperandBytes[1]);
            m.WriteWord(row + 4, 0); m.WriteWord(row + 6, 0);
            var direction = state.CurrentActorSlotPointer == 0x1440 ? 0 : 0x40;
            if (state.CurrentEffectIdB7 == 0x3A) direction ^= 0x40;
            m.WriteByte(row + 8, direction);
            var active = (state.PresentationSide14C2 & 1) == 0 ? 0x1400 : 0x1440;
            m.WriteByte(row + 9, state.CurrentActorSlotPointer == active ? 0 : 1);
            state.ActorCommandTimer2B = 0;
            return EffectVmCommandExecutionResult.Advanced(cursor, cursor + length, length, continuesSameTick: false);
        }
        if (command.CommandId == 0x6B)
        {
            if (m.ReadByte(row) < 5) return EffectVmCommandExecutionResult.Waiting(cursor, length);
            if ((command.OperandBytes[0] & 128) != 0)
            {
                var phase = m.ReadByte(row + 3);
                if (phase is < 1 or > 4) throw new NotSupportedException("Unmapped object cleanup mask.");
                m.WriteByte(row, 0); m.WriteByte(0xB0, m.ReadByte(0xB0) & (0xFF ^ (1 << (phase - 1))));
            }
            return EffectVmCommandExecutionResult.Advanced(cursor, cursor + length, length);
        }
        var threshold = command.OperandBytes[1];
        if (threshold == 0)
        {
            threshold = 0x94; m.WriteByte(5, threshold);
            m.WriteWord(row + 4, m.ReadWord(row + 4) + ((m.ReadWord(0x4F) & 2) == 0 ? -2 : 2));
        }
        m.WriteWord(row + 6, m.ReadWord(row + 6) + 1);
        if (m.ReadByte(row + 6) < threshold) return EffectVmCommandExecutionResult.Waiting(cursor, length);
        if (threshold is 1 or 0x94) { m.WriteByte(row, 0); m.WriteByte(paired, 0); }
        return EffectVmCommandExecutionResult.Advanced(cursor, cursor + length, length);
    }
}
