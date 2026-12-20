using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

/// <summary>Independent translation of 03:F5FA through F79F, after actor drawing.</summary>
internal static class OriginalNamekCaveBoulder
{
    internal static void Tick(EffectVmMemory m, Action<int, int>? port = null)
    {
        int B(int a) => m.ReadByte(a);
        int W(int a) => m.ReadWord(a);
        void Set(int a, int v) => m.WriteByte(a, v);
        void Word(int a, int v) => m.WriteWord(a, v);
        var phase = B(0x1DA);
        if (phase > 3) throw new InvalidDataException("Invalid original cave boulder phase.");
        Word(0x2A, 0xF5FF); Set(0x2C, 3);
        Word(0x2D, new[] { 0xF608, 0xF612, 0xF6A6, 0xF70B }[phase]);
        void Move()
        {
            Set(0x1677, ((B(0x4F) >> 2) & 3) | 128);
            Set(0x164E, 0); Set(0x164F, 0);
            Word(0x164D, W(0x164D) + W(0x164B));
            Word(0x1675, W(0x1675) + W(0x164E));
        }
        void Blink() => Set(0x167E, 64); // ASL four times, AND01: always zero.
        void Complete()
        {
            Set(0x1BC, B(0x1BC) & 0xEF); Set(0x25, 0);
            Set(0x1671, 0); Set(0x1678, 0); Set(0x172, B(0x172) | 16);
        }
        switch (phase)
        {
            case 0:
                Word(0x164B, 384); Set(0x1DA, B(0x1DA) + 1); break;
            case 1:
                port?.Invoke(0x2132, 0xE0);
                Word(4, 28); Word(6, 28); Word(0x14, 56); Word(0x16, 56);
                if (((W(0x1673) - W(0x1A2) + W(4)) & 65535) < W(0x14) &&
                    ((W(0x1675) - W(0x1A4) + W(6)) & 65535) < W(0x16))
                {
                    Set(0x1BC, B(0x1BC) | 16); Set(0x1678, 0xB9);
                    Word(0x167A, W(0x1A2)); Word(0x167C, W(0x1A4)); Set(0x167E, 64); Set(0x1DA, 2);
                    for (var slot = 0; slot < 9; slot++)
                    {
                        var a = 0xB00 + slot * 32;
                        if (B(a) < 128 || B(a + 28) == 12) continue;
                        Word(0, W(a + 3) >> 2);
                        var hp = (W(a + 3) - W(0)) & 65535;
                        Word(a + 3, hp >= 32768 || hp < 6 ? 6 : hp);
                    }
                }
                Move();
                if ((B(0x1BC) & 16) != 0) break;
                if (W(0x1A4) < 1160) Set(0x172, B(0x172) | 16); // JSL F755, inside F745.
                if (((W(0x1A4) + 160) & 65535) < W(0x1675))
                {
                    if ((B(0x172) & 16) != 0) Complete();
                    else { Set(0x25, 0); Set(0x1DA, 0); }
                }
                break;
            case 2:
                var previousY = W(0x1675);
                Move(); Blink();
                if (((W(0x1A4) + 160) & 65535) < W(0x1675))
                {
                    Word(0x1675, previousY); Set(0x1DA, B(0x1DA) + 1); Set(0x1649, 1);
                    Set(0x1BC, B(0x1BC) & 0xEF); Set(0x1678, 0);
                }
                break;
            case 3:
                Blink(); Set(0x1649, B(0x1649) - 1);
                if (B(0x1649) < 128) break;
                Set(0x1649, 0); Set(0x1DA, 0);
                if (W(0x1A4) < 1160) { Complete(); break; }
                if (W(0x1A4) >= 1280) { Set(0x25, 0); break; }
                if (W(0x1A4) >= 1152) { Word(0x1673, 1408); Word(0x1675, 1024); }
                break;
            default: throw new InvalidDataException("Invalid original cave boulder phase.");
        }
    }
}
