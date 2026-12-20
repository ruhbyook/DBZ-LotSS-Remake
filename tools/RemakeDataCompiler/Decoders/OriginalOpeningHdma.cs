using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

/// <summary>04:9259's opening and training-victory HDMA setup. The DMA engine owns scanline execution.</summary>
internal sealed class OriginalOpeningHdma(OriginalEffectData data, EffectVmMemory memory)
{
    internal IReadOnlyList<OriginalPpuWrite> Initialize(int selector = 0)
    {
        if (selector is not (0 or 4) || memory.Bytes.Length != 0x20000)
            throw new NotSupportedException("Unsupported story HDMA setup.");
        var tableOffset = selector * 2;
        var writes = new List<OriginalPpuWrite>();
        void Port(int address, int value) => writes.Add(new(address, (byte)value));
        void PortWord(int address, int value) { Port(address, value); Port(address + 1, value >> 8); }
        W(0, data.ReadWord(0x049398 + tableOffset)); B(2, 4);
        for (var channel = 2; channel < 8; channel++)
        {
            var source = memory.ReadLong(0) + (channel - 2) * 4; var port = 0x4300 + channel * 16;
            Port(port, Read(source)); Port(port + 1, Read(source + 1)); PortWord(port + 2, ReadWord(source + 2)); Port(port + 4, 0x7E);
        }
        B(2, 4); B(5, 0x7E); W(0, data.ReadWord(0x0493F0 + tableOffset)); var y = 0;
        for (var index = 4; ; index += 2)
        {
            if (index > 16) throw new InvalidDataException("Invalid first-opening HDMA block list.");
            W(3, data.ReadWord(0x0494ED + index)); var length = Read(memory.ReadLong(0));
            if (length == 255) break;
            if (length != 0)
            {
                W(6, length); W(0, W(0) + 1); y = 0;
                // M is sixteen-bit, but both pointers advance by one: the trailing byte is copied too.
                do { memory.WriteWord(W(3) + y, ReadWord(memory.ReadLong(0))); W(0, W(0) + 1); y++; } while (y < W(6));
            }
            else W(0, W(0) + 1);
        }
        B(5, 0x7E); B(2, 4); W(0, data.ReadWord(0x0494FD + tableOffset)); W(3, 0x7C00);
        B(8, Read(memory.ReadLong(0) + 2)); W(6, ReadWord(memory.ReadLong(0)));
        for (var i = 0; i < 30; i += 2)
        { memory.WriteWord(W(3) + y, ReadWord(memory.ReadLong(6))); W(6, W(6) + 2); y += 2; }
        memory.WriteByte(W(3) + y, 0);
        if (selector == 0)
        {
            for (var i = 0; i < 4; i++) memory.WriteByte(W(3) + y++, data.ReadByte(0x049394 + i));
            W(6, 0xDD46); B(8, 8);
            for (var i = 0; i < 62; i += 2)
            { memory.WriteWord(W(3) + y, ReadWord(memory.ReadLong(6))); W(6, W(6) + 2); y += 2; }
            memory.WriteByte(W(3) + y, 0);
        }
        B(2, 4); W(0, data.ReadWord(0x049513 + tableOffset)); y = 0;
        for (var count = 0; count < 64; count++)
        {
            var destination = ReadWord(memory.ReadLong(0) + y); if (destination >= 32768) return writes;
            W(3, destination); y += 2; var value = Read(memory.ReadLong(0) + y++);
            if (destination < 0x2000) B(destination, value);
            else if (destination is >= 0x2100 and <= 0x213F) Port(destination, value);
            else throw new NotSupportedException("Unsupported opening display initialization register.");
        }
        throw new InvalidDataException("Unterminated opening display initialization.");
    }

    private int Read(int address)
    {
        if (((address >> 16) & 0x7F) < 0x40 && (address & 65535) < 0x2000) return B(address & 65535);
        if (address is >= 0x7E0000 and < 0x800000) return B(address - 0x7E0000);
        return data.ReadByte(address);
    }
    private int ReadWord(int address) => Read(address) | Read(address + 1) << 8;
    private int B(int address) => memory.ReadByte(address);
    private int W(int address) => memory.ReadWord(address);
    private void B(int address, int value) => memory.WriteByte(address, value);
    private void W(int address, int value) => memory.WriteWord(address, value);
}
