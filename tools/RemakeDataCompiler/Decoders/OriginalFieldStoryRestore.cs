using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

internal sealed record OriginalFieldRestoreResource(byte Group, int? PaletteOffset = null);
internal sealed record OriginalFieldStoryRestoreResult(bool Supported, IReadOnlyList<OriginalFieldRestoreResource> Resources);

/// <summary>Story-specific state restoration around the ordinary field scene's metadata/audio setup.</summary>
internal sealed class OriginalFieldStoryRestore(OriginalEffectData data, EffectVmMemory memory)
{
    private readonly List<OriginalFieldRestoreResource> resources = [];

    // 03:F7F9, selected by 03:F7A4 for active overworld events, before 00:8DFA map metadata.
    public OriginalFieldStoryRestoreResult BeforeMapMetadata()
    {
        RequireMemory(); resources.Clear();
        if (B(0x1648) < 128 || B(0x1A1) >= 128) return Result(false);
        switch (B(0x1D8))
        {
            case 5:
                W(0x1AA, 360); W(0x1A2, 360); W(0x1A6, 232); W(0x33, 232);
                W(0x1AC, 300); W(0x1A4, 300); W(0x1A8, 180); W(0x35, 180); B(0xD59, 1); break;
            case 0x2E:
                if (B(0x1A0) == 0x10) Graphics(3);
                else if (B(0x1A3) == 3) { Graphics(9); Graphics(5); }
                else W(0x1A2, 0x780);
                break;
            case 0x33:
                B(0x10, 0x19); W(0x12, 3); B(0x11, data.ReadByte(0x039B9C));
                if ((B(0x173) & B(0x11)) != 0) B(0x1180, 0x87);
                break;
            case 0x34:
                switch (B(0x165F))
                {
                    case 1:
                        Increment(0x1AB); Increment(0x165F); W(0x1673, 0x378); W(0x167A, 0x388);
                        W(0x1675, 0x228); W(0x167C, 0x228); B(0x1671, 0x9D); B(0x1678, 0xA7);
                        B(0x167E, 0); B(0x167F, 0); break;
                    case 2: break; // Original stage two is an immediate RTL.
                    case 3:
                        if (B(0x15FA) < 128) break;
                        W(0x1673, 0x280); W(0x167A, 0x280); W(0x1675, 0x470); W(0x167C, 0x480);
                        B(0x1678, 0xA8); Increment(0x1AB); break;
                    case 4:
                        B(0x1671, 0xA9); B(0x1677, 0); W(0x1673, 0x780); W(0x1675, 0x360);
                        W(0x1A6, 0x700); W(0x33, 0x700); W(0x1AA, 0x780); W(0x1A2, 0x780);
                        W(0x1A8, 0x300); W(0x35, 0x300); W(0x1AC, 0x378); W(0x1A4, 0x378); break;
                    default: return Result(false); // Stage zero constructs actors from the party and needs its own owner.
                }
                break;
            case 0x38:
                if (B(0x1228) != 0x16) break;
                B(0x1228, 0); W(0x1A6, 0x840); W(0x1A8, 0x470); RestoreCoordinates();
                B(0x1D9, 0); B(0x1D2, 2); B(0x1E2, 2); Graphics(2); B(0xD59, 0); break;
            case 0x31:
                if ((B(0x174) & 2) != 0 && B(0x173) < 128) RestoreSavedObjects();
                break;
            case 0x32:
                if ((B(0x174) & 2) != 0 && (B(0x173) & 64) == 0) RestoreSavedObjects();
                break;
            case 0x3F:
                // FA3F's BEQ skips both JMP and RTL. Phase3 runs FA46's
                // actor lookup/growth, owned by the full source
                // field runner; this projection must not silently skip it.
                if (B(0x1661) == 3) return Result(false);
                break;
            // Script11 branches to its immediate RTL.
        }
        return Result(true);
    }

    // 03:D2F2 follows audio setup at 00:8CFB and precedes the final field fade-in.
    public OriginalFieldStoryRestoreResult AfterAudioSetup()
    {
        RequireMemory(); resources.Clear();
        if (B(0x1648) >= 128)
        {
            if (B(0x1D9) == 0x2C)
            {
                B(0x27, 5);
                if (B(0x164B) >= 128) return RestoreMapOrInterior();
                Increment(0x1A3);
            }
            if (B(0x1D8) == 0x48) { B(0x27, 5); B(0x1BC, 0xE1); return Result(true); }
        }
        return RestoreMapOrInterior();
    }

