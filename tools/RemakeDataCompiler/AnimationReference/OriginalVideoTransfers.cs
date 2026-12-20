using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

// 00:8324-83CB. Blanking mode owns video copies; timed mode delegates every bus write to the machine.
public sealed class OriginalVideoTransfers
{
    private readonly OriginalEffectData data;
    private readonly EffectVmMemory memory;
    private readonly OriginalVideoMemory video;

    public OriginalVideoTransfers(OriginalEffectData data, EffectVmMemory memory, OriginalVideoMemory video)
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

    public OriginalVideoUpload ExecuteBlankingUpload() => ExecuteUpload(null);

    public OriginalVideoUpload ExecuteTimedUpload(Action<OriginalVideoRegisterWrite> registerBus)
    {
        ArgumentNullException.ThrowIfNull(registerBus);
        return ExecuteUpload(registerBus);
    }

    private OriginalVideoUpload ExecuteUpload(Action<OriginalVideoRegisterWrite>? registerBus)
    {
        var writes = new List<OriginalVideoRegisterWrite>();
        var transfers = new List<OriginalVramTransfer>();
        void Byte(int address, int value)
        {
            var write = new OriginalVideoRegisterWrite(address, (byte)value);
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

public sealed record OriginalVideoRegisterWrite(int Address, byte Value);
public sealed record OriginalVramTransfer(int Descriptor, byte Control, int SourceBank, int SourceAddress, int DestinationWord, int Length);
public sealed record OriginalVideoUpload(bool PaletteUploaded, IReadOnlyList<OriginalVramTransfer> Transfers,
    IReadOnlyList<OriginalVideoRegisterWrite> RegisterWrites);
