namespace DbzLotss.RemakeCore.Content.Effects;

public sealed record EffectSharedZoomReturn(EffectBattleGraphicsResidency Graphics,
    IReadOnlyList<EffectVideoWrite> PpuWrites, byte[] Sounds);

// 00:91B6 ->05:8004 and the positive-request80F6 continuation branch.
public static class EffectBattleSharedZoomReturn
{
    public static EffectSharedZoomReturn Initialize(IEffectGraphicsData data,
        EffectSharedZoomCheckpoint completed, byte musicEcho)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(completed);
        var memory = completed.Graphics.CreateMemory();
        var video = completed.Graphics.CreateVideo();
        if (memory.ReadByte(0x24) != 0x84 || memory.ReadByte(0x25) != 12 ||
            !EffectBattleSharedZoom.SupportsRequest(memory) || memory.ReadByte(0x121E) != 4 ||
            memory.ReadByte(0x15E8) is not (1 or 2))
            throw new InvalidDataException("Battle return requires the completed battle zoom.");
        var writes = new List<EffectVideoWrite>();
        void Port(int register, int value) => writes.Add(new(register, (byte)value));
        void Pair(int register, int value)
        {
            Port(register, value);
            Port(register + 1, value >> 8);
        }
        var transfers = new EffectVideoTransfers(data, memory, video);
        void Upload() => writes.AddRange(transfers.ExecuteBlankingUpload().RegisterWrites);
        memory.WriteByte(0x62, memory.ReadByte(0x62) & 0xE7);
        video.HdmaEnable = (byte)memory.ReadByte(0x62);
        Port(0x420C, video.HdmaEnable);
        for (var address = 0x800; address < 0x880; address++) memory.WriteByte(address, 0);
        EffectSoundQueue.Enqueue(memory, 0x80);
        memory.WriteByte(0x24, 4);
        memory.WriteByte(0x61, 2);
        memory.WriteByte(0x15DB, musicEcho & 63);
        Port(0x2105, 0);
        Port(0x2131, 0);
        memory.WriteByte(0xAE, 0);
        Port(0x2101, 0);
        memory.WriteByte(0xAF, 1);
        Pair(0x2107, 0x613C);
        Pair(0x2109, 0x7369);
        Pair(0x210B, 0x5432);
        memory.WriteByte(0x62, 0);
        memory.WriteByte(0x17D2, memory.ReadByte(0x1BC));
        if (memory.ReadByte(0x15E8) != 2)
            new EffectBattleActorSetup(data, memory).ResetScroll();
        memory.WriteByte(0xB1, 1);
        memory.WriteByte(0xB2, 0x11);
        memory.WriteByte(0x14FC, 0);
        memory.WriteByte(0x14FE, 0);
        memory.WriteWord(0, 0);
        memory.WriteWord(2, 0x4000);
        Pair(0x2116, 0x5000);
        Port(0x2115, 0x80);
        Port(0x4310, 9);
        Port(0x4311, 0x18);
        Port(0x4314, 0);
        Port(0x4317, 0);
        Pair(0x4312, 0);
        Pair(0x4315, 0x4000);
        Port(0x420B, 2);
        video.SetVramAddress(0x5000, 0x80);
        for (var index = 0; index < 0x4000; index++) video.WriteVramPort((index & 1) != 0, 0);
        memory.WriteWord(0x55, 0);
        for (var cursor = 0; cursor < 512; cursor += 4) memory.WriteByte(0x401 + cursor, 240);
        foreach (var address in new[] { 0x1552, 0x1558, 0x1560, 0x1568, 0x1570 }) memory.WriteByte(address, 0);
        // This continuation retains the real actor positions, working result,
        // phase and private RNG. It requests body reloads after Mode7 VRAM.
        foreach (var address in new[] { 0x1421, 0x1461, 0x1481, 0x14A1 })
            memory.WriteByte(address, memory.ReadByte(address) | 128);
        var palettes = new EffectActorPalette(data, memory);
        palettes.LoadPalette(0x1400);
        palettes.LoadPalette(0x1440);
        if (memory.ReadByte(0x121B) >= 128)
        {
            // 05:8126 restores the impact tiles overwritten by the Mode7 map.
            Upload();
            for (var index = 0; index < 0x2000; index++) memory.WriteByte(0x10000 + index, 0);
            memory.WriteByte(0x1541, 0x10);
            writes.AddRange(new EffectImpactAnimation(data, memory).StartTierGraphics(6));
            // The source replaces E018's short transfer length at05:813F.
            // Its observed 0x2020-byte span includes the cleared padding.
            memory.WriteWord(0x806, 0x2020);
            Upload();
            memory.WriteByte(0x1503, 0);
            memory.WriteByte(0x1504, 0);
            memory.WriteByte(0x1505, 0);
            new EffectPaletteAnimation(data, memory).ExecuteTick();
        }
        memory.WriteByte(0x1502, 0);
        if (memory.ReadByte(0xB7) >= 0x15 || memory.ReadByte(0xB7) == 0x12)
            memory.WriteByte(0xB0, 0);
        new EffectBattleVisualScript(data, memory).InitializeBattleTable();
        memory.WriteByte(0xD66, 0x1D);
        for (var index = 63; index >= 0; index--) memory.WriteByte(0xD00 + index, 0);
        writes.AddRange(new EffectBattleScreenResources(data, memory, video).Initialize());
        Upload();
        new EffectBattleHud(data, memory).ExecuteTick();
        var portraits = new EffectBattlePortrait(data, memory);
        portraits.RefreshLeft();
        Upload();
        portraits.RefreshRight();
        Upload();
        new EffectBattleSelectionHud(data, memory).Draw();
        Upload();
        writes.AddRange(new EffectBattleBackgroundUpload(memory, video).Upload());
        memory.WriteByte(0x14FE, memory.ReadByte(0x14FE) + 1);
        memory.WriteByte(0x14FC, 0);
        memory.WriteWord(0x200, memory.ReadWord(0x2C0));
        memory.WriteByte(0xB3, memory.ReadByte(0xB0));
        Port(0x212C, 0);
        memory.WriteByte(0x26, 0);
        memory.WriteByte(0x25, 4);
        writes.AddRange(new EffectVideoWrite[]
        {
            new(0x4330, 0x40), new(0x4331, 0x2C), new(0x4332, 0x45), new(0x4333, 0x80),
            new(0x4334, 0x1D), new(0x4335, 0xB3), new(0x4336, 0), new(0x4337, 0x20),
            new(0x4340, 0x40), new(0x4341, 1), new(0x4342, 0x52), new(0x4343, 0x80),
            new(0x4344, 0x1D), new(0x4345, 0xAE), new(0x4346, 0), new(0x4347, 0x1D)
        });
        memory.WriteByte(0x62, memory.ReadByte(0x62) | 0x18);
        memory.WriteByte(0x29, 15);
        memory.WriteWord(0x37, memory.ReadWord(0x17D7));
        memory.WriteWord(0x39, memory.ReadWord(0x17D9));
        memory.WriteWord(0x33, memory.ReadWord(0x17DB));
        memory.WriteWord(0x35, memory.ReadWord(0x17DD));
        for (var index = 4; index < 8; index += 2)
        {
            var source = 0x17D7 + index * 2;
            Port(0x210D + index, memory.ReadByte(source));
            Port(0x210D + index, memory.ReadByte(source + 1));
            Port(0x210E + index, memory.ReadByte(source + 2));
            Port(0x210E + index, memory.ReadByte(source + 3));
        }
        memory.WriteByte(0x715, 1);
        Upload();
        // No Source4F reset here. The zoom's0-based clock is the real clock
        // returned to battle, while Runtime elapsed time remains separate.
        return new(new(memory.Bytes.Span, video, new byte[] { 0x3C, 0x61, 0x69, 0x73 },
            new byte[] { 2, 3, 4, 5 }), writes, new byte[] { 0x80 });
    }
}
