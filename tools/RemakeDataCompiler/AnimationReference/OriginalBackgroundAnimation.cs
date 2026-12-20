using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

public sealed class OriginalBackgroundAnimation
{
    private readonly OriginalEffectData data;
    private readonly EffectVmMemory memory;
    private readonly OriginalImpactAnimation graphics;
    private readonly OriginalTileMapBuffer tileMap;

    public OriginalBackgroundAnimation(OriginalEffectData data, EffectVmMemory memory)
    {
        this.data = data ?? throw new ArgumentNullException(nameof(data));
        this.memory = memory ?? throw new ArgumentNullException(nameof(memory));
        graphics = new(data, memory); tileMap = new(data, memory);
    }

    // 05:FD9F dispatches records separated by 16 bytes, not actor slots.
    public OriginalBackgroundTick ExecuteTick(int offset)
    {
        if (offset is not (0 or 0x10)) throw new ArgumentOutOfRangeException(nameof(offset));
        var state = memory.ReadByte(0x1507 + offset);
        if (state > 5) throw new NotSupportedException($"Unsupported background state ${state:X2}.");
        var variant = memory.ReadByte(0x1508 + offset);
        if (state is 1 or 2 && variant > 3) throw new NotSupportedException($"Unsupported background variant ${variant:X2}.");
        memory.WriteWord(0x22, offset);
        var writes = new List<OriginalPpuWrite>();
        var lane = memory.ReadByte(0x150A + offset);
        switch (state)
        {
            case 0: break;
            case 1:
                var tier = (byte)(0x91 + variant);
                writes.AddRange(graphics.LoadTierGraphics(tier));
                var destination = lane == 0x10 ? (Active == 0x1400 ? 0 : 0x1000)
                    : lane == 0x11 ? (Active == 0x1440 ? 0 : 0x1000) : (((lane + 1) & 15) << 12);
                tileMap.QueueTransfer(destination, Math.Min(0x800, memory.ReadWord(0x89)));
                var remembered = ((lane - 1) & 255) < 4 ? lane - 1 : 0;
                memory.WriteByte(0x1502 + remembered, tier);
                var palette = variant < 2 ? 0x08ED80 : 0x08EDC0;
                CopyPalette(palette, 0x200 + (((lane - 1) * 64) & 255), 64);
                memory.WriteByte(0x1507 + offset, 2);
                break;
            case 2:
                tileMap.Clear(); tileMap.LoadWords(0x170000 | data.ReadWord(0x17BC85 + variant * 2));
                tileMap.QueueTransfer(MapDestination(lane), 0x800);
                var scroll = lane == 2 ? 0x17DB : lane == 3 ? 0x17DF : 0x17E3;
                memory.WriteWord(scroll, 0); memory.WriteWord(scroll + 2, 0); memory.WriteByte(0x1546, 0);
                if ((memory.ReadByte(0x150F + offset) & 0x40) != 0) tileMap.Mirror();
                var size = memory.ReadByte(0x150C + offset) != 0 ? 1 : ((variant & 1) + 1) ^ 3;
                writes.Add(new(0x2106 + lane, (byte)(data.ReadByte(0x05FE6C + lane) | size)));
                memory.WriteByte(0x1507 + offset, 3);
                break;
            case 3:
                tileMap.Clear(); tileMap.QueueTransfer(MapDestination(lane) + 0x400, 0x800);
                memory.WriteByte(0x1507 + offset, 4);
                break;
            case 4:
                SetScroll(offset, lane); memory.WriteByte(0x1507 + offset, 5);
                break;
            case 5:
                var group = 0x1560 + offset / 2;
                if ((variant & 1) != 0) memory.WriteByte(group, 0);
                else
                {
                    memory.WriteByte(group, memory.ReadByte(0x1509 + offset) + 0xA8);
                    memory.WriteByte(group + 1, 0); memory.WriteByte(group + 7, 0);
                    var flags = memory.ReadByte(0x150F + offset);
                    memory.WriteWord(group + 4, memory.ReadWord(0x150B + offset) + ((flags & 0x40) == 0 ? 0x74 : 0x84));
                    memory.WriteWord(group + 2, memory.ReadWord(0x150D + offset) + 0x40);
                    memory.WriteByte(group + 6, flags | 0x0C | ((memory.ReadByte(0x1511 + offset) ^ memory.ReadByte(0x14C2)) & 1));
                    CopyPalette(0x17C159, 0x3C0, 32);
                }
                SetScroll(offset, lane);
                break;
        }
        return new(state, writes);
    }

    private int Active => (memory.ReadByte(0x14C2) & 1) == 0 ? 0x1400 : 0x1440;
    private static int MapDestination(int lane) => lane == 2 ? 0x6000 : lane == 3 ? 0x6800 : 0x7000;

    private void SetScroll(int offset, int lane)
    {
        var destination = 0x17D3 + ((lane * 4) & 255);
        memory.WriteWord(destination, -memory.ReadWord(0x150B + offset));
        memory.WriteWord(destination + 2, -memory.ReadWord(0x150D + offset));
    }

    private void CopyPalette(int source, int destination, int length)
    {
        for (var i = 0; i < length; i++) memory.WriteByte(destination + i, data.ReadByte(source + i));
        memory.WriteByte(0x715, memory.ReadByte(0x715) + 1);
    }
}

public sealed record OriginalBackgroundTick(int State, IReadOnlyList<OriginalPpuWrite> PpuWrites);
