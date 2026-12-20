using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

internal sealed class OriginalBattleSkillSetup(OriginalEffectData data, EffectVmMemory memory, Action<byte, byte>? multiplication = null, Action<int, byte>? division = null)
{
    private int B(int a) => memory.ReadByte(a);
    private void B(int a, int v) => memory.WriteByte(a, v);
    private int W(int a) => memory.ReadWord(a);
    private void W(int a, int v) => memory.WriteWord(a, v);
    private int Active => (B(0x14C2) & 1) == 0 ? 0x1400 : 0x1440;

    // 05:899C. Skill-specific setup is applied after the ordinary calculation.
    public void CalculateImmediateResult()
    {
        B(0x14CC, new OriginalBattleHitCalculation(data, memory).Calculate());
        if (B(0x14CC) == 0) B(0x14D3, 1);
        new OriginalBattleDamageCalculation(data, memory, multiplication, division).Calculate();
        ApplySkillResult();
        var flags = data.ReadByte(0x1D8FAB + B(Active + 0x12));
        if ((flags & 4) != 0) B(0x14CC, 1);
        if (B(0x14CD) == 0 && (flags & 0x20) == 0) { B(0x10, 1); B(0x14CD, 1); }
    }

    // 05:A291. These are result setup rules, before HP/status application.
    private void ApplySkillResult()
    {
        switch (B(0xB7))
        {
            case 0x23: case 0x3E: case 0x39:
                W(0, new OriginalBattleHitCalculation(data, memory).ComparePower() ? 0 : 4);
                B(0x152C, data.ReadByte(0x05A980 + ((B(0x2F) & 3) | B(0))));
                B(0x14CC, B(0x152C) == 0 ? 0 : 2); B(0x14CD, B(0x14CC));
                break;
            case 0x4D: PrepareBodySwitch(); break;
            case 0x4E:
                if ((W((Active ^ 0x40) + 3) >> 2) == 0) B(0x14CD, 1);
                break;
            case 0x44: BoostEnemyDefense(); break;
            case 0x28:
                if (B(0x14E8) == 2) { B(0x14CC, 3); B(0x14CD, 3); W(0x14CF, 65535); }
                // A3AE compares the staged byte still in A on this fallthrough, not B7 again.
                else if (B(0x14E8) == 0x40 && (B(0x14CC) == 0 || B(0x14CD) < 2)) { B(0x14CC, 1); B(0x14CD, 1); }
                break;
            case 0x40:
                if (B(0x14CC) == 0 || B(0x14CD) < 2) { B(0x14CC, 1); B(0x14CD, 1); }
                break;
        }
    }

    internal void PrepareBodySwitch()
    {
        if (B(0x15F1) != 0)
        {
            var source = W(0x15F2); var saved = B(0xB1B + source);
            B(0xB1B + source, B(0x145B)); B(0x145B, saved);
            B(0x10, 13);
            for (var i = 0; i < 14; i++)
            {
                saved = B(0xB00 + source + i); B(0xB00 + source + i, B(0x1440 + i)); B(0x1440 + i, saved);
                B(0x10, B(0x10) - 1);
            }
        }
        B(0x15F1, 0);
        if (B(0xEA3) == 0x51) { B(0x14CC, 3); B(0x14CD, 3); B(0x15F1, 1); return; }
        B(0x11, 0x18); var remaining = B(0x1B2); var match = -1;
        if (remaining != 0)
        {
            B(0x10, remaining);
            for (var i = 0; i < remaining; i++)
            {
                if (B(0x100 + i * 2) == 0x18) { match = i * 2; break; }
                B(0x10, B(0x10) - 1);
            }
        }
        if (match >= 0)
        {
            B(0x101 + match, 0);
            // 01:C639 shifts one record at each empty quantity, including the parallel item metadata.
            for (var i = 0; i < 0x30; i += 2)
            {
                if (B(0x101 + i) != 0) continue;
                W(0x100 + i, W(0x102 + i)); W(0x102 + i, 0);
                W(0x2BA0 + i, W(0x2BA2 + i)); W(0x2BA2 + i, 0);
            }
            B(0x1B2, B(0x1B2) - 1); if (B(0x1B2) >= 128) B(0x1B2, 0);
            B(0x15F1, 0x80); B(0x14CC, 0);
        }
        else if (B(0x14CC) != 0 && B(0x14CD) >= 2) B(0x15F1, 1);
    }

    private void BoostEnemyDefense()
    {
        for (var attempts = 0; attempts < 65536; attempts++)
        {
            W(0x2F, W(0x2F) * 5 + 17); var index = B(0x2F) & 7;
            if (index >= 5 || (B(0xE00 + index * 32) & 0x40) == 0) continue;
            var offset = index * 32;
            B(0xE17 + offset, Math.Min(255, B(0xE17 + offset) + 20));
            B(0x14D5, B(0xE01 + offset)); B(0x1420, B(0x14D5)); B(0x14D6, offset == W(0x14C5) ? 1 : 0);
            new OriginalBattlePortrait(data, memory).RefreshLeft(); B(0x153B, 0); return;
        }
        throw new InvalidDataException("Original defense-boost selection has no eligible enemy in a complete RNG cycle.");
    }
}
