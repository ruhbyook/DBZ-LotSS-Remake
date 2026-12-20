using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

// Shared-WRAM entry points used by the original selected-action and counterattack phases.
public sealed class OriginalBattleHitCalculation
{
    private readonly OriginalEffectData data;
    private readonly EffectVmMemory memory;
    public OriginalBattleHitCalculation(OriginalEffectData data, EffectVmMemory memory)
    { _ = new OriginalBattleVisualScript(data, memory); this.data = data; this.memory = memory; }
    private int B(int a) => memory.ReadByte(a);
    private int W(int a) => memory.ReadWord(a);
    private void B(int a, int v) => memory.WriteByte(a, v);
    private void W(int a, int v) => memory.WriteWord(a, v);
    private int Active => (B(0x14C2) & 1) == 0 ? 0x1400 : 0x1440;
    private int Opposing => Active ^ 0x40;
    private bool HasCardBonus(int identity) => (data.ReadByte(0x0D8200 + (identity & 0x7F)) & 0x80) == 0;
    private static int Card(int value) => value == 8 ? 10 : value;
    private int Long(int a) => W(a) | (B(a + 2) << 16);
    private void Long(int a, int v) { W(a, v); B(a + 2, v >> 16); }
    private void Increment() => B(0x10, B(0x10) + 1);

    // 05:B6F2. The favorite-style bonus is truncated to the original 24-bit storage.
    internal int EffectivePower(int record)
    {
        var value = Long(record + 7);
        if (HasCardBonus(B(record + 1)) && (B(record + 0x16) == 7 || B(record + 0x16) == B(record + 0x1B)))
            value = (value + (value >> 2)) & 0xFFFFFF;
        Long(0x17FA, value); return value;
    }

    // 05:B740 returns carry from the unsigned 24-bit subtraction, retaining both operands.
    internal bool ComparePower()
    {
        var opposing = EffectivePower(Opposing); Long(7, opposing);
        var active = EffectivePower(Active); Long(0x17, active);
        Long(7, active - opposing); return active >= opposing;
    }

    // 05:BB52/BBAF: counter mode uses the first physical entry's accuracy, not skill side data.
    private int Accuracy()
    {
        if ((B(0x14C2) & 2) == 0) return B(Active + 0x1D);
        return PhysicalSideData(false);
    }

    internal int PhysicalSideData(bool scale)
    {
        W(0x18, B(Active + 1) * 2); B(0x1C, 2); W(0x1A, 0xB7D2);
        W(0x1A, data.ReadWord(0x020000 | ((W(0x1A) + W(0x18)) & 65535)));
        var count = data.ReadByte(0x020000 | W(0x1A));
        return data.ReadByte(0x020000 | ((W(0x1A) + count * (scale ? 2 : 1) + 1) & 65535));
    }

    // 05:B5E3, including the shared accuracy tail at 05:B62C.
    public int Calculate()
    {
        B(0x10, 0);
        if (B(0x14E8) == 2 || B(Opposing + 0x19) >= 0x80) { Increment(); return B(0x10); }
        if ((B(0x14C2) & 4) != 0) Increment();
        else
        {
            B(0, Math.Max(0, Card(B(Opposing + 0x14)) - B(0x14DF)) + 1);
            if (Card(B(Active + 0x14)) >= B(0)) Increment();
            if (ComparePower()) Increment();
        }
        ApplyAccuracyTail();
        if (B(0x10) < 2) B(0x10, 0);
        return B(0x10);
    }

    // B62C can also be entered directly without Calculate's minimum-hit floor.
    private void ApplyAccuracyTail()
    {
        B(1, B(0x2F) & 15); B(0, B(Opposing + 0x0E));
        var accuracy = Accuracy();
        if (accuracy == 255) { Increment(); Increment(); }
        else if (((accuracy - B(0)) & 255) >= B(1)) Increment();
    }

    // BA8B reads the current RNG latch, never advancing it.
    public int CalculateFollowUp()
    {
        B(0x10, 0);
        if (B(0x14E8) == 2 || (B(0x14C7) & 8) != 0 || (B(0x14C2) & 2) != 0) return 0;
        var effect = B(0xB7);
        if (B(0x1528) >= 128)
        {
            if (B(0x14CC) != 0 && B(0x14CD) == 0) return 0;
        }
        else if ((B(0x1527) & 0x20) != 0)
        {
            if (B(0x14CC) != 0) return 0;
            ApplyAccuracyTail(); return B(0x10);
        }
        else if (effect is 0x2A or 0x5F or 0x2C or 0x3A or 0x3D or 0x5A or 0x48 or 0x4B or 0x4D or 0x59) return 0;
        if (!HasCardBonus(B(Active + 1))) return 0;
        if (effect != 0x51)
        {
            var chance = (10 + B(Active + 2) + B(Active + 0x0E)) & 255;
            B(0, Card(B(Active + 0x14))); chance = (chance - B(0)) & 255;
            if (chance < B(Opposing + 2)) return 0;
            B(0, Math.Min(chance - B(Opposing + 2), 24)); B(1, effect is 0x2F or 0x43 ? 15 : 31);
            if ((B(0x2F) & B(1)) >= B(0)) return 0;
        }
        Increment(); B(0x14C2, B(0x14C2) | 8); B(0x14C7, B(0x14C7) & 0xBF);
        return B(0x10);
    }

    // 05:BBF1. Successful counters reverse the working side and set counter mode together.
    public bool TryCounterattack()
    {
        B(0x10, 0);
        if ((B(0x14C2) & 2) != 0 || (B(0x14CC) != 0 && B(0x14CD) >= 2) ||
            (B(0x14C7) & 8) != 0 || B(Opposing + 0x19) >= 0x80 || B(Active + 0x12) != 0 ||
            B(0xB7) >= 0x20 || !HasCardBonus(B(Opposing + 1)) || B(0x14E8) == 2) return false;
        W(0, ComparePower() ? 2 : 1);
        if ((B(0x2F) & 3) >= W(0)) return false;
        B(0x14C2, B(0x14C2) ^ 3); B(0x14C7, B(0x14C7) & 0xBF); Increment(); return true;
    }

    // 05:B760. Stored side is only bit zero; the selected record offset remains a word.
    public bool AdvanceRepeatedTarget()
    {
        var side = B(0x14C2) & 1; var offset = W(side == 0 ? 0x14C5 : 0x14C3);
        if (B(0x14DC) == side && W(0x14DD) == offset) { B(0x14DF, B(0x14DF) + 1); return false; }
        B(0x14DC, side); W(0x14DD, offset); B(0x14DF, 1); return true;
    }
}
