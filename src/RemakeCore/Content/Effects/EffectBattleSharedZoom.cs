namespace DbzLotss.RemakeCore.Content.Effects;

public sealed record EffectSharedZoomCheckpoint(EffectBattleGraphicsResidency Graphics,
    EffectMode7View View, int Frames, ushort EntryClock51)
{
    public byte MainScreen { get; init; } = 0x11;
}

public sealed record EffectSharedZoomFrame(int Index, byte[]? Pixels, EffectMode7View View,
    bool Completed, IReadOnlyList<EffectVideoWrite> PpuWrites, byte[] Sounds);

// Shared scene12, actor cut-ins and strong-impact zooms from source04:8674.
public sealed class EffectBattleSharedZoom
{
    private readonly IEffectGraphicsData data;
    private readonly Action<byte>? sound;
    private readonly byte[] screens;
    private readonly byte[] tiles;
    private readonly ushort entryClock51;
    private byte mainScreen = 0x11;
    public EffectVmMemory Memory { get; }
    public EffectVideoMemory Video { get; }
    public EffectMode7View View { get; private set; }
    public int Frames { get; private set; }
    public int RenderHeight { get; set; } = 224;
    public bool Completed => Memory.ReadByte(0x24) == 0x84;
    public IReadOnlyList<EffectVideoWrite> EntryWrites { get; }

