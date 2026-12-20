using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

// 01:C30E and 01:C2AE. Current WRAM owns the timer, card records and animation phase.
internal sealed class OriginalPlanningCardAnimation(OriginalEffectData data, EffectVmMemory memory)
{
    private int B(int a) => memory.ReadByte(a);
    private void B(int a, int v) => memory.WriteByte(a, v);
    private int W(int a) => memory.ReadWord(a);
    private void W(int a, int v) => memory.WriteWord(a, v);

    internal void Advance()
    {
        Validate(); var phase = B(0xC3B);
        W(0x2A, 0xC313); B(0x2C, 1); W(0x2D, data.ReadWord(0x01C314 + phase * 2));
        switch (phase)
        {
            case 0:
                B(0xC39, 0); B(0, 8); B(0x59, B(0x59) + 1);
                if (B(0x59) >= 8) { B(0xC3B, B(0xC3B) + 1); B(0x59, 0); CompactOrRefill(); }
                break;
            case 1:
                W(0xC3C, data.ReadWord(0x01C35A + B(0xC39) * 2)); B(0xC3B, B(0xC3B) + 1); break;
            case 2:
                var index = Index(); B(0x140 + index, B(0x140 + index) & 0xDF);
                if (W(0x141 + index) == W(0xC3C)) { NextCard(); break; }
                var trailing = (W(0x141 + index) + 6) & 65535; W(0x141 + index, W(0x141 + index) - 2);
                new OriginalBattleHud(data, memory).DrawCard(index);
                W(0x10, trailing); B(0xF, 0x19); B(0, 0x39);
                OriginalHudResource.Draw(data, memory, 0x39, trailing, 0x19);
                new OriginalBattleMessageTiles(data, memory).QueueHud(); B(0xC3B, B(0xC3B) + 1); break;
            case 3:
                B(0xC3B, B(0xC3B) + 1); var current = Index(); W(0, W(0x141 + current));
                if (W(0xC3C) < W(0)) B(0xC3B, 1); break;
            case 4: NextCard(); break;
        }
    }

    private int Index() { B(0, B(0xC39) * 2); return (B(0xC39) * 6) & 255; }

    private void NextCard()
    {
        B(0xC39, B(0xC39) + 1); var index = Index();
        if (B(0x140 + index) < 128) { B(0xC3B, 1); return; }
        B(0xD68, 0); B(0xC3B, 0);
        if (B(0xC3E) < 128) return;
        B(0xC3E, 0);
        B(0xD5F, B(0x1D6) >= 128 ? 0x19 : (B(0x1D6) & 64) != 0 ? 0x1D :
            B(0xC42) != 0 && (B(0xC42) & 0x60) != 0x60 ? 0x17 : 0x11);
    }

    // The sentinel is part of the six-byte shift; a refill regenerates only flagged records.
    internal void CompactOrRefill()
    {
        if (memory.Bytes.Length != 0x20000) throw new ArgumentException("Card compaction requires full WRAM.");
        B(0x15E, 128);
        for (var index = 0; index < 30; index += 6)
        {
            if (B(0x140 + index) < 128) continue;
            if (B(0xC3E) >= 128)
            {
                new OriginalFieldCardDraw(data, memory).Draw(); B(0x145 + index, B(0x12)); W(0x143 + index, W(0x10));
                B(0x140 + index, 32); W(0x141 + index, 0x5F8);
            }
            else
            {
                for (var offset = 0; offset < 6; offset += 2) W(0x140 + index + offset, W(0x146 + index + offset));
                B(0x146 + index, 128);
            }
        }
    }

    internal void Validate()
    {
        if (memory.Bytes.Length != 0x20000 || B(0xC3B) > 4 || B(0xC3B) != 0 && B(0xC39) >= 5 ||
            B(0xC3B) != 0 && B(0x15E) < 128)
            throw new NotSupportedException("Invalid original planning-card animation phase, index or sentinel.");
    }
}
