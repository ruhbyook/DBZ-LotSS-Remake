namespace DbzLotss.RemakeCore.Content.Effects;

public static class EffectCommandDecoder
{
    public const byte MaxValidCommand = 0x84;

    public static bool IsValidCommand(byte commandId)
    {
        return commandId <= MaxValidCommand;
    }

    public static bool TryGetKnownLength(byte commandId, out int length)
    {
        var shape = GetShape(commandId);
        length = shape switch
        {
            EffectCommandShape.NoOperand => 1,
            EffectCommandShape.OneByteOperand => 2,
            EffectCommandShape.TwoByteOperand => 3,
            EffectCommandShape.ThreeByteOperand => 4,
            EffectCommandShape.FourByteOperand => 5,
            EffectCommandShape.FourWayInlineTable => 5,
            EffectCommandShape.FiveWayInlineTable => 6,
            EffectCommandShape.RelativeSkipByte => 2,
            EffectCommandShape.ConditionalRelativeSkipByte => 3,
            EffectCommandShape.AbsoluteWord => 3,
            EffectCommandShape.SyncTokenAbsoluteWord => 4,
            _ => 0
        };
        return length != 0;
    }

    public static EffectCommandDecodeResult Decode(ReadOnlySpan<byte> stream, int offset = 0)
    {
        if ((uint)offset >= (uint)stream.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(offset), offset, "Offset must point to a command byte.");
        }

        var commandId = stream[offset];
        if (!IsValidCommand(commandId))
        {
            throw new ArgumentOutOfRangeException(nameof(stream), commandId, "Effect command ids are valid only through $84.");
        }

        var shape = GetShape(commandId);
        var category = GetCategory(commandId);
        if (!TryGetKnownLength(commandId, out var length))
        {
            return new EffectCommandDecodeResult(commandId, category, shape, null, Array.Empty<byte>());
        }

        if (offset + length > stream.Length)
        {
            throw new ArgumentException(
                $"Effect command ${commandId:X2} requires {length} byte(s), but only {stream.Length - offset} remain.",
                nameof(stream));
        }

