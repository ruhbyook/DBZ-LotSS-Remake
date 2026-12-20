namespace DbzLotss.RemakeCore.Content.Effects;

// Shared by offline export and runtime validation. Enumerates possible control
// paths without choosing a result, favorite, body family or card attribute.
public static class EffectGraphicsProgramGraph
{
    public static int OperandCount(byte opcode)
    {
        if (opcode == 0x0E)
            return 2; // Both the short and long forms preload the next byte.

        if (!EffectCommandDecoder.IsValidCommand(opcode) ||
            EffectCommandDecoder.GetCategory(opcode) == EffectCommandCategory.Other ||
            !EffectCommandDecoder.TryGetKnownLength(opcode, out var length))
            throw new NotSupportedException($"Unsupported graphics command ${opcode:X2}.");

        return length - 1;
    }

    public static ushort[] Successors(EffectGraphicsCommand command, int effect)
    {
        var address = command.Address;
        var opcode = command.Opcode;
        var operands = command.Operands;
        if (operands.Length != OperandCount(opcode))
            throw new InvalidDataException($"Wrong operand count at ${address:X4}.");

        var targets = new HashSet<ushort>();
        void Relative(int offset) => targets.Add(unchecked((ushort)(address + offset)));
        ushort Word(int offset) => (ushort)(operands[offset] | operands[offset + 1] << 8);
        void FallThrough() => Relative(1 + operands.Length);

        switch (opcode)
        {
            case 0x00:
            case 0x06:
                break; // Stable ready/wait states have no automatic successor.
            case 0x08:
            case 0x11:
            case 0x2E:
                foreach (var offset in operands)
                {
                    if (offset == 0 && opcode != 0x11)
                        targets.Add(EffectVmStreamBank.OriginalSpecialStream1Offset);
                    else
                        Relative(offset);
                }
                break;
            case 0x37:
                Relative(operands[0]);
                break;
            case 0x36:
            case 0x39:
            case 0x3C:
            case 0x61:
            case 0x66:
            case 0x79:
                Relative(operands[1]);
                FallThrough();
                break;
            case 0x4A:
            case 0x4B:
            case 0x4D:
            case 0x64:
            case 0x7B:
            case 0x83:
                Relative(operands[0]);
                FallThrough();
                break;
            case 0x3A:
                targets.Add(Word(0));
                break;
            case 0x62:
            case 0x84:
                targets.Add(Word(0));
                FallThrough();
                break;
            case 0x4C:
                targets.Add(Word(1));
                FallThrough();
                break;
            case 0x1C:
                // Rank != 4 falls through. State01E7 bit80 can take the strong
                // path for every effect, including those outside group A/B.
                FallThrough();
                if (operands[0] < 2)
                    targets.Add((ushort)(operands[0] == 0
                        ? EffectVmStreamBank.OriginalSpecialStream2Offset
                        : EffectVmStreamBank.OriginalSpecialStream3Offset));
                else
                    Relative(operands[0]);
                break;
            case 0x0E:
                var request = operands[0];
                if (request == 0)
                    Relative(2);
                else
                {
                    Relative(3);
                    if (effect < 0x20 && effect != 0x16 && (request & 0xF3) == 0)
                        Relative(2);
                }
                break;
            default:
                FallThrough();
                break;
        }

        return targets.Order().ToArray();
    }

    public static byte ActorOpcode(EffectActorInstruction instruction)
    {
        return instruction.Operation switch
        {
            EffectActorOperation.Stop when instruction.Argument == 0 => 0,
            EffectActorOperation.Wait => 1,
            EffectActorOperation.Pose => 3,
            EffectActorOperation.Marker => 0x22,
            EffectActorOperation.Skip when instruction.Argument is not (0 or 1 or 3 or 0x22)
                => instruction.Argument,
            _ => throw new InvalidDataException("Invalid actor instruction.")
        };
    }

    public static bool ActorHasOperand(EffectActorInstruction instruction)
        => instruction.Operation is EffectActorOperation.Wait or EffectActorOperation.Pose or EffectActorOperation.Marker;

    public static int ActorNextCursor(EffectActorInstruction instruction, int cursor)
    {
        if (instruction.Operation == EffectActorOperation.Stop)
            throw new InvalidOperationException("A stopped actor program has no successor.");

        var advance = ActorHasOperand(instruction) ? 2 : instruction.Argument;
        return (cursor + advance) & 255;
    }
}
