namespace DbzLotss.RemakeCore.Content.Effects;

// Private tile, palette and sprite buffers for graphics-program updates.
public sealed class EffectVideoMemory
{
    private readonly byte[] vram, cgram, oam;

    public EffectVideoMemory() : this(new byte[65536], new byte[512], new byte[544]) { }

    public EffectVideoMemory(ReadOnlySpan<byte> vram, ReadOnlySpan<byte> cgram, ReadOnlySpan<byte> oam)
    {
        if (vram.Length != 65536 || cgram.Length != 512 || oam.Length != 544)
            throw new ArgumentException("Original video memory requires 64 KiB VRAM, 512-byte CGRAM and 544-byte OAM.");
        this.vram = vram.ToArray(); this.cgram = cgram.ToArray(); this.oam = oam.ToArray();
        OamPorts = new(this.oam);
    }

    // A snapshot renderer can reuse its buffers across successive frames.
    // This copies only the planes, leaving register and port state alone.
    public void CopyPlanesFrom(ReadOnlySpan<byte> tiles, ReadOnlySpan<byte> palette, ReadOnlySpan<byte> sprites)
    {
        if (tiles.Length != vram.Length || palette.Length != cgram.Length || sprites.Length != oam.Length)
            throw new ArgumentException("Wrong video plane dimensions.");
        tiles.CopyTo(vram);
        palette.CopyTo(cgram);
        sprites.CopyTo(oam);
    }

    public ReadOnlyMemory<byte> Vram => vram;
    public ReadOnlyMemory<byte> Cgram => cgram;
    public ReadOnlyMemory<byte> Oam => oam;
    public byte VramControl { get; private set; }
    public ushort VramWordAddress { get; private set; }
    public EffectOamPorts OamPorts { get; }
    public int OamByteAddress => OamPorts.State.ByteAddress;
    public bool OamPriorityRotation => OamPorts.State.PriorityRotation;
    public byte HdmaEnable { get; internal set; }

    public void SetVramAddress(ushort address, byte control)
    {
        VramWordAddress = address; VramControl = control;
    }

    // Mode-1 DMA alternates 2118/2119. VMAIN remaps word addresses before byte selection.
    internal void WriteVramPort(bool high, byte value)
    {
        var address = (int)VramWordAddress;
        address = ((VramControl >> 2) & 3) switch
        {
            1 => (address & 0xFF00) | ((address & 0x1F) << 3) | ((address >> 5) & 7),
            2 => (address & 0xFE00) | ((address & 0x3F) << 3) | ((address >> 6) & 7),
            3 => (address & 0xFC00) | ((address & 0x7F) << 3) | ((address >> 7) & 7),
            _ => address
        };
        vram[((address << 1) + (high ? 1 : 0)) & 0xFFFF] = value;
        if (high == ((VramControl & 0x80) != 0))
        {
            var increment = (VramControl & 3) switch { 0 => 1, 1 => 32, _ => 128 };
            VramWordAddress = unchecked((ushort)(VramWordAddress + increment));
        }
    }

    internal void UploadOam(ReadOnlySpan<byte> source)
    {
        if (source.Length != 544) throw new ArgumentException("OAM upload must contain 544 bytes.", nameof(source));
        OamPorts.WriteAddressLow(0); OamPorts.WriteAddressHigh(0);
        foreach (var value in source) OamPorts.WriteData(value, activeDisplay: false);
    }

    internal void UploadPalette(ReadOnlySpan<byte> source)
    {
        if (source.Length != 512) throw new ArgumentException("Palette upload must contain 512 bytes.", nameof(source));
        source.CopyTo(cgram);
        for (var i = 1; i < cgram.Length; i += 2) cgram[i] &= 0x7F;
    }

    internal void WriteCgramByte(int address, byte value) =>
        cgram[address & 0x1FF] = (byte)(((address & 1) != 0) ? value & 0x7F : value);
}
