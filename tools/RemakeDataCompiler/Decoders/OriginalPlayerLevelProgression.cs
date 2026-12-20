using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

internal sealed class OriginalPlayerLevelProgression(OriginalEffectData data, EffectVmMemory memory, Action<byte, byte> multiply)
{
    private int B(int a) => memory.ReadByte(a);
    private void B(int a, int v) => memory.WriteByte(a, v);
    private int W(int a) => memory.ReadWord(a);
    private void W(int a, int v) => memory.WriteWord(a, v);
    private int Row(int actor, int level)
    {
        B(2, 2); W(0, data.ReadWord(0x02C13B + B(actor + 0x1C) * 2));
        multiply((byte)level, 11); return 0x020000 + W(0) + level * 11;
    }

    // 05:C93A seeds the next experience threshold and increments the displayed level.
    public void SeedNextThreshold(int actor)
    {
        var row = Row(actor, B(actor + 2));
        B(actor + 15, data.ReadByte(row + 3)); W(actor + 16, data.ReadWord(row + 4)); B(actor + 2, B(actor + 2) + 1);
    }

    // 03:851B is a scripted level grant, not XP evaluation or player construction.
    public void GrantLevels(int actor)
    {
        var identity = B(actor + 28); var cap = data.ReadByte(0x03850E + identity);
        if (cap == 0) return;
        B(0, cap); if (cap <= B(actor + 2)) return;
        B(0x10, B(actor + 2) + B(0x10)); B(0, cap + 1);
        // The BCC skips both LDA and DEC: below the cap, the parameter grants N+1 levels.
        var end = (B(0x10) + 1) & 255;
        B(0x10, end < B(0) ? end : B(0) - 1);
        B(actor + 2, B(actor + 2) + 1);
        for (var count = 0; count < 256; count++)
        {
            var row = Row(actor, (B(actor + 2) - 1) & 255);
            var power = memory.ReadLong(actor + 7) + data.ReadWord(row) + (data.ReadByte(row + 2) << 16);
            W(actor + 7, power); B(actor + 9, power >> 16);
            W(actor + 12, W(actor + 12) + data.ReadWord(row + 8)); W(actor + 5, W(actor + 12));
            if (B(actor + 2) >= B(0x10)) break;
            B(actor + 2, B(actor + 2) + 1);
        }
        if (identity == 7 && B(actor + 2) < 17) B(actor + 2, 17);
        var final = Row(actor, (B(actor + 2) - 1) & 255);
        W(actor + 15, data.ReadWord(final + 3)); B(actor + 17, data.ReadByte(final + 5));
        W(actor + 10, data.ReadWord(final + 6)); W(actor + 3, W(actor + 10));
        B(actor + 14, data.ReadByte(final + 10));
    }

    // 03:841E retains the signed high-byte subtraction used by the original XP test.
    public void ApplyExperience(int actor)
    {
        var identity = B(actor + 0x1C); var cap = data.ReadByte(0x03850E + identity);
        if (cap == 0) return;
        B(0, cap); if (cap <= B(actor + 2)) return;
        B(0x1F, 0); if (identity is 8 or 9 or 10 or 12 || (B(actor) & 0x40) == 0) return;
        for (var guard = 0; guard < 256; guard++)
        {
            if (identity == 7 && B(actor + 2) < 17) B(actor + 2, 17);
            var row = Row(actor, B(actor + 2));
            var low = data.ReadWord(row + 3) - W(actor + 15); W(0x10, low);
            var high = (data.ReadByte(row + 5) - B(actor + 17) - (low < 0 ? 1 : 0)) & 255;
            if (high < 128 && (high != 0 || W(0x10) != 0)) return;
            B(0x72, B(actor + 2) + 1); if (cap < B(0x72)) return;
            B(actor + 2, B(0x72));
            if (identity == 7 && B(actor + 2) < 17) B(actor + 2, 17);
            row = Row(actor, (B(actor + 2) - 1) & 255);
            var power = memory.ReadLong(actor + 7) + data.ReadWord(row) + (data.ReadByte(row + 2) << 16);
            W(actor + 7, power); B(actor + 9, power >> 16);
            W(actor + 10, data.ReadWord(row + 6)); W(actor + 12, W(actor + 12) + data.ReadWord(row + 8));
            B(actor + 14, data.ReadByte(row + 10));
            if (identity >= 8 && identity != 11) LoadFixedBattler(actor, identity);
            B(0x1F, 128); W(actor + 3, W(actor + 10)); W(actor + 5, W(actor + 12));
        }
        throw new InvalidDataException("Original experience loop did not terminate within the byte-level range.");
    }

    private void LoadFixedBattler(int actor, int identity)
    {
        var index = (identity + 0x1A) & 255; multiply((byte)index, 14); var row = 0x02B214 + index * 14;
        W(actor + 10, data.ReadWord(row + 2)); W(actor + 3, W(actor + 10));
        W(actor + 12, data.ReadWord(row + 7)); W(actor + 5, W(actor + 12));
        W(actor + 7, data.ReadWord(row + 4)); B(actor + 9, data.ReadByte(row + 6));
        B(actor + 14, data.ReadByte(row + 10)); B(actor + 0x17, data.ReadByte(row + 9));
        B(actor + 2, data.ReadByte(row + 1)); B(actor + 0x1B, data.ReadByte(row)); B(actor, 0xC0);
    }
}
