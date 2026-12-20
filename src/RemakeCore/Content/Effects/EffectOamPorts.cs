namespace DbzLotss.RemakeCore.Content.Effects;

// 2102/2103/2104/2138 state. The PPU scheduler owns active-display timing and the evaluation address.
public sealed class EffectOamPorts
{
    private readonly byte[] memory;
    private int baseAddress, address, internalAddress;
    private byte latch;
    private bool rotation;

    internal EffectOamPorts(byte[] memory) => this.memory = memory;
    public EffectOamPortState State => new(baseAddress, address, rotation, latch, internalAddress);
    public int FirstSprite => rotation ? (address >> 2) & 127 : 0;

    public void Restore(EffectOamPortState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (state.BaseWordAddress is < 0 or > 511 || state.ByteAddress is < 0 or > 1023 ||
            state.InternalAddress is < 0 or >= 544) throw new ArgumentOutOfRangeException(nameof(state));
        baseAddress = state.BaseWordAddress; address = state.ByteAddress; rotation = state.PriorityRotation;
        latch = state.DataLatch; internalAddress = state.InternalAddress;
    }

    public void WriteAddressLow(byte value)
    {
        baseAddress = (baseAddress & 256) | value; ResetAddress();
    }

    public void WriteAddressHigh(byte value)
    {
        baseAddress = (baseAddress & 255) | ((value & 1) << 8);
        rotation = (value & 128) != 0; ResetAddress();
    }

    public void ResetAddress() => address = baseAddress << 1;

    public void SetEvaluationAddress(int value)
    {
        if (value is < 0 or >= 544) throw new ArgumentOutOfRangeException(nameof(value));
        internalAddress = value;
    }

    public void WriteData(byte value, bool activeDisplay)
    {
        if ((address & 1) == 0) latch = value;
        if ((address & 512) != 0) Store(address, value, activeDisplay);
        else if ((address & 1) != 0)
        {
            Store(address - 1, latch, activeDisplay); Store(address, value, activeDisplay);
        }
        address = (address + 1) & 1023;
    }

    public byte ReadData(bool activeDisplay)
    {
        var value = memory[activeDisplay ? internalAddress : PhysicalAddress(address)];
        address = (address + 1) & 1023; return value;
    }

    private void Store(int target, byte value, bool activeDisplay)
        => memory[activeDisplay ? internalAddress : PhysicalAddress(target)] = value;
    private static int PhysicalAddress(int value) => (value & 512) != 0 ? value & 543 : value;
}

public sealed record EffectOamPortState(int BaseWordAddress, int ByteAddress, bool PriorityRotation, byte DataLatch, int InternalAddress);