    public EffectBattleSharedZoom(IEffectGraphicsData data, EffectBattleGraphicsResidency previous,
        byte soundProgram, Action<byte>? sound = null)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(previous);
        this.data = data;
        this.sound = sound;
        Memory = previous.CreateMemory();
        Video = previous.CreateVideo();
        screens = previous.CopyScreens();
        tiles = previous.CopyTiles();
        if (Memory.ReadByte(0x24) != 0x8C || !SupportsRequest(Memory) ||
            Memory.ReadByte(0x121E) != 4 || Memory.ReadByte(0x15E8) is not (1 or 2))
            throw new NotSupportedException("Shared battle zoom requires a supported actor or strong-impact request.");
        entryClock51 = (ushort)Memory.ReadWord(0x51);
        // Converted native audio supplies this program number. It is not
        // reconstructed from an absent original audio processor checkpoint.
        Memory.WriteByte(0x1303, soundProgram);
        EntryWrites = Initialize();
        View = CaptureView(Memory);
    }

    private EffectBattleSharedZoom(IEffectGraphicsData data, EffectSharedZoomCheckpoint saved,
        Action<byte>? sound)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(saved);
        this.data = data;
        this.sound = sound;
        Memory = saved.Graphics.CreateMemory();
        Video = saved.Graphics.CreateVideo();
        screens = saved.Graphics.CopyScreens();
        tiles = saved.Graphics.CopyTiles();
        entryClock51 = saved.EntryClock51;
        View = saved.View;
        mainScreen = saved.MainScreen;
        Frames = saved.Frames;
        EntryWrites = [];
        if (Frames < 0 || mainScreen is not (0 or 1 or 0x11) || Memory.ReadWord(0x4F) != (Frames & 65535) ||
            Memory.ReadWord(0x51) != ((entryClock51 + Frames) & 65535) ||
            Memory.ReadByte(0x24) is not (12 or 0x84) || Memory.ReadByte(0x25) != 12 ||
            !SupportsRequest(Memory) || Memory.ReadByte(0x121E) != 4 ||
            Memory.ReadByte(0x15E8) is not (1 or 2))
            throw new InvalidDataException("Saved shared zoom differs from its owned clock or request.");
    }

    public static EffectBattleSharedZoom Restore(IEffectGraphicsData data,
        EffectSharedZoomCheckpoint saved, Action<byte>? sound = null) => new(data, saved, sound);

    private IReadOnlyList<EffectVideoWrite> Initialize()
    {
        var writes = new List<EffectVideoWrite>();
        void Port(int register, int value) => writes.Add(new(register, (byte)value));
        Memory.WriteByte(0x62, Memory.ReadByte(0x62) & 0xE7);
        for (var index = 0; index < 128; index++) Memory.WriteByte(0x800 + index, 0);
        EnqueueSound(0x80);
        Memory.WriteByte(0x24, 12);
        Memory.WriteByte(0x62, 0);
        Video.HdmaEnable = 0;
        Port(0x420C, 0);
        Port(0x420C, 0);
        Memory.WriteWord(0x55, 0);
        HideUnusedObjects();
        new EffectSharedZoomGraphics(data, Memory).LoadMap(Memory.ReadByte(0x121B));
        Memory.WriteByte(0x800, 0x80);
        Memory.WriteWord(0x801, 0);
        Memory.WriteWord(0x803, 0);
        Memory.WriteByte(0x805, 0x7F);
        Memory.WriteWord(0x806, 0x8000);
        Memory.WriteByte(0x808, 0);
        Memory.WriteByte(0x715, Memory.ReadByte(0x715) + 1);
        writes.AddRange(new EffectVideoTransfers(data, Memory, Video).ExecuteBlankingUpload().RegisterWrites);
        new EffectGraphicsResourceLoader(data, Memory).LoadPlanar(0x13EA49, 0x9000);
        Video.SetVramAddress(0x7000, 0x80);
        for (var index = 0; index < Memory.ReadWord(0x89); index++)
            Video.WriteVramPort((index & 1) != 0, (byte)Memory.ReadByte(0x9000 + index));
        Port(0x2116, 0);
        Port(0x2117, 0x70);
        Port(0x2115, 0x80);
        Port(0x4302, 0);
        Port(0x4303, 0x90);
        Port(0x4300, 1);
        Port(0x4301, 0x18);
        Port(0x4304, 0x7E);
        Port(0x4305, Memory.ReadWord(0x89));
        Port(0x4306, Memory.ReadWord(0x89) >> 8);
        Port(0x420B, 1);
        InitializeMotion();
        Port(0x420C, 0);
        Port(0x2105, 7);
        Port(0x2101, 3);
        Port(0x212C, 0x11);
        foreach (var register in new[] { 0x212D, 0x212F, 0x2124, 0x2131 }) Port(register, 0);
        Port(0x2132, 0xE0);
        Port(0x2126, 0);
        Port(0x2127, 0);
        AppendTransformWrites(writes);
        Memory.WriteByte(0x133D, 0);
        Memory.WriteByte(0x62, 0);
        Memory.WriteByte(0x12DC, 0);
        Memory.WriteByte(0x25, Memory.ReadByte(0x24));
        return writes;
    }

    private void InitializeMotion()
    {
        foreach (var address in new[] { 0x120E, 0x1212, 0x1210, 0x1214, 0x1200, 0x4F })
            Memory.WriteWord(address, 0);
        var actorCutin = Memory.ReadByte(0x121C) == 0x82;
        Memory.WriteWord(0x1202, actorCutin ? 1024 : 256);
        Memory.WriteWord(0x1204, actorCutin ? 1024 : 256);
        Memory.WriteWord(0x1216, 128);
        Memory.WriteWord(0x1218, 128);
        if (actorCutin)
        {
            Memory.WriteWord(0x1214, 0xFFC0);
            var sign = (sbyte)data.ReadByte(0x048A8F + (Memory.ReadByte(0x121B) & 63));
            Memory.WriteWord(0x1210, sign < 0 ? 0x40 : sign > 0 ? 0xFFC0 : 0);
            for (var index = 0; index < 32; index += 2)
                Memory.WriteWord(0x240 + index, Memory.ReadWord(0x200 + index));
        }
        new EffectSharedZoomMotion(data, Memory).ComputeTransform();
        Memory.WriteByte(0x121D, 0);
        Memory.WriteWord(0x382, actorCutin && data.ReadByte(0x048FC2 + (Memory.ReadByte(0x121B) & 63)) != 0 ? 0xFFFF : 0);
        Memory.WriteByte(0x715, Memory.ReadByte(0x715) + 1);
    }

    public EffectSharedZoomFrame Advance(bool render = true)
    {
        if (Completed) throw new InvalidOperationException("The shared zoom has requested its battle return.");
        var writes = new List<EffectVideoWrite>();
        var sounds = new List<byte>();
        Memory.WriteByte(0x29, Memory.ReadByte(0x29) & 127);
        writes.Add(new(0x2100, (byte)Memory.ReadByte(0x29)));
        Memory.WriteByte(0x57, 1);
        writes.AddRange(new EffectVideoTransfers(data, Memory, Video).ExecuteBlankingUpload().RegisterWrites);
        foreach (var (register, address) in new[] { (0x210F, 0x33), (0x2110, 0x35), (0x210D, 0x37), (0x210E, 0x39) })
        {
            writes.Add(new(register, (byte)Memory.ReadByte(address)));
            writes.Add(new(register, (byte)Memory.ReadByte(address + 1)));
        }
        SampleControllers();
        Memory.WriteWord(0x55, 0);
        var mosaic = ExecuteFadeAndMosaic(writes);
        AppendTransformWrites(writes);
        View = CaptureView(Memory);
        var motion = new EffectSharedZoomMotion(data, Memory);
        motion.ComputeTransform();
        motion.UpdateBackdropPalette();
        void FlashPort(int register, int value)
        {
            writes.Add(new(register, (byte)value));
            if (register == 0x212C) mainScreen = (byte)value;
        }
        void ImpactSound(byte id)
        {
            EnqueueSound(id);
            sounds.Add(id);
        }
        if (Memory.ReadByte(0x12DC) < 128 &&
            !(Memory.ReadByte(0x121C) == 0x82 ? motion.AdvanceClassTwoZoom() :
                motion.AdvanceStrongImpact(FlashPort, ImpactSound, Video)))
        {
            Memory.WriteWord(0x1216, 0);
            Memory.WriteWord(0x1218, 0);
            Memory.WriteByte(0x24, 0x84);
        }
        new EffectSharedZoomObjects(data, Memory).AppendFrame();
        if (Memory.ReadByte(0x12DC) < 128 && Memory.ReadByte(0x133D) == 0 && Memory.ReadWord(0x1202) < 0x200 &&
            Memory.ReadByte(0x121C) == 0x82)
        {
            var id = (byte)((Memory.ReadByte(0x1303) & 15) == 0 ? 7 : 17);
            EnqueueSound(id);
            sounds.Add(id);
            Memory.WriteByte(0x133D, 1);
        }
        HideUnusedObjects();
        Memory.WriteWord(0x4F, Memory.ReadWord(0x4F) + 1);
        Memory.WriteWord(0x51, Memory.ReadWord(0x51) + 1);
        Memory.WriteWord(0x57, 0);
        var index = Frames++;
        var brightness = Memory.ReadByte(0x29) >= 128 ? 0 : Memory.ReadByte(0x29) & 15;
        var pixels = render ? EffectMode7Renderer.Render(Video, View, objects: (mainScreen & 16) != 0,
            background: (mainScreen & 1) != 0, brightness: (byte)brightness, mosaic: mosaic, renderHeight: RenderHeight) : null;
        return new(index, pixels, View, Completed, writes, sounds.ToArray());
    }

    internal static bool SupportsRequest(EffectVmMemory memory)
        => memory.ReadByte(0x121C) == 0x82 && memory.ReadByte(0x121B) < 64 ||
            memory.ReadByte(0x121C) is >= 4 and <= 6 && memory.ReadByte(0x121B) is >= 0x80 and <= 0x86;

    private void SampleControllers()
    {
        Memory.WriteWord(0x43, 0);
        Memory.WriteWord(0x47, 0);
        Memory.WriteWord(0x4B, 0);
        Memory.WriteWord(0x45, 0);
        Memory.WriteWord(0x49, 0);
        Memory.WriteWord(0x4D, 0);
    }

    private byte ExecuteFadeAndMosaic(List<EffectVideoWrite> writes)
    {
        var fade = Memory.ReadByte(0x716);
        if (fade != 0)
        {
            var phase = Memory.ReadByte(0x71A);
            switch (phase)
            {
                case 0:
                    Memory.WriteByte(0x719, fade & 31);
                    Memory.WriteByte(0x718, Memory.ReadByte(0x29) & 15);
                    Memory.WriteByte(0x71A, fade < 128 ? 1 : 2);
                    break;
                case 1:
                case 2:
                    Memory.WriteByte(0x719, Memory.ReadByte(0x719) - 1);
                    if (Memory.ReadByte(0x719) != 0) break;
                    Memory.WriteByte(0x718, Memory.ReadByte(0x718) + (phase == 1 ? 1 : -1));
                    Memory.WriteByte(0x719, fade & 31);
                    Memory.WriteByte(0x29, Memory.ReadByte(0x718));
                    writes.Add(new(0x2100, (byte)Memory.ReadByte(0x29)));
                    if (phase == 1 ? Memory.ReadByte(0x718) < 15 : Memory.ReadByte(0x718) != 0) break;
                    Memory.WriteByte(0x71A, 3);
                    Memory.WriteByte(0x719, 16);
                    break;
                case 3:
                    Memory.WriteByte(0x719, Memory.ReadByte(0x719) - 1);
                    if (Memory.ReadByte(0x719) < 128) break;
                    if (fade < 128) Memory.WriteByte(0x25, Memory.ReadByte(0x27));
                    else
                    {
                        if (Memory.ReadByte(0x717) < 128) Memory.WriteByte(0x24, Memory.ReadByte(0x24) | 128);
                        Memory.WriteByte(0x717, 0);
                    }
                    foreach (var address in new[] { 0xD8C, 0x719, 0x716, 0x71A }) Memory.WriteByte(address, 0);
                    break;
                default: throw new InvalidDataException("Unknown native shared zoom fade phase.");
            }
        }
        if ((Memory.ReadByte(0x716) & 32) == 0) return 0;
        Memory.WriteByte(0, Memory.ReadByte(0x718) + 1);
        Memory.WriteByte(0x10, Memory.ReadByte(0xD8C) >= 128 ? Memory.ReadByte(0xD8C) & 15 : 15);
        var mosaic = (byte)(((-Memory.ReadByte(0) & 15) << 4) | Memory.ReadByte(0x10));
        writes.Add(new(0x2106, mosaic));
        return mosaic;
    }

    private void EnqueueSound(byte id)
    {
        EffectSoundQueue.Enqueue(Memory, id);
        sound?.Invoke(id);
    }

    private void HideUnusedObjects()
    {
        for (var cursor = Memory.ReadWord(0x55); cursor < 512; cursor += 4)
            Memory.WriteByte(0x401 + cursor, 240);
    }

    private void AppendTransformWrites(List<EffectVideoWrite> writes)
    {
        foreach (var (register, address) in new[]
        {
            (0x210D, 0x1210), (0x210E, 0x1214), (0x210F, 0x124A), (0x2110, 0x124C),
            (0x2111, 0x124E), (0x2112, 0x1250), (0x2113, 0x1252), (0x2114, 0x1254),
            (0x211B, 0x1206), (0x211C, 0x1208), (0x211D, 0x120A), (0x211E, 0x120C),
            (0x211F, 0x1216), (0x2120, 0x1218)
        })
        {
            writes.Add(new(register, (byte)Memory.ReadByte(address)));
            writes.Add(new(register, (byte)Memory.ReadByte(address + 1)));
        }
    }

    private static EffectMode7View CaptureView(EffectVmMemory memory) => new(
        (ushort)memory.ReadWord(0x1206), (ushort)memory.ReadWord(0x1208),
        (ushort)memory.ReadWord(0x120A), (ushort)memory.ReadWord(0x120C),
        (ushort)memory.ReadWord(0x1216), (ushort)memory.ReadWord(0x1218),
        (ushort)memory.ReadWord(0x1210), (ushort)memory.ReadWord(0x1214));

    public EffectSharedZoomCheckpoint Capture() => new(
        new(Memory.Bytes.Span, Video, screens, tiles), View, Frames, entryClock51) { MainScreen = mainScreen };
}
