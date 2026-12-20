namespace DbzLotss.RemakeCore.Content.Presentation;

public static class DeferredTransferFlag
{
    public const byte ClearValue = 0x00;
    public const byte PendingValue = 0x80;
    public const int StandardSourceAddress = 0x7E4068;
    public const int StandardLengthControl = 0x0800;

    public static byte Clear()
    {
        return ClearValue;
    }

    public static byte MarkPending()
    {
        return PendingValue;
    }

    public static bool IsPending(byte flag)
    {
        return (flag & 0x80) != 0;
    }

    public static bool ShouldFlushFrameGate(byte waitMarker, byte flag)
    {
        return IsPending(waitMarker) && IsPending(flag);
    }

    public static bool ShouldFlushAfterAssetSelector(byte flag, bool descriptorSlotActive)
    {
        return IsPending(flag) && !descriptorSlotActive;
    }

    public static bool ShouldRefreshImmediately(byte flag)
    {
        return !IsPending(flag);
    }

    public static bool ShouldRefreshPending(byte flag, int branch0061)
    {
        return IsPending(flag) && branch0061 != 0;
    }

    public static DeferredTransferFlushResult FlushStandard()
    {
        return new DeferredTransferFlushResult(
            ClearValue,
            new DeferredTransferDescriptor(StandardSourceAddress, StandardLengthControl));
    }
}

public sealed class DeferredTransferFlushResult
{
    public DeferredTransferFlushResult(byte flagValue, DeferredTransferDescriptor descriptor)
    {
        FlagValue = flagValue;
        Descriptor = descriptor ?? throw new ArgumentNullException(nameof(descriptor));
    }

    public byte FlagValue { get; }

    public DeferredTransferDescriptor Descriptor { get; }
}

public sealed class DeferredTransferDescriptor
{
    public DeferredTransferDescriptor(int sourceAddress, int lengthControl)
    {
        SourceAddress = sourceAddress;
        LengthControl = lengthControl;
    }

    public int SourceAddress { get; }

    public int LengthControl { get; }
}
