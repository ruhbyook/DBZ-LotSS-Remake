namespace DbzLotss.RemakeCore.Content.Effects;

// 1D:805C prepares the fixed battle HUD, before portraits, cards and live values.
public sealed class EffectBattleScreenResources(IEffectGraphicsData data, EffectVmMemory memory, EffectVideoMemory video)
{
    public IReadOnlyList<EffectVideoWrite> Initialize()
    {
        var writes = new List<EffectVideoWrite>();
        var loader = new EffectGraphicsResourceLoader(data, memory);
        Load(0x08EB84); Upload(0x0F70); Upload(0x1F70);
        for (var i = 31; i >= 0; i--) B(0x300 + i, data.ReadByte(0x10827D + i));
        Load(0x088000); Upload(0x2000);
        for (var i = 63; i >= 0; i--) B(0x200 + i, data.ReadByte(0x08DD44 + i));
        for (var i = 0; i < 0x800; i += 2) W(0x3000 + i, 0x3D40);
        B(2, 0x1D);
        for (var x = 0; x < 32; x += 2)
        {
            var source = data.ReadWord(0x1D813B + x);
            var destination = data.ReadWord(0x1D815B + x) + 0x3000;
            var length = (32 - (destination & 31)) * 2;
            W(0, source); W(6, destination); B(8, 0x7E); W(4, length);
            for (var i = 0; i < length; i++) B(destination + i, data.ReadByte(0x1D0000 + source + i));
        }
        W(0x141, 0x9A); W(0x147, 0x1E); B(0xB6, 5);
        B(0x808, 0); W(0x801, 0x3C00); W(0x803, 0x3000); W(0x806, 0x800); B(0x800, 0x80); B(0x805, 0x7E);
        writes.AddRange(new EffectVideoTransfers(data, memory, video).ExecuteBlankingUpload().RegisterWrites);
        return writes;

        void Load(int pointer)
        { writes.Add(new(0x2115, 0x80)); loader.LoadPlanar(pointer, 0x9000); }
        void Upload(ushort destination)
        {
            writes.Add(new(0x2116, (byte)destination)); writes.Add(new(0x2117, (byte)(destination >> 8)));
            writes.AddRange(new EffectVideoWrite[] { new(0x4302, 0), new(0x4303, 0x90), new(0x4300, 1), new(0x4301, 0x18),
                new(0x4304, 0x7E), new(0x4305, (byte)memory.ReadWord(0x89)), new(0x4306, (byte)(memory.ReadWord(0x89) >> 8)), new(0x420B, 1) });
            video.SetVramAddress(destination, 0x80);
            for (var i = 0; i < memory.ReadWord(0x89); i++) video.WriteVramPort((i & 1) != 0, (byte)memory.ReadByte(0x9000 + i));
        }
    }

    // Older in-flight giant entries may already contain the accidental fade
    // of the shared HUD. Restore only missing fixed tiles above the caption;
    // live numbers, cards, portraits and the current dialogue remain owned.
    public bool RepairMissingPanels()
    {
        if (memory.ReadByte(0xD66) != 0x1D || memory.ReadWord(0x3008) != 0 ||
            memory.ReadWord(0x301A) != 0 || memory.ReadWord(0x3026) != 0 || memory.ReadWord(0x3036) != 0)
            return false;
        var expected = new byte[0x800];
        for (var i = 0; i < expected.Length; i += 2) { expected[i] = 0x40; expected[i + 1] = 0x3D; }
        for (var x = 0; x < 32; x += 2)
        {
            var source = data.ReadWord(0x1D813B + x);
            var destination = data.ReadWord(0x1D815B + x);
            var length = (32 - (destination & 31)) * 2;
            for (var i = 0; i < length; i++) expected[destination + i] = data.ReadByte(0x1D0000 + source + i);
        }
        for (var i = 0; i < 0x580; i += 2)
            if (memory.ReadWord(0x3000 + i) == 0) memory.WriteWord(0x3000 + i, expected[i] | expected[i + 1] << 8);
        return true;
    }

    private void B(int address, int value) => memory.WriteByte(address, value);
    private void W(int address, int value) => memory.WriteWord(address, value);
}
