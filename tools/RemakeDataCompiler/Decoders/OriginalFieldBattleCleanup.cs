using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

/// <summary>06:E837 field re-entry cleanup, including 03:EF29 roster storage/compaction.</summary>
internal sealed class OriginalFieldBattleCleanup(OriginalEffectData data, EffectVmMemory memory)
{
    private int B(int a) => memory.ReadByte(a);
    private void B(int a, int v) => memory.WriteByte(a, v);
    private int W(int a) => memory.ReadWord(a);
    private void W(int a, int v) => memory.WriteWord(a, v);

    public void Execute()
    {
        foreach (var a in new[] { 0xC40, 0xC36, 0xC37, 0xC42, 0xC35, 0x10C1, 0x10C2, 0x726, 0x727, 0xEA1, 0x1EE }) B(a, 0);
        RestoreGuest();
        for (var a = 0xB00; a < 0xC20; a += 32)
        {
            if ((B(a) & 0x40) != 0)
            {
                B(a + 23, data.ReadByte(0x02B21D + B(a + 1) * 14));
                B(a + 27, data.ReadByte(0x02B214 + B(a + 1) * 14));
                if (B(a + 1) == 0x54) B(a + 14, 1);
                else
                {
                    if (B(a + 28) == 7 && B(a + 2) < 17) B(a + 2, 17);
                    var row = data.ReadWord(0x02C13B + B(a + 28) * 2);
                    B(a + 14, data.ReadByte(0x020000 | ((row + ((B(a + 2) - 1) & 255) * 11 + 10) & 65535)));
                }
            }
            B(a, B(a) & 0xC7); B(a + 25, 0); B(a + 18, 0); B(a + 19, 0);
            if (B(a + 1) == 0x3A) B(a + 1, 0x39);
        }
        for (var a = 0x140; a < 0x15E; a += 6)
        {
            B(a, B(a) & 0xDF);
            if (B(a) < 128) continue;
            B(a, 0); GenerateFieldCard(a);
        }
        for (var a = 0xE00; a < 0xEA0; a += 32) { B(a + 25, 0); B(a + 18, 0); B(a + 19, 0); }
        for (var a = 0xB00; a < 0xC20; a += 32)
            if (B(a + 1) == 0x4A) { B(a, 0); break; }
        OriginalFieldPartyStorage.Execute(memory);
    }

    // 06:E942 / 03:BB46: restore the special ninth-slot guest when the story latch requests it.
    private void RestoreGuest()
    {
        if ((B(0xD9B) & 0x40) == 0) return;
        B(0xD9B, 0);
        if (B(0x1A0) != 9 || (B(0x170) & 8) == 0 || B(0x1BB) < 8) return;
        B(0xC00, 0xC0); B(0xC0E, 1); B(0xC1C, 12); B(0xC01, 0x54); B(0xC02, 0);
        W(0xC03, 51); W(0xC0A, 51); W(0xC05, 6); W(0xC0C, 6);
        W(0xC07, 0); W(0xC0F, 0); B(0xC09, 0); B(0xC11, 0);
    }

    // 01:C257 is a field draw, not the actor-policy battle-card generator.
    private void GenerateFieldCard(int a)
    {
        new OriginalFieldCardDraw(data, memory).Draw();
        B(a + 3, B(0x10)); B(a + 4, B(0x11)); B(a + 5, B(0x12));
    }

}