        var operandBytes = stream.Slice(offset + 1, length - 1).ToArray();
        return new EffectCommandDecodeResult(commandId, category, shape, length, operandBytes);
    }

    public static EffectCommandCategory GetCategory(byte commandId)
    {
        return commandId switch
        {
            0x0A or 0x0C or 0x0D or 0x12 or 0x13 or 0x1F or 0x42 or 0x48 => EffectCommandCategory.Position,
            0x0B or 0x0E or 0x43 => EffectCommandCategory.Camera,
            0x2C or 0x32 or 0x38 or 0x3F or 0x46 or 0x4E or 0x82 => EffectCommandCategory.Video,
            0x4F or 0x65 => EffectCommandCategory.Message,
            0x03 or 0x04 or 0x10 or 0x1A or 0x20 or 0x2B or 0x2D or 0x31 or 0x3B or 0x44 or 0x53 or 0x5C or 0x67 or 0x68 => EffectCommandCategory.Pose,
            0x00 or 0x01 or 0x05 or 0x06 or 0x0F or 0x18 or 0x24 or 0x33 or 0x49 or 0x5F or 0x69 => EffectCommandCategory.Wait,
            0x14 or 0x15 => EffectCommandCategory.Sync,
            0x08 or 0x11 or 0x2E or 0x36 or 0x37 or 0x39 or 0x3A or 0x3C or 0x4A or 0x4B or 0x4C or 0x4D or
                0x61 or 0x62 or 0x64 or 0x66 or 0x79 or 0x7B or 0x83 or 0x84 => EffectCommandCategory.Branch,
            0x02 or 0x07 or 0x09 or 0x16 or 0x17 or 0x19 or 0x1D or 0x1E or 0x25 or 0x26 or 0x2F or 0x30 or
                0x41 or 0x45 or 0x5D or 0x5E or 0x60 or 0x7C or 0x7D or 0x7E or 0x7F or 0x80 or 0x81 => EffectCommandCategory.Movement,
            0x1B or 0x1C or 0x21 or 0x22 or 0x23 or 0x27 or 0x28 or 0x29 or 0x2A or 0x34 or 0x35 or 0x3E or 0x40 or 0x50 or 0x51 or 0x52 or 0x54 or 0x55 or 0x56 or 0x57 or 0x58 or 0x5A or 0x5B or 0x6E or 0x6F or 0x7A => EffectCommandCategory.Impact,
            0x6A or 0x6B or 0x6C or 0x6D or 0x70 or 0x71 or 0x72 or 0x73 or 0x74 or 0x75 or 0x76 or 0x77 or 0x78 => EffectCommandCategory.Impact,
            0x3D or 0x47 or 0x59 or 0x63 => EffectCommandCategory.BattleSlot,
            _ => EffectCommandCategory.Other
        };
    }

    public static EffectCommandShape GetShape(byte commandId)
    {
        if (!IsValidCommand(commandId))
        {
            throw new ArgumentOutOfRangeException(nameof(commandId), commandId, "Effect command ids are valid only through $84.");
        }

        return commandId switch
        {
            0x0A or 0x0B or 0x32 or 0x38 or 0x3F or 0x82 => EffectCommandShape.OneByteOperand,
            0x0C or 0x0D or 0x1F => EffectCommandShape.FourByteOperand,
            0x12 or 0x13 => EffectCommandShape.TwoByteOperand,
            0x42 or 0x43 or 0x48 or 0x5C => EffectCommandShape.NoOperand,
            0x0E => EffectCommandShape.StateDependentCameraRequest,
            0x03 or 0x04 or 0x10 or 0x1A or 0x20 or 0x2B or 0x2D or 0x44 or 0x53 => EffectCommandShape.OneByteOperand,
            0x31 or 0x3B or 0x4E or 0x4F or 0x67 or 0x68 or 0x6C => EffectCommandShape.TwoByteOperand,
            0x6A => EffectCommandShape.ThreeByteOperand,
            0x73 or 0x74 or 0x78 => EffectCommandShape.ThreeByteOperand,
            0x75 => EffectCommandShape.TwoByteOperand,
            0x76 => EffectCommandShape.OneByteOperand,
            0x6B => EffectCommandShape.OneByteOperand,
            0x70 => EffectCommandShape.FourByteOperand,
            0x71 => EffectCommandShape.OneByteOperand,
            0x6D or 0x72 or 0x77 => EffectCommandShape.TwoByteOperand,
            0x2C => EffectCommandShape.TwoByteOperand,
            0x00 or 0x05 or 0x06 or 0x0F or 0x1B or 0x21 or 0x23 or 0x24 or 0x29 or 0x2A or 0x3D or 0x40 or 0x46 or 0x47 or 0x49 or 0x50 or 0x51 or 0x54 or 0x56 or 0x57 or 0x58 or 0x59 or 0x5F or 0x63 or 0x65 or 0x69 or 0x6E or 0x6F or 0x7A => EffectCommandShape.NoOperand,
            0x01 or 0x14 or 0x15 or 0x1C or 0x22 or 0x28 or 0x2F or 0x30 or 0x35 or 0x3E => EffectCommandShape.OneByteOperand,
            0x02 or 0x07 or 0x09 or 0x16 or 0x17 or 0x18 or 0x19 or 0x1D or 0x1E or 0x25 or 0x26 or 0x27 or
                0x33 or 0x34 or 0x41 or 0x45 or 0x52 or 0x55 or 0x5A or 0x5B or 0x5D or 0x5E or 0x60 or
                0x7C or 0x7D or 0x7E or 0x7F or 0x80 or 0x81 => EffectCommandShape.TwoByteOperand,
            0x08 or 0x11 => EffectCommandShape.FourWayInlineTable,
            0x2E => EffectCommandShape.FiveWayInlineTable,
            0x37 or 0x4A or 0x4B or 0x4D or 0x64 or 0x7B or 0x83 => EffectCommandShape.RelativeSkipByte,
            0x36 or 0x39 or 0x3C or 0x61 or 0x66 or 0x79 => EffectCommandShape.ConditionalRelativeSkipByte,
            0x3A or 0x62 or 0x84 => EffectCommandShape.AbsoluteWord,
            0x4C => EffectCommandShape.SyncTokenAbsoluteWord,
            _ => EffectCommandShape.UnknownVariable
        };
    }
}

public enum EffectCommandCategory
{
    Other,
    Wait,
    Sync,
    Branch,
    Movement,
    Impact,
    BattleSlot,
    Pose,
    Position,
    Camera,
    Video,
    Message
}

public enum EffectCommandShape
{
    UnknownVariable,
    NoOperand,
    OneByteOperand,
    TwoByteOperand,
    FourWayInlineTable,
    FiveWayInlineTable,
    RelativeSkipByte,
    ConditionalRelativeSkipByte,
    AbsoluteWord,
    SyncTokenAbsoluteWord,
    FourByteOperand,
    StateDependentCameraRequest,
    ThreeByteOperand
}

public sealed class EffectCommandDecodeResult
{
    public EffectCommandDecodeResult(
        byte commandId,
        EffectCommandCategory category,
        EffectCommandShape shape,
        int? encodedLength,
        IReadOnlyList<byte> operandBytes)
    {
        CommandId = commandId;
        Category = category;
        Shape = shape;
        EncodedLength = encodedLength;
        OperandBytes = operandBytes ?? throw new ArgumentNullException(nameof(operandBytes));
    }

    public byte CommandId { get; }

    public EffectCommandCategory Category { get; }

    public EffectCommandShape Shape { get; }

    public int? EncodedLength { get; }

    public IReadOnlyList<byte> OperandBytes { get; }
}
