using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

internal sealed class OriginalBattleSelectionHud(OriginalEffectData data, EffectVmMemory memory)
{
    private int B(int a) => memory.ReadByte(a);
    private void B(int a, int v) => memory.WriteByte(a, v);
    private int W(int a) => memory.ReadWord(a);
    private void W(int a, int v) => memory.WriteWord(a, v);

    // 1D:83EC, 83A9, 8453 and 84E8, in the original selection-stage order.
    public void Draw()
    {
        Favorite(B(0x141B), 0x144); Favorite(B(0x145B), 0x174);
        B(0x140, 0); W(0x143, W(0x1414)); B(0x145, B(0x1416));
        B(0x146, 0); W(0x149, W(0x1454)); B(0x14B, B(0x1456));
        Values(0x1400, 0x308C);
        if (B(0x1AE) >= 128) Values(0x1440, 0x30A6);
        else
        {
            var offset = W(0x14C5); W(0x22, offset); var actor = 0xE00 + offset;
            var max = W(actor + 10); var hp = W(actor + 3);
            W(actor + 10, W(0x144A)); W(actor + 3, W(0x1443)); W(0x20, 0xA6);
            try { Gauge(actor); }
            finally { W(actor + 3, hp); W(actor + 10, max); }
        }
    }

    private void Favorite(int favorite, int x)
    {
        var tile = data.ReadWord(0x1D8445 + favorite * 2);
        W(0x3002 + x, tile); W(0x3004 + x, tile + 1); W(0x3042 + x, tile + 14); W(0x3044 + x, tile + 15);
        W(0x3000 + x, 0xD17); W(0x3006 + x, 0xC95); W(0x3040 + x, 0xCA2); W(0x3046 + x, 0xD18);
    }

    private void Values(int actor, int destination)
    {
        Digits(W(actor + 3), destination); Digits(W(actor + 5), destination + 0x80); Digits(memory.ReadLong(actor + 7), destination + 0x100);
        W(destination + 0x40, 0x8D); W(destination + 0x42, 0x8E); W(destination + 0xC0, 0x8C); W(destination + 0xC2, 0x8B);
    }

    private void Digits(int value, int destination)
    {
        W(0, value); B(2, value >> 16); W(0x10, destination); B(0x12, 0x7E);
        new OriginalBattleResultNumber(memory).FormatDigits(value);
        var digit = 7; while (digit > 0 && B(0xD6C + digit) == 0x80) digit--;
        var position = 0;
        for (; digit >= 0; digit--, position += 2) W(destination + position, 0x0400 | B(0xD6C + digit));
        for (; position < 14; position += 2) W(destination + position, 1);
    }

    // 01:AFE4 computes a truncated fixed-point gauge, not simply hp/maxHp*32.
    internal void DrawGauge(int actor) => Gauge(actor);

    private void Gauge(int actor)
    {
        var arithmetic = new OriginalBattleArithmetic(memory);
        W(1, W(actor + 10)); W(3, 32); B(0, 0); arithmetic.Divide24By16();
        W(3, W(0)); W(1, W(actor + 3)); B(0, 0);
        if (B(2) == 0 && W(0) < W(3)) W(0, 1);
        else
        {
            arithmetic.Divide24By16();
            if (W(actor + 3) < W(actor + 10) && W(0) >= 32) W(0, 31);
        }
        var destination = 0x3000 + W(0x20);
        for (var i = 0; i < 4; i++)
        {
            int tile;
            if (B(0) >= 8)
            {
                var remaining = (B(0) - 8) & 255; B(0, remaining >= 128 ? 0 : remaining); tile = 0x54;
            }
            else { B(2, B(0) & 7); B(0, 0); B(1, 0); tile = 0x5C - B(2); }
            B(0x10, tile); B(0x11, 0x21); W(destination + i * 2, W(0x10));
        }
    }
}
