using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

// A non-null message represents A907's nonlocal return out of A435, not ordinary fallthrough.
internal sealed class OriginalBattleSkillApplication(OriginalEffectData data, EffectVmMemory memory, Action<int> knockOut, OriginalDivisionRegisters? division)
{
    private int B(int a) => memory.ReadByte(a);
    private void B(int a, int v) => memory.WriteByte(a, v);
    private int W(int a) => memory.ReadWord(a);
    private void W(int a, int v) => memory.WriteWord(a, v);
    private int Active => (B(0x14C2) & 1) == 0 ? 0x1400 : 0x1440;
    private int Opposing => Active ^ 0x40;
    private bool Strong => B(0x14CC) != 0 && B(0x14CD) >= 2;
    private int Exit(int flags, int message) { W(0x1527, flags); return message; }
    private int Packed(int flags, int messages) => Exit(flags, Strong ? messages >> 8 : messages & 255);

    public int? Apply()
    {
        var effect = B(0xB7);
        if (effect is 0x23 or 0x3E)
        {
            if (B(0x152C) != 0) { B(0, B(0x152C)); Status(1); }
            return Packed(0x80, 0x0B0C);
        }
        if (effect == 0x2A) { B(0xB6, 4); return Exit(0x40, B(Active + 1) == 0x37 ? 0x3E : 65535); }
        if (effect == 0x5F) { B(0xB6, 5); W(Active + 5, 0); return Packed(0x40, 0x4D4D); }
        if (effect is 0x36 or 0x37 || effect == 0x5E && B(Active + 1) == 0x21) { W(0x1527, 0x20); return null; }
        // A5EE branches to the RTS at A5F6 when the active identity is not 21.
        if (effect == 0x5E) return null;
        switch (effect)
        {
            case 0x39:
                if (B(0x152C) != 0) { B(0, 1); Status(2); }
                return Packed(0x10, 0x210C);
            case 0x5A: case 0x3D:
                B(Active + 1, B(Active + 0x20)); W(0x17EA, W(Active + 7)); B(0x17EC, B(Active + 9)); W(0x17ED, 10);
                new OriginalBattleArithmetic(memory).Multiply24By16();
                W(Active + 7, W(0x17EF)); B(Active + 9, B(0x17F1)); B(0xB6, (B(0x14C2) & 1) + 3);
                return Exit(8, 0x26);
            case 0x41:
                B(0, (B(0x2F) & 3) == 0 ? 2 : 1); Status(4); return Exit(4, 0x30);
            case 0x44: return Exit(0, 0x50);
            case 0x4D:
                if (B(0x15F1) >= 128)
                {
                    knockOut(Active); new OriginalBattlePortrait(data, memory).RefreshLeft(); B(0xB6, 4);
                    return Exit(1, 0x14B);
                }
                if (Strong) B(0xB6, 2);
                return Packed(1, 0x3A04);
            case 0x4E:
                if (Strong)
                {
                    W(0x14CF, W(Opposing + 3) >> 2); W(Opposing + 3, W(Opposing + 3) - W(0x14CF));
                    W(Active + 3, W(Active + 3) + W(0x14CF)); B(0x14D1, 0);
                }
                return Packed(0, 0x5404);
            case 0x4B:
                BoostPower(); B(0xB6, 4); return Exit(0, 65535);
            case 0x40:
                for (var offset = 0; offset < 0x120; offset += 32) B(0xB18 + offset, B(0xB18 + offset) | 0x70);
                for (var offset = 0; offset < 0xA0; offset += 32) B(0xE18 + offset, B(0xE18 + offset) | 0x70);
                B(Opposing + 0x18, B(Opposing + 0x18) | 0x70); return null;
            case 0x2B:
                var mask = data.ReadWord(0x05A988 + (B(0x14C3) >> 4));
                if ((W(0x152A) & mask) == 0)
                {
                    W(0x152A, W(0x152A) | mask); B(0, B(Opposing + 0x17) >> 1);
                    B(Opposing + 0x17, B(0) + (B(0) >> 1));
                }
                return null;
            case 0x4C:
                if (!Strong) return null;
                W(0, B(0x14CD) == 2 ? 0 : 8);
                var divisor = data.ReadByte(0x05A99A + ((B(0x2F) & 7) | B(0)));
                if (division is null) throw new NotSupportedException("Ki drain requires the retained hardware dividend from before A4C application.");
                // A80E starts division before A816 writes the next dividend. Do not swap these writes.
                division.Write(0x4206, divisor);
                division.Write(0x4204, (byte)W(Opposing + 12)); division.Write(0x4205, (byte)(W(Opposing + 12) >> 8));
                var amount = division.Quotient;
                amount = Math.Min(amount, W(Opposing + 5)); W(0, amount); W(Opposing + 5, W(Opposing + 5) - amount);
                if (B(0) == 0) { B(0x14CD, 1); return null; }
                B(2, 0); new OriginalBattleResultNumber(memory).FormatValue(W(0)); return 0x53;
            case 0x50:
                if (B(0x14CC) == 0) B(0x14CD, 0);
                else { B(0, (B(0x2F) & 1) + 1); Status(8); B(0x14CD, 2); }
                return Packed(2, 0x210C);
            case 0x52:
                B(0xB6, 3); B(Active + 1, 0x3A); B(0xC36, 0x80); return Exit(0, 65535);
            case 0x54:
                if ((B(0xC37) & 0x40) != 0) { B(0xC37, 0); return null; }
                goto case 0x59;
            case 0x55: B(0xC37, 0); return null;
            case 0x59:
                B(0xB6, 3); B(0xC37, B(0xC37) + 1); return Exit(0, 65535);
            case 0x51: B(0x1527, 0x20); goto case 0x32;
            case 0x32: case 0x56: B(0x1528, 0x80); return null;
            case 0x5B:
                B(0x14E8, B(0x14E8) + 1); B(0xB6, 2); return Exit(0, 0x44);
            default: return null;
        }
    }

    // A90D/A93D: history is replaced by the current status bit, not accumulated with OR.
    private void Status(int flag)
    {
        B(1, flag); var enemy = (B(0x14C2) & 1) == 0;
        W(0x10, enemy ? 9 : 0); var index = (W(enemy ? 0x14C5 : 0x14C3) >> 5) + W(0x10);
        var value = (B(0x152D + index) & flag) == 0 ? B(0) | 0x80 : Math.Min(255, (B(Opposing + 0x19) | 0x80) + B(0));
        B(Opposing + 0x19, value); B(0x152D + index, flag);
    }

    private void BoostPower()
    {
        var mask = data.ReadByte(0x05A988 + (B(0x14C5) >> 4));
        if ((B(0x1529) & mask) != 0) return;
        B(0x1529, B(0x1529) | mask);
        var power = memory.ReadLong(Active + 7); var increment = power >> (B(Active + 1) == 0x2F ? 2 : 1);
        W(0, increment); B(2, increment >> 16);
        var result = Math.Min(0xFFFFFF, power + increment); W(Active + 7, result); B(Active + 9, result >> 16);
    }
}
