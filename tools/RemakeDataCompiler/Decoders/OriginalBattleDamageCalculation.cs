using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

public sealed class OriginalBattleDamageCalculation
{
    private readonly OriginalEffectData data;
    private readonly EffectVmMemory memory;
    private readonly OriginalBattleHitCalculation hits;
    private readonly OriginalBattleArithmetic arithmetic;
    private readonly Action<byte, byte>? multiplication;
    private readonly Action<int, byte>? division;
    public OriginalBattleDamageCalculation(OriginalEffectData data, EffectVmMemory memory, Action<byte, byte>? multiplication = null, Action<int, byte>? division = null)
    {
        hits = new(data, memory); arithmetic = new(memory, multiplication); this.data = data; this.memory = memory;
        this.multiplication = multiplication; this.division = division;
    }
    private int B(int a) => memory.ReadByte(a);
    private int W(int a) => memory.ReadWord(a);
    private void B(int a, int v) => memory.WriteByte(a, v);
    private void W(int a, int v) => memory.WriteWord(a, v);
    private void Long(int a, int v) { W(a, v); B(a + 2, v >> 16); }
    private int Active => (B(0x14C2) & 1) == 0 ? 0x1400 : 0x1440;
    private int Opposing => Active ^ 0x40;
    private int Class(int identity) => data.ReadByte(0x0D8200 + (identity & 0x7F)) & 0x7F;
    private static int Card(int value) => value == 8 ? 10 : value;

    private int AttackScale()
    {
        var scale = (B(0x14C2) & 0x0A) != 0 ? hits.PhysicalSideData(true) : B(Active + 0x1E);
        return DamageFormula.ResolveAttackScale(scale, B(0x14D3), Active == 0x1400 && Class(B(Active + 1)) == 9 && (B(0x14EA) & 0x40) != 0);
    }

    private int DefenseScale()
    {
        var scale = B(Opposing + 0x17);
        if ((B(0x14C7) & 0x40) == 0) return scale;
        if (B(Active + 0x12) == 0x21) scale >>= 1;
        var enemy = (B(0x14C2) & 1) == 0;
        W(0x10, enemy ? 9 : 0);
        var index = (W(enemy ? 0x14C5 : 0x14C3) >> 5) + W(0x10);
        if ((B(0x152D + index) & 0x0C) != 0)
        { scale >>= 1; B(0x17FF, scale); scale += scale >> 1; }
        return scale;
    }

    // B801 shifts the denominator three times; B7FC shifts it four times.
    public void Calculate(bool followUp = false)
    {
        B(0x0A, 0); var nonnegative = hits.ComparePower();
        if (!nonnegative) B(0x0A, 255);
        var difference = memory.ReadLong(7); if (!nonnegative) difference -= 0x1000000;
        var attackCard = (Card(B(Active + ((B(0x14C2) & 2) == 0 ? 0x14 : 0x15))) + 4) & 255;
        var attackScale = AttackScale(); multiplication?.Invoke((byte)attackCard, (byte)attackScale);
        W(0x0E, attackCard * attackScale);
        Long(0x17, hits.EffectivePower(Active)); Long(0x17EA, memory.ReadLong(0x17)); W(0x17ED, W(0x0E));
        arithmetic.Multiply24By16();
        var numerator = (long)arithmetic.Read40(0x17EF) + difference;
        // The negative-difference path complements DP09 as a word, clearing DP0A before subtraction.
        B(0x0A, numerator < 0 ? 1 : 0); arithmetic.Write40(5, (ulong)numerator);
        var defenseCard = (Math.Max(0, Card(B(Opposing + 0x15)) - B(0x14DF)) + 1) & 255;
        defenseCard = (defenseCard + 4) & 255;
        var defenseScale = DefenseScale(); multiplication?.Invoke((byte)defenseCard, (byte)defenseScale);
        var defenseProduct = defenseCard * defenseScale;
        division?.Invoke(0x4204, (byte)defenseProduct); division?.Invoke(0x4205, (byte)(defenseProduct >> 8)); division?.Invoke(0x4206, 10);
        W(0x0E, defenseProduct / 10);
        Long(0x17, hits.EffectivePower(Opposing)); Long(0x17EA, memory.ReadLong(0x17)); W(0x17ED, W(0x0E));
        arithmetic.Multiply24By16(); arithmetic.Write40(0x17EF, arithmetic.Read40(0x17EF) >> (followUp ? 4 : 3));
        arithmetic.Write40(0x17EA, arithmetic.Read40(5)); arithmetic.Divide40();
        var quotient = arithmetic.Read40(0x17EA); int rank;
        if (B(0x0A) != 0 || quotient == 0) rank = quotient < 20 ? 1 : 0;
        else
        {
            B(0x17EF, 0); W(0, W(Opposing + 0x0A) >> 2); W(2, W(Opposing + 0x0A) - W(0));
            if (quotient >= (ulong)W(2)) rank = 4;
            else { W(0, W(0) >> 1); rank = quotient >= (ulong)W(0) ? 3 : 2; }
        }
        W(0x10, rank); W(0x14CD, rank);
        if (W(0x17ED) != 0) { W(0x17EA, 65535); W(0x17EC, 65535); }
        Long(0x14CF, memory.ReadLong(0x17EA));
        var scenario = B(0xEA3);
        if ((scenario & 0xFE) == 0x38 && Class(B(Opposing + 1)) == 0x0F) rank &= 1;
        else if (scenario == 5 && (B(0x14C2) & 1) == 0)
        {
            if (B(0x14E8) == 2) rank = rank < 2 ? 1 : 3;
            else if (B(0x14E8) < 2) rank &= 1;
            else return;
        }
        else return;
        B(0x10, rank); B(0x14CD, rank);
    }
}
