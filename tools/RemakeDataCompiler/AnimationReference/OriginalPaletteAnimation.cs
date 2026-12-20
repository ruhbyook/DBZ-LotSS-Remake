using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

public sealed class OriginalPaletteAnimation
{
    private readonly OriginalEffectData data;
    private readonly EffectVmMemory memory;

    public OriginalPaletteAnimation(OriginalEffectData data, EffectVmMemory memory)
    {
        this.data = data ?? throw new ArgumentNullException(nameof(data));
        this.memory = memory ?? throw new ArgumentNullException(nameof(memory));
    }

    private int B(int address) => memory.ReadByte(address);
    private int W(int address) => memory.ReadWord(address);
    private void B(int address, int value) => memory.WriteByte(address, value);
    private void W(int address, int value) => memory.WriteWord(address, value);
    private int Active => (B(0x14C2) & 1) == 0 ? 0x1400 : 0x1440;
    private int Clock => B(0x51);

    // 05:F9B0: remembered lanes run in reverse order; several share destination 03E0.
    public OriginalPaletteTick ExecuteTick()
    {
        var copies = new List<OriginalPaletteCopy>();
        for (var lane = 3; lane >= 0; lane--)
        {
            var tier = B(0x1502 + lane);
            if (tier == 0) continue;
            W(4, 0x200 + lane * 0x40); W(0x10, 0x40);
            var copy = Select(tier, lane);
            if (copy is null) continue;
            W(4, copy.Destination); W(0x10, copy.Length);
            W(0, copy.Source & 65535); B(2, copy.Source >> 16); B(6, 0);
            for (var i = 0; i < copy.Length; i++)
            {
                var address = copy.Source + i;
                var value = (address & 0xFFFF) < 0x2000 && ((address >> 16) & 0x7F) < 0x40
                    ? B(address & 0x1FFF) : data.ReadByte(address);
                B(copy.Destination + i, value);
            }
            B(0x715, B(0x715) + 1); copies.Add(copy);
        }
        var background = B(0xB0) & 0x0E;
        if (background != 0)
        {
            var offset = (background & 8) != 0 ? 0xC0 : (background & 4) != 0 ? 0x80 : 0x40;
            W(0x200, W(0x200 + offset));
        }
        var flash = B(0x153D);
        if (flash != 0)
        {
            var color = 0xFFFF;
            if (flash != 0xFF)
            {
                B(0x153D, flash - 1);
                if ((Clock & 4) != 0) color = 0xCCCC;
            }
            for (var offset = 0x240; offset < 0x300; offset += 2) W(offset, color);
            W(0x200, color); B(0x715, B(0x715) + 1);
        }
        return new(copies, background != 0, flash != 0);
    }

    private int Selector()
    {
        if (B(Active + 0x12) == 0x29) return 0x22;
        if (B(Active + 0x20) is 0x4B or 0x4F) return 0;
        return data.ReadByte(0x1D95CD + B(Active + 0x34));
    }

    private OriginalPaletteCopy? Select(int tier, int lane)
    {
        if (tier >= 156) throw new InvalidDataException($"Invalid remembered palette tier ${tier:X2}.");
        var handler = data.ReadWord(0x05FA51 + tier * 2);
        var destination = 0x200 + lane * 0x40;
        var length = 0x40;
        OriginalPaletteCopy Copy(int source) => new(tier, lane, handler, source, destination, length);
        int GroupPalette(int baseAddress, int selector, int phase) => 0x100000 | (baseAddress + ((selector & 0x30) << 1) + phase);
        int LookupPalette(int block, int phase) => 0x100000 | (data.ReadWord(0x05FCF1 + block + (Selector() & 3) * 2) + phase);
        switch (handler)
        {
            case 0xFB89: case 0xFBF2: return null;
            case 0xFB8C: destination = 0x3E0; length = 0x20; return Copy(0x108ACD);
            case 0xFB91: destination = 0x3E0; length = 0x20; return Copy(0x108ABD);
            case 0xFB9E: return Copy(0x08EE00);
            case 0xFBA4: return Copy(0x08EE08);
            case 0xFBAA: case 0xFBB2: return Copy(0x08EE00 + ((Clock & 4) << 1));
            case 0xFBBA: return Copy(0x05FBDE + (B(Active + 0x1B) == 6 ? 4 : Selector() & 3) * 4);
            case 0xFBF5: return Copy(0x108A5D);
            case 0xFBFB: return Copy(((B(0x1E7) & 1) != 0 ? 0x1087DD : 0x1087FD) + ((Clock & 6) << 2));
            case 0xFC09: return Copy(0x1087BD + ((Clock & 6) << 2));
            case 0xFC11:
                destination = 0x3E0; length = 0x20;
                return Copy(GroupPalette(0x89FD, B(0xB7) == 0x48 ? 0x20 : Selector(), (Clock % 3) * 8));
            case 0xFC1A:
                destination = 0x3E0; length = 0x20;
                return Copy(GroupPalette(0x89FD, Selector(), (Clock % 3) * 8));
            case 0xFC24:
                destination = 0x3E0; length = 0x20;
                return Copy(GroupPalette(0x89FD, B(Active + 0x20) == 0x2B ? 0x10 : 0, (Clock % 3) * 8));
            case 0xFC36:
                destination = 0x3E0; length = 0x20;
                return Copy(GroupPalette(0x89FD, 0x20, (Clock % 3) * 8));
            case 0xFC43: return Copy(GroupPalette(0x88FD, Selector(), (Clock & 4) << 1));
            case 0xFC59: return Copy(GroupPalette(0x897D, Selector(), (Clock & 4) << 1));
            case 0xFC6F:
                // FA3D sets Y=0040 before dispatch; this early RTS returns A=0, Y=0040.
                // This is a WRAM-mirror copy, not an FF/no-copy return.
                if ((B(0xB0) & 2) == 0) return Copy(0x40);
                goto case 0xFC76;
            case 0xFC76: return Copy(GroupPalette(0x89FD, Selector(), (Clock % 3) * 8));
            case 0xFC8C: case 0xFC91:
                destination = 0x3E0; length = 0x20;
                return Copy((B(0x1E7) & 1) == 0 ? 0x108A7D : 0x108A9D);
            case 0xFCAA: return Copy(LookupPalette(0, (Clock & 4) << 4));
            case 0xFCB3: return Copy(LookupPalette(8, (Clock & 6) << 2));
            case 0xFCBC:
                var phase = Clock & 12;
                return Copy(LookupPalette(16, (phase == 4 ? phase : phase ^ 8) << 3));
            case 0xFCC5: return Copy(LookupPalette(24, (Clock & 4) << 4));
            case 0xFCCE: return Copy(LookupPalette(32, (Clock & 6) << 2));
            default: throw new NotSupportedException($"Original palette tier ${tier:X2} targets invalid handler $05:{handler:X4}.");
        }
    }
}

public sealed record OriginalPaletteCopy(int Tier, int Lane, int Handler, int Source, int Destination, int Length);
public sealed record OriginalPaletteTick(IReadOnlyList<OriginalPaletteCopy> Copies, bool BackgroundUpdated, bool Flashed);