    private OriginalFieldStoryRestoreResult RestoreMapOrInterior()
    {
        if (B(0x1A1) >= 128)
        {
            if (B(0x1648) >= 128 && B(0x1D8) == 0x34) Increment(0x1A3);
            if (B(0x1BD) == 0x32 && (B(0x170) & 4) != 0) B(0x1186, 0x82);
            return Result(true);
        }
        var map = B(0x1A0);
        if (map == 5)
        {
            if ((B(0x173) & 32) != 0)
                for (var offset = 0; offset < 0x70; offset += 7)
                {
                    var id = B(0x1180 + offset) & 31;
                    if (id is >= 20 and < 24) B(0x1186 + offset, data.ReadByte(0x03D3B5 + id - 20));
                }
            // Both fallback branches re-enter the comparisons at D32B with retained A, not map ID.
            if (B(0x1D7) < 128) map = B(0x1D7);
            else
            {
                B(0x118D, 8); map = B(0x1665);
                if (map == 1)
                {
                    B(0x1665, 4); W(0x72C, 0xA2); B(0x71B, 128); B(0x72A, 0); B(0x725, 0);
                    B(0x27, 1); B(0xD5F, 3); Increment(0xD60); B(0xD66, 8); B(0xD67, 128); return Result(true);
                }
            }
            if (map == 9) return Result(true); // D32B is after the map-nine comparison.
        }
        switch (map)
        {
            case 9:
                if (B(0x1648) >= 128 && B(0x1D8) == 0x1A && B(0x164F) >= 128) B(0x1084, 0);
                break;
            case 0x0B:
                var value = B(0x1648) >= 128 ? B(0x1D8) : B(0x1648);
                if (B(0x1648) >= 128 && value == 0x1C)
                { W(0x1A2, 0xA88); W(0x1A4, 0xB40); B(0x1BC, 0xC1); B(0x1000, 0); B(0x1180, 0); B(0x27, 5); }
                else if (value == 0x34) { resources.Add(new(0x10, 0)); B(0x27, 5); }
                break;
            case 0x10:
                if (B(0x1648) < 128) break;
                if (B(0x1D8) == 0x2E) Increment(0x1A3);
                else if ((B(0x171) & 64) == 0)
                {
                    B(0x10, 0x36); var offset = 0;
                    while (offset < 0x70 && (B(0x1180 + offset) < 128 || (B(0x1180 + offset) & 63) != 0x36)) offset += 7;
                    B(0x1186 + offset, 0x82); // The original also writes at the end sentinel when no record matches.
                }
                break;
            case 0x16:
                if (B(0x1648) < 128) break;
                value = B(0x1D8);
                if (value == 0x35) { W(0x1A4, W(0x1A4) + 0xC0); B(0x27, 5); }
                else if (value == 0x37 && B(0x1228) == 0x1A)
                {
                    B(0x1D8, 0x3A); B(0x1648, 128); B(0x1228, 0); B(0x1D9, 0); W(0x1DC, 0);
                    Increment(0x1A3); B(0x27, 5);
                }
                break;
            case 0x18:
                if ((B(0x171) & 1) != 0) { B(0x1D3, 0x16); Graphics(0x16); }
                break;
        }
        return Result(true);
    }

    private void RestoreCoordinates()
    {
        W(0x33, W(0x1A6)); W(0x1A2, W(0x1A6) + 128); W(0x1AA, W(0x1A2));
        W(0x35, W(0x1A8)); W(0x1A4, W(0x1A8) + 120); W(0x1AC, W(0x1A4));
    }
    private void RestoreSavedObjects()
    {
        W(0x1182, W(0x2AE0)); W(0x1184, W(0x2AE2)); W(0x1189, W(0x2AE4)); W(0x118B, W(0x2AE6));
    }
    private void Graphics(byte group) => resources.Add(new(group));
    private OriginalFieldStoryRestoreResult Result(bool supported) => new(supported, resources.ToArray());
    private void RequireMemory() { if (memory.Bytes.Length != 0x20000) throw new ArgumentException("Story restoration requires full WRAM."); }
    private void Increment(int a) => B(a, B(a) + 1);
    private int B(int a) => memory.ReadByte(a);
    private void B(int a, int value) => memory.WriteByte(a, value);
    private int W(int a) => memory.ReadWord(a);
    private void W(int a, int value) => memory.WriteWord(a, value);
}
