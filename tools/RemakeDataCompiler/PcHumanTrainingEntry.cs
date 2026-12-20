using DbzLotss.RemakeCore.Content.Effects;
namespace DbzLotss.RemakeGame;

// Offline cinematic-only projection of OriginalTrainingSceneEntry.InitializeShared.
// It retains the unchanged cinematic path. Raditz/KingKai entry branches and
// their unrelated native-CPU bridge are deliberately absent from this converter.
internal sealed class PcHumanTrainingEntry(OriginalEffectData data,EffectVmMemory memory,OriginalVideoMemory video)
{
    internal IReadOnlyList<OriginalVideoRegisterWrite> Initialize(byte musicEcho)
    {
        if(memory.Bytes.Length!=0x20000||B(0x24)!=4||B(0x15E8)!=0x10||B(0x121F)!=0x84||B(0x1303)!=2||B(0x1D6)>=128||(B(0x1D6)&0x60)==0x60)
            throw new InvalidDataException("Expected the original human training cinematic.");
        return InitializeCinematic(musicEcho);
    }
    private IReadOnlyList<OriginalVideoRegisterWrite> InitializeCinematic(byte musicEcho)
    {
        var writes = new List<OriginalVideoRegisterWrite>();
        void Port(int address, int value) => writes.Add(new(address, (byte)value));
        void WordPort(int address, int value) { Port(address, value); Port(address + 1, value >> 8); }
        void Transfer() => writes.AddRange(new OriginalVideoTransfers(data, memory, video).ExecuteBlankingUpload().RegisterWrites);

        B(0x61, 2); B(0x15DB, musicEcho & 63);
        Port(0x2105, 0); Port(0x2131, 0); B(0xAE, 0); Port(0x2101, 0); B(0xAF, 1);
        WordPort(0x2107, 0x613C); WordPort(0x2109, 0x7369); WordPort(0x210B, 0x5432);
        B(0x62, 0); B(0x17D2, B(0x1BC)); new OriginalCounterattackPresentation(data, memory).ResetScroll();
        B(0xB1, 1); B(0xB2, 0x11); B(0x14FC, 0); B(0x14FE, 0);
        W(0, 0); W(2, 0x4000); WordPort(0x2116, 0x5000);
        Port(0x2115, 0x80); Port(0x4310, 9); Port(0x4311, 0x18); Port(0x4314, 0); Port(0x4317, 0);
        WordPort(0x4312, 0); WordPort(0x4315, 0x4000); Port(0x420B, 2);
        video.SetVramAddress(0x5000, 0x80);
        for (var i = 0; i < 0x4000; i++) video.WriteVramPort((i & 1) != 0, 0);
        W(0x55, 0); for (var i = 0; i < 512; i += 4) B(0x401 + i, 240);
        foreach (var address in new[] { 0x1552, 0x1558, 0x1560, 0x1568, 0x1570 }) B(address, 0);
        // Ordinary 15E8=0 / 1D6=0 executes the empty 05:C468 branch.
        writes.AddRange(new OriginalTrainingBattleInitialization(data, memory).Initialize().Select(w => new OriginalVideoRegisterWrite(w.Register, w.Value)));
        for (var i = 0; i < 12; i++) B(0x17C6 + i, B(0x140 + i));
        W(0x17D3, W(0x33)); W(0x17D5, W(0x35));
        new OriginalBattleVisualScript(data, memory).InitializeBattleTable();
        B(0xD66, 0x1D); for (var i = 63; i >= 0; i--) B(0xD00 + i, 0);
        writes.AddRange(new OriginalBattleScreenResources(data, memory, video).Initialize()); Transfer();
        new OriginalBattleHud(data, memory).ExecuteTick();
        var portraits = new OriginalBattlePortrait(data, memory);
        portraits.RefreshLeft(); Transfer(); portraits.RefreshRight(); Transfer();
        new OriginalBattleSelectionHud(data, memory).Draw(); Transfer();
        writes.AddRange(new OriginalBattleBackgroundUpload(memory, video).Upload().Select(w => new OriginalVideoRegisterWrite(w.Register, w.Value)));
        B(0x14FE, B(0x14FE) + 1); B(0x14FC, 0); W(0x200, W(0x2C0));
        B(0xB3, B(0xB0)); Port(0x212C, 0); B(0x26, 0); B(0x25, 4);
        writes.AddRange(HdmaSetup());
        B(0x62, B(0x62) | 0x18); B(0x29, 15);
        W(0x37, W(0x17D7)); W(0x39, W(0x17D9)); W(0x33, W(0x17DB)); W(0x35, W(0x17DD));
        for (var index = 4; index < 8; index += 2)
        {
            var source = 0x17D7 + index * 2;
            Port(0x210D + index, B(source)); Port(0x210D + index, B(source + 1));
            Port(0x210E + index, B(source + 2)); Port(0x210E + index, B(source + 3));
        }
        B(0x715, 1); Transfer(); return writes;
    }

    internal static OriginalVideoRegisterWrite[] HdmaSetup() =>
    [
        new(0x4330, 0x40), new(0x4331, 0x2C), new(0x4332, 0x45), new(0x4333, 0x80),
        new(0x4334, 0x1D), new(0x4335, 0xB3), new(0x4336, 0), new(0x4337, 0x20),
        new(0x4340, 0x40), new(0x4341, 1), new(0x4342, 0x52), new(0x4343, 0x80),
        new(0x4344, 0x1D), new(0x4345, 0xAE), new(0x4346, 0), new(0x4347, 0x1D)
    ];

    private int B(int address) => memory.ReadByte(address);
    private int W(int address) => memory.ReadWord(address);
    private void B(int address, int value) => memory.WriteByte(address, value);
    private void W(int address, int value) => memory.WriteWord(address, value);
}
