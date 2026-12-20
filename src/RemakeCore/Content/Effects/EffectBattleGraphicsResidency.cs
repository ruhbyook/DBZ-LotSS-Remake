namespace DbzLotss.RemakeCore.Content.Effects;

// An owned visual checkpoint. The caller owns the entry's gameplay provenance.
public sealed class EffectBattleGraphicsResidency
{
    private readonly EffectActorAnimationSeed seed;
    private readonly byte[] vram;
    private readonly byte[] cgram;
    private readonly byte[] oam;
    private readonly byte[] screens;
    private readonly byte[] tiles;
    private readonly byte vramControl;
    private readonly ushort vramAddress;
    private readonly byte hdmaEnable;
    private readonly EffectOamPortState oamPorts;

    public EffectBattleGraphicsResidency(ReadOnlySpan<byte> memory,
        ReadOnlySpan<byte> vram, ReadOnlySpan<byte> cgram, ReadOnlySpan<byte> oam,
        byte vramControl, ushort vramAddress, byte hdmaEnable,
        EffectOamPortState oamPorts, ReadOnlySpan<byte> screens, ReadOnlySpan<byte> tiles)
        : this(memory, RestoreVideo(vram, cgram, oam, vramControl, vramAddress,
            hdmaEnable, oamPorts), screens, tiles)
    {
    }

    public EffectBattleGraphicsResidency(ReadOnlySpan<byte> memory, EffectVideoMemory video,
        ReadOnlySpan<byte> screens, ReadOnlySpan<byte> tiles)
    {
        ArgumentNullException.ThrowIfNull(video);
        if (screens.Length != 4 || tiles.Length != 4)
            throw new ArgumentException("A battle graphics checkpoint requires four background screen and tile settings.");
        seed = new EffectActorAnimationSeed(memory);
        vram = video.Vram.ToArray();
        cgram = video.Cgram.ToArray();
        oam = video.Oam.ToArray();
        this.screens = screens.ToArray();
        this.tiles = tiles.ToArray();
        vramControl = video.VramControl;
        vramAddress = video.VramWordAddress;
        hdmaEnable = video.HdmaEnable;
        oamPorts = video.OamPorts.State;
    }

    public EffectVmMemory CreateMemory() => seed.CreateMemory();

    public EffectVideoMemory CreateVideo()
    {
        var video = new EffectVideoMemory(vram, cgram, oam);
        video.SetVramAddress(vramAddress, vramControl);
        video.OamPorts.Restore(oamPorts);
        video.HdmaEnable = hdmaEnable;
        return video;
    }

    public byte[] CopyScreens() => (byte[])screens.Clone();
    public byte[] CopyTiles() => (byte[])tiles.Clone();

    private static EffectVideoMemory RestoreVideo(ReadOnlySpan<byte> vram,
        ReadOnlySpan<byte> cgram, ReadOnlySpan<byte> oam, byte control, ushort address,
        byte hdma, EffectOamPortState ports)
    {
        var video = new EffectVideoMemory(vram, cgram, oam);
        video.SetVramAddress(address, control);
        video.OamPorts.Restore(ports);
        video.HdmaEnable = hdma;
        return video;
    }

    public IReadOnlyList<EffectVideoWrite> SettingsWrites()
    {
        var writes = new List<EffectVideoWrite>(6);
        for (var index = 0; index < 4; index++)
            writes.Add(new EffectVideoWrite(0x2107 + index, screens[index]));
        writes.Add(new EffectVideoWrite(0x210B, (byte)(tiles[0] | tiles[1] << 4)));
        writes.Add(new EffectVideoWrite(0x210C, (byte)(tiles[2] | tiles[3] << 4)));
        return writes.AsReadOnly();
    }
}
