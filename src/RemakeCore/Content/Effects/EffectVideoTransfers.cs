namespace DbzLotss.RemakeCore.Content.Effects;

// Source 00:8324-83CB ordering for native graphics-buffer uploads.
public sealed class EffectVideoTransfers
{
    private readonly IEffectGraphicsData data;
    private readonly EffectVmMemory memory;
    private readonly EffectVideoMemory video;

    public EffectVideoTransfers(IEffectGraphicsData data, EffectVmMemory memory, EffectVideoMemory video)
    {
        this.data = data ?? throw new ArgumentNullException(nameof(data));
        this.memory = memory ?? throw new ArgumentNullException(nameof(memory));
        this.video = video ?? throw new ArgumentNullException(nameof(video));
        if (memory.Bytes.Length != 0x20000) throw new ArgumentException("Video transfers require complete WRAM.", nameof(memory));
    }

    private byte ReadBus(int bank, int address)
    {
        address &= 0xFFFF;
        if (bank is 0x7E or 0x7F) return (byte)memory.ReadByte((bank - 0x7E) * 0x10000 + address);
        var mirror = bank & 0x7F;
        if (mirror < 0x40 && address < 0x2000) return (byte)memory.ReadByte(address);
        if (mirror < 0x20 && address >= 0x8000) return data.ReadByte((bank << 16) | address);
        throw new NotSupportedException($"Unsupported video DMA bus source ${bank:X2}:{address:X4}.");
    }

    public EffectVideoUpload ExecuteBlankingUpload() => ExecuteUpload(null);

    public EffectVideoUpload ExecuteTimedUpload(Action<EffectVideoWrite> registerBus)
    {
        ArgumentNullException.ThrowIfNull(registerBus);
        return ExecuteUpload(registerBus);
    }

    internal EffectVideoUpload ExecuteDrawingUpload(IReadOnlySet<int> deferredDescriptors)
        => ExecuteUpload(null, deferredDescriptors);

    // Actor loading precedes background updates. A background may reuse its
    // queue descriptor and scratch bytes. Retain the completed bitmap,
    // not only its pointer into work memory that is about to be reused.
    internal byte[] CaptureDrawingPixels(ReadOnlySpan<byte> descriptor)
    {
        if (descriptor.Length != 8 || (descriptor[0] & 0x80) == 0)
            throw new InvalidDataException("Invalid prepared actor graphics transfer.");
        var source = descriptor[3] | descriptor[4] << 8;
        var bank = descriptor[5];
        var encodedLength = descriptor[6] | descriptor[7] << 8;
        var pixels = new byte[encodedLength == 0 ? 65536 : encodedLength];
        for (var i = 0; i < pixels.Length; i++) pixels[i] = ReadBus(bank, source + i);
        return pixels;
    }

    internal void ExecuteReplacedDrawingUpload(ReadOnlySpan<byte> descriptor, ReadOnlySpan<byte> pixels)
    {
        if (descriptor.Length != 8 || (descriptor[0] & 0x80) == 0)
            throw new InvalidDataException("Invalid replaced actor graphics transfer.");
        var destination = descriptor[1] | descriptor[2] << 8;
        var encodedLength = descriptor[6] | descriptor[7] << 8;
        var length = encodedLength == 0 ? 65536 : encodedLength;
        if (pixels.Length != length) throw new InvalidDataException("Prepared actor graphics length differs.");
        video.SetVramAddress((ushort)destination, descriptor[0]);
        for (var i = 0; i < length; i++)
            video.WriteVramPort((i & 1) != 0, pixels[i]);
    }

    private EffectVideoUpload ExecuteUpload(Action<EffectVideoWrite>? registerBus,
        IReadOnlySet<int>? deferredDescriptors = null)
    {
        var writes = new List<EffectVideoWrite>();
        var transfers = new List<EffectVramTransfer>();
        void Byte(int address, int value)
        {
            var write = new EffectVideoWrite(address, (byte)value);
            writes.Add(write); registerBus?.Invoke(write);
        }
        void Word(int address, int value) { Byte(address, value); Byte(address + 1, value >> 8); }
        if ((memory.ReadByte(0xBA) & 0x80) == 0) { Byte(0x420C, 0); if (registerBus is null) video.HdmaEnable = 0; }
        Word(0x2102, 0); Word(0x4310, 0x0400); Word(0x4312, 0x0400);
        Byte(0x4314, 0); Word(0x4315, 0x0220); Byte(0x420B, 2);
        if (registerBus is null) video.UploadOam(memory.Bytes.Span.Slice(0x400, 544));
        var palette = memory.ReadByte(0x715) != 0;
        if (palette)
        {
            Word(0x4300, 0x2200); Byte(0x2121, 0); Word(0x4302, 0x0200); Byte(0x4304, 0);
            Word(0x4305, 0x0200); Byte(0x420B, 1);
            if (registerBus is null) video.UploadPalette(memory.Bytes.Span.Slice(0x200, 512));
            memory.WriteByte(0x715, 0);
        }
        var cursor = 0x800;
        while ((memory.ReadByte(cursor) & 0x80) != 0)
        {
            if (cursor + 8 > 0xB00) throw new InvalidDataException("Unterminated original graphics queue reached the battle records.");
            // Drawing queues fighter tiles for the following frame. Actor
            // updates may replace that descriptor with their impact graphics.
            if (deferredDescriptors?.Contains(cursor) == true)
            {
                cursor += 8;
                continue;
            }
            var control = (byte)memory.ReadByte(cursor); Byte(0x2115, control); memory.WriteByte(cursor, 0);
            var destination = memory.ReadWord(cursor + 1); Word(0x2116, destination); Word(0x4320, 0x1801);
            var source = memory.ReadWord(cursor + 3); var bank = memory.ReadByte(cursor + 5);
            var encodedLength = memory.ReadWord(cursor + 6); var length = encodedLength == 0 ? 65536 : encodedLength;
            Word(0x4322, source); Word(0x4324, bank | ((encodedLength & 255) << 8)); Byte(0x4326, encodedLength >> 8);
            Byte(0x420B, 4);
            if (registerBus is null)
            {
                video.SetVramAddress((ushort)destination, control);
                for (var i = 0; i < length; i++) video.WriteVramPort((i & 1) != 0, ReadBus(bank, source + i));
            }
            transfers.Add(new(cursor, control, bank, source, destination, length));
            // 00:8649 clears the graphics-copy loop scratch for each descriptor.
            memory.WriteByte(6, 0);
            cursor += 8;
        }
        memory.WriteWord(0x70F, 0); memory.WriteWord(0x711, 0); memory.WriteWord(0x713, 0);
        var hdma = (byte)memory.ReadByte(0x62); Byte(0x420C, hdma); if (registerBus is null) video.HdmaEnable = hdma;
        var oam = memory.ReadWord(0xA8); Word(0x2102, oam);
        if (registerBus is null)
        {
            video.OamPorts.WriteAddressLow((byte)oam); video.OamPorts.WriteAddressHigh((byte)(oam >> 8));
        }
        memory.WriteWord(0xA8, 0);
        return new(palette, transfers, writes);
    }
}

public sealed record EffectVideoWrite(int Register, byte Value);
public sealed record EffectVramTransfer(int Descriptor, byte Control, int SourceBank, int SourceAddress, int DestinationWord, int Length);
public sealed record EffectVideoUpload(bool PaletteUploaded, IReadOnlyList<EffectVramTransfer> Transfers,
    IReadOnlyList<EffectVideoWrite> RegisterWrites);
