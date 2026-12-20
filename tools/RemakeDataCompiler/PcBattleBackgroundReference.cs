using DbzLotss.RemakeCore.Content.Effects;

using DbzLotss.RemakeGame;
namespace DbzLotss.RemakeDataCompiler;

// 05:98C8 prepares retained graphics in WRAM; 05:9A4A uploads them later.
internal sealed class PcBattleBackgroundReference(OriginalEffectData data, EffectVmMemory memory)
{
    internal IReadOnlyList<OriginalPpuWrite> Initialize()
    {
        if (memory.Bytes.Length != 0x20000) throw new ArgumentException("Background initialization requires full WRAM.");
        B(0x14FF, 0);
        var flags = B(0x1E7);
        var index = (flags & 2) != 0 ? 10 : B(0x1D6) >= 128 ? 11 : flags >= 128
            ? B(0x1A0) >= 0x23 ? 13 : data.ReadByte(0x1D9532 + B(0x1A0))
            : (flags & 1) != 0 ? (flags & 4) != 0 ? 6 : TerrainIndex(B(0xD51))
            : (flags & 4) != 0 ? 9 : 7;
        return InitializeIndex(index,flags);
    }

    internal IReadOnlyList<OriginalPpuWrite> InitializeIndex(int index,int flags)
    {
        if(index is <0 or >19)throw new ArgumentOutOfRangeException(nameof(index));
        B(0x14FF,0);
        var loader = new OriginalGraphicsResourceLoader(data, memory);
        loader.LoadPlanar(index == 11 ? 0x0EF79E : (flags & 2) != 0 ? 0x11D691 : 0x11C000, 0x18000);
        loader.LoadPlanar(0x11CC45, 0x1A000);
        var group = data.ReadByte(0x1D9555 + index); B(0x14FB, group);
        W(0x10, group * 24);
        var record = 0x1D85F1 + W(0x10);
        W(0, data.ReadWord(record)); B(2, data.ReadByte(record + 2));
        W(4, data.ReadWord(record + 3)); B(6, data.ReadByte(record + 5));
        W(0x200, data.ReadWord(memory.ReadLong(0)));
        for (var i = 0; i < 64; i++)
        {
            var first = data.ReadByte(memory.ReadLong(0) + i);
            var second = data.ReadByte(memory.ReadLong(4) + i);
            B(0x280 + i, first); B(0x1741 + i, first);
            B(0x2C0 + i, second); B(0x1781 + i, second);
        }
        W(0, 0xC000); B(2, 0x7F);
        // The original word loop starts on an odd address, including the byte at 7F:F000.
        for (var y = 0x2FFF; y >= 0; y -= 2) W(0x1C000 + y, 0);
        for (var destination = 0x1C000; destination <= 0x1E800; destination += 0x800)
        {
            var offset = W(0x10); W(0x10, offset + 3);
            var pointer = data.ReadWord(0x1D85F7 + offset) | data.ReadByte(0x1D85F9 + offset) << 16;
            loader.LoadRaw(pointer, destination);
        }
        return [new(0x2115, 0x80), new(0x2115, 0x80)];
    }

    private static int TerrainIndex(int terrain) => terrain is 2 or 0x17 or >= 0x1A and < 0x1E or >= 0x1F and < 0x29 or 0x57
        ? 4 : terrain is 0x15 or 0x16 or 0x19 or 0x1E ? 2 : 0;
    private int B(int address) => memory.ReadByte(address);
    private int W(int address) => memory.ReadWord(address);
    private void B(int address, int value) => memory.WriteByte(address, value);
    private void W(int address, int value) => memory.WriteWord(address, value);
}
