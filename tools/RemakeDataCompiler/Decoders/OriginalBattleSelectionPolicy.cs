using DbzLotss.RemakeCore.Battle.Power;
using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

internal sealed class OriginalBattleSelectionPolicy(OriginalEffectData data, EffectVmMemory memory, Action<int, byte>? division = null)
{
    private int B(int a) => memory.ReadByte(a & 65535);
    private void B(int a, int v) => memory.WriteByte(a & 65535, v);
    private int W(int a) => memory.ReadWord(a & 65535);
    private void W(int a, int v) => memory.WriteWord(a & 65535, v);
    private void Advance() => W(0x2F, CardSetupGenerator.AdvanceRng((ushort)W(0x2F)));

    // 05:B20E returns a side-relative Y, with update counts rather than boolean scratch flags.
    public int SelectPriority()
    {
        W(0, 0); W(2, 0); W(4, 0); var selected = 0;
        bool Better(int actor)
        {
            foreach (var pair in new[] { (0x14, 0), (0x15, 1), (0x0E, 2) })
                if (B(actor + pair.Item1) != B(pair.Item2)) return B(actor + pair.Item1) > B(pair.Item2);
            Advance(); return (B(0x2F) & 0x40) != 0;
        }
        void Select(int actor, int offset, bool enemy)
        {
            B(0, B(actor + 0x14)); B(1, B(actor + 0x15)); B(2, B(actor + 0x0E)); selected = offset;
            if (enemy) B(3, B(3) + 1); B(4, B(4) + 1);
        }
        for (var offset = 0; offset < 0x120; offset += 32)
        {
            var actor = 0xB00 + offset;
            if ((B(actor) & 0x40) == 0 || B(actor + 0x18) < 128) continue;
            B(5, B(5) + 1);
            if (B(actor + 0x18) < 0xF0 && Better(actor)) Select(actor, offset, false);
        }
        if (B(5) == 0) return selected;
        for (var offset = 0; offset < 0xA0; offset += 32)
        {
            var actor = 0xE00 + offset;
            if ((B(actor) & 0x40) != 0 && (B(actor + 0x18) & 0x70) < 0x70 && Better(actor)) Select(actor, offset, true);
        }
        return selected;
    }

    public int SelectTarget(int identity)
    {
        Advance(); var packed = data.ReadByte(0x0D8370 + identity);
        var policy = ((B(0x2F) & 0x40) != 0 ? packed >> 4 : packed) & 15;
        B(0x10, policy); B(0, 0); B(1, 0); B(2, 0); B(0x11, 0);
        var targetBase = (B(0x14C2) & 1) != 0 ? 0xB00 : 0xE00;
        bool Eligible(int a) => (B(a) & 0x40) != 0 && (a >= 0xE00 || B(a + 0x18) >= 128);
        var limit = targetBase == 0xB00 ? 0xC20 : 0xEA0;
        int Count() => new OriginalBattleRoster(data, memory).CountEligible(0, targetBase);
        void PickOrdinal()
        {
            B(0x13, 0);
            for (var a = targetBase; a < limit; a += 32)
            {
                if (Eligible(a))
                {
                    if (B(0x10) == B(0x13)) return;
                    B(0x13, B(0x13) + 1);
                }
                B(0x11, B(0x11) + 1);
            }
            throw new InvalidDataException("Original target ordinal cannot be reached in this roster.");
        }
        void Random()
        {
            var count = Count(); if (count == 0) throw new InvalidDataException("Original target policy has no eligible slots.");
            Advance(); division?.Invoke(0x4204, (byte)B(0x2F)); division?.Invoke(0x4205, 0); division?.Invoke(0x4206, (byte)count);
            B(0x10, B(0x2F) % count); PickOrdinal();
        }
        void Extreme(bool power, bool minimum, bool initialize = true)
        {
            if (initialize)
            {
                B(8, minimum ? 255 : 0); B(9, minimum ? 255 : 0);
                if (power) B(0xA, minimum ? 255 : 0); B(0xB, minimum ? 255 : 0);
            }
            B(0x10, 0);
            for (var a = targetBase; a < limit; a += 32)
            {
                if (Eligible(a))
                {
                    var value = power ? memory.ReadLong(a + 7) : W(a + 2);
                    var best = power ? memory.ReadLong(8) : W(8);
                    if (power) W(0xE, (value & 65535) - W(8));
                    if (minimum ? value < best : value > best)
                    {
                        W(8, value); if (power) B(0xA, value >> 16); B(0x11, B(0x10));
                    }
                }
                B(0x10, B(0x10) + 1);
            }
        }
        switch (policy)
        {
            case 0: case 1: case 3: case 6: Random(); break;
            case 2:
                var count = Count(); Advance(); var table = 0x05B3E5 + count * 8; B(0x10, 0);
                while ((B(0x2F) & 31) >= data.ReadByte(table++))
                {
                    B(0x10, B(0x10) + 1);
                    if (B(0x10) >= count) throw new InvalidDataException("Original weighted target table has no reachable ordinal.");
                }
                PickOrdinal(); break;
            case 4: Extreme(false, false); break;
            case 7: Extreme(false, true); break;
            case 5: Extreme(true, false); break;
            case 8: Extreme(true, true); break;
            case 9: case 10:
                if (targetBase == 0xB00)
                {
                    B(0, policy == 9 ? 0 : 9); var found = false;
                    for (var a = targetBase; a < limit; a += 32)
                    {
                        if (Eligible(a))
                        {
                            var attribute = data.ReadByte(0x0D8200 + (B(a + 1) & 127));
                            if ((attribute & 127) == B(0))
                            {
                                if (B(0) == 9 && attribute < 128) break;
                                found = true; break;
                            }
                        }
                        B(0x11, B(0x11) + 1);
                    }
                    if (found) break;
                    B(0, 0);
                }
                Random(); break;
            case 11:
                var actor = 0x1400;
                if (targetBase == 0xB00)
                {
                    if (B(0x1452) != 0x2E) { Random(); break; }
                    if (B(0x1454) == 9) break;
                    B(0x11, 255); W(8, W(0x1447)); B(0xA, B(0x1449)); B(0xB, 0);
                    Extreme(true, false, false);
                    if (B(0x11) != 255) break;
                    actor = 0x1440;
                }
                B(actor + 0x12, B(actor + 0x16) != 5 ? 0 : B(actor + 0x14) < 4 ? 2 : B(actor + 0x14) < 7 ? 3 : 10);
                Random(); break;
            default: throw new NotSupportedException($"Original target policy {policy:X} has an unmapped dispatch target.");
        }
        return B(0x11);
    }
}
