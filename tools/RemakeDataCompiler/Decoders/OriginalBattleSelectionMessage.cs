using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

internal sealed class OriginalBattleSelectionMessage(OriginalEffectData data, EffectVmMemory memory, Action<byte, byte> multiplication)
{
    private int B(int a) => memory.ReadByte(a);
    private void B(int a, int v) => memory.WriteByte(a, v);
    private int W(int a) => memory.ReadWord(a);
    private void W(int a, int v) => memory.WriteWord(a, v);
    private int Active => (B(0x14C2) & 1) == 0 ? 0x1400 : 0x1440;
    private int Class(int id) => data.ReadByte(0x0D8200 + (id & 127)) & 127;

    public void Prepare()
    {
        var message = 0;
        if (!new OriginalBattleHitCalculation(data, memory).AdvanceRepeatedTarget()) { B(0x14C7, B(0x14C7) | 0x80); message = 0x5D; }
        W(0x14E0, message); var pointer = (B(0x14C2) & 1) == 0 ? 0xE00 : 0xB00; W(0, pointer); B(2, 0);
        var count = new OriginalBattleRoster(data, memory).CountEligible(pointer, 0); B(0x1F, B(0x10));
        if ((B(0x14C7) & 4) == 0)
        {
            if ((B(Active) & 0x10) != 0 || (B(Active + 0x18) & 8) != 0)
            {
                if (count < 2) B(Active + 0x18, B(Active + 0x18) & 0xF7);
                else { B(0x14C7, B(0x14C7) | 4); B(Active + 0x18, B(Active + 0x18) | 8); W(0x14E0, 0x97); }
            }
        }
        // The already-set path skips the active-record lookup: CountEligible restored Y=0.
        else { B(0x18, B(0x18) | 8); W(0x14E0, 0x97); }
        B(0xE, 0); var style = B(Active + 0x16);
        if (style == 7 || style == B(Active + 0x1B)) B(0xE, style == 6 ? 8 : 16);
        if ((B(Active) & 0x10) != 0) B(0xE, B(0xE) | 4);
        if ((B(Active) & 0x24) == 0x20) B(0xE, B(0xE) | 2);
        if ((B(Active) & 0x24) == 0x24) B(0xE, B(0xE) | 1);
        if (B(0xE) != 0)
        {
            var i = 0;
            while (i < 23 && data.ReadByte(0x1D8DF4 + i) != B(0xE)) i++;
            W(0xE, i); B(0xE, B(0xE) * 2);
            if ((B(0x14C7) & 4) == 0 && B(0x1F) < 2) B(0xE, B(0xE) + 1);
            var id = data.ReadByte(0x1D8E0B + W(0xE)); if (id != 255) W(0x14E0, id);
        }
        var action = B(Active + 0x12);
        if (action != 0)
        {
            var id = data.ReadByte(0x1D8E3A + action); W(0x14E0, id);
            if (id == 0x0E) StartPowerBoost();
            else if (id == 0x0F) FormatBoost();
            else if (id == 0x10 && (B(0xC37) & 0x8F) == 0x85) B(0x14E0, 0xB7);
        }
        if (Class(B(Active + 1)) == 0 && (B(0xC37) & 0xC0) == 0x80) { W(0x14E0, 0xB6); B(0xB6, 3); }
    }

    internal void FormatBoost()
    {
        W(0, B(0x1EF)); B(2, 0); new OriginalBattleResultNumber(memory).FormatValue(W(0));
    }
    internal void StartPowerBoost()
    {
        if (B(0x1EF) != 0) { W(Active + 7, W(0x1EB)); B(Active + 9, B(0x1ED)); }
        B(0, B(Active + 0x14) - 1); B(1, 0); var level = Math.Max(0, B(Active + 2) - 11);
        var factor = data.ReadByte(0x1D8E7B + ((level * 8) | W(0))); B(0x1EF, factor); FormatBoost();
        W(0x17ED, factor); W(0x1EB, W(Active + 7)); W(0x17EA, W(Active + 7)); B(0x1ED, B(Active + 9)); B(0x17EC, B(Active + 9));
        new OriginalBattleArithmetic(memory, multiplication).Multiply24By16();
        var carry = W(0x17F1) & 1; W(0x17F1, W(0x17F1) >> 1); W(0x17EF, (W(0x17EF) >> 1) | carry << 15);
        var low = W(Active + 7) + W(0x17EF); W(Active + 7, low); B(Active + 9, B(Active + 9) + B(0x17F1) + (low >> 16));
    }
}
