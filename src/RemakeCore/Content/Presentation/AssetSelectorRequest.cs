namespace DbzLotss.RemakeCore.Content.Presentation;

public static class AssetSelectorRequest
{
    public const byte ActiveMask = 0x80;
    public const byte SlotMask = 0x0F;
    public const byte FamilyMask = 0xF0;
    public const byte ClearValue = 0x00;
    public const int SlotDataBaseAddress = 0x0D01;
    public const int SlotDataStride = 4;
    public const int SlotStatusBaseAddress = 0x0D40;
    public const byte TransferDescriptorBank = 0x7E;
    public const int TransferDescriptorLengthControl = 0x0100;
    public const int DestinationAdvance = 0x0100;
    public const int SourceAdvance = 0x0200;

    public static bool IsActive(byte selector)
    {
        return (selector & ActiveMask) != 0;
    }

    public static int GetSlotIndex(byte selector)
    {
        return selector & SlotMask;
    }

    public static AssetSelectorPointerFamily GetPointerFamily(byte selector)
    {
        return (selector & FamilyMask) switch
        {
            0x90 => AssetSelectorPointerFamily.Family90,
            0xA0 => AssetSelectorPointerFamily.FamilyA0,
            0xC0 => AssetSelectorPointerFamily.FamilyC0,
            _ => AssetSelectorPointerFamily.Unknown
        };
    }

    public static AssetSelectorDecodeResult? TryDecode(
        byte selector,
        IReadOnlyList<byte> local0D00Bytes,
        ushort transferParameter)
    {
        ArgumentNullException.ThrowIfNull(local0D00Bytes);

        if (!IsActive(selector))
        {
            return null;
        }

        var slotIndex = GetSlotIndex(selector);
        var slotDataIndex = 1 + (slotIndex * SlotDataStride);
        if (slotDataIndex >= local0D00Bytes.Count)
        {
            throw new ArgumentOutOfRangeException(
                nameof(local0D00Bytes),
                $"Selector slot {slotIndex} requires local offset ${slotDataIndex:X2}.");
        }

        return new AssetSelectorDecodeResult(
            selector,
            slotIndex,
            SlotDataBaseAddress + (slotIndex * SlotDataStride),
            SlotStatusBaseAddress + slotIndex,
            local0D00Bytes[slotDataIndex],
            transferParameter,
            GetPointerFamily(selector));
    }

    public static AssetSelectorPointerLatch LatchResolvedPointer(
        byte selector,
        ushort pointerWord,
        byte pointerBank)
    {
        return new AssetSelectorPointerLatch(
            GetPointerFamily(selector),
            pointerWord,
            pointerBank);
    }

    public static AssetSelectorDescriptorEmission EmitTransferDescriptors(
        int destinationOffset,
        int pointerWord)
    {
        var first = new AssetSelectorTransferDescriptor(
            destinationOffset,
            pointerWord,
            TransferDescriptorBank,
            TransferDescriptorLengthControl);
        var second = new AssetSelectorTransferDescriptor(
            destinationOffset + DestinationAdvance,
            pointerWord + SourceAdvance,
            TransferDescriptorBank,
            TransferDescriptorLengthControl);
        return new AssetSelectorDescriptorEmission(ClearValue, new[] { first, second });
    }
}

public enum AssetSelectorPointerFamily
{
    Unknown,
    Family90,
    FamilyA0,
    FamilyC0
}

public sealed class AssetSelectorDecodeResult
{
    public AssetSelectorDecodeResult(
        byte selector,
        int slotIndex,
        int slotDataAddress,
        int slotStatusAddress,
        byte slotData,
        ushort transferParameter,
        AssetSelectorPointerFamily pointerFamily)
    {
        Selector = selector;
        SlotIndex = slotIndex;
        SlotDataAddress = slotDataAddress;
        SlotStatusAddress = slotStatusAddress;
        SlotData = slotData;
        TransferParameter = transferParameter;
        PointerFamily = pointerFamily;
    }

    public byte Selector { get; }

    public int SlotIndex { get; }

    public int SlotDataAddress { get; }

    public int SlotStatusAddress { get; }

    public byte SlotData { get; }

    public ushort TransferParameter { get; }

    public AssetSelectorPointerFamily PointerFamily { get; }
}

public sealed class AssetSelectorPointerLatch
{
    public AssetSelectorPointerLatch(
        AssetSelectorPointerFamily pointerFamily,
        ushort pointerWord,
        byte pointerBank)
    {
        PointerFamily = pointerFamily;
        PointerWord = pointerWord;
        PointerBank = pointerBank;
    }

    public AssetSelectorPointerFamily PointerFamily { get; }

    public ushort PointerWord { get; }

    public byte PointerBank { get; }
}

public sealed class AssetSelectorDescriptorEmission
{
    public AssetSelectorDescriptorEmission(
        byte selectorValue,
        IEnumerable<AssetSelectorTransferDescriptor> descriptors)
    {
        SelectorValue = selectorValue;
        Descriptors = descriptors.ToArray();
    }

    public byte SelectorValue { get; }

    public IReadOnlyList<AssetSelectorTransferDescriptor> Descriptors { get; }
}

public sealed class AssetSelectorTransferDescriptor
{
    public AssetSelectorTransferDescriptor(
        int destinationOffset,
        int sourceOffset,
        byte sourceBank,
        int lengthControl)
    {
        DestinationOffset = destinationOffset;
        SourceOffset = sourceOffset;
        SourceBank = sourceBank;
        LengthControl = lengthControl;
    }

    public int DestinationOffset { get; }

    public int SourceOffset { get; }

    public byte SourceBank { get; }

    public int LengthControl { get; }
}
