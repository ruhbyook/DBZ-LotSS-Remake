using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

internal sealed class OriginalBattleActionPresentation(OriginalEffectData data, EffectVmMemory memory, OriginalDivisionRegisters? division = null)
{
    private readonly List<OriginalPpuWrite> ppu = [];
    private readonly List<OriginalMultiplicationWrite> math = [];
    private readonly List<OriginalDivisionWrite> divide = [];
    private int B(int a) => memory.ReadByte(a);
    private void B(int a, int v) => memory.WriteByte(a, v);
    private int W(int a) => memory.ReadWord(a);
    private void W(int a, int v) => memory.WriteWord(a, v);
    private void Multiply(byte a, byte b)
    {
        math.Add(new(0x4202, a)); math.Add(new(0x4203, b)); division?.CompleteMultiplication(b);
    }
    private void Divide(int register, byte value) { divide.Add(new(register, value)); division?.Write(register, value); }
    private void Effect(int id) => ppu.AddRange(new OriginalBattleEffectSetup(memory).Start(id));
    private void RaiseActors() { B(0x1427, 2); B(0x1467, 2); }
    private void Phase(int id, bool message = true)
    {
        B(0xAB, id); B(0xAC, 0);
        if (message) new OriginalBattleVisualScript(data, memory).StartSelected(W(0x14E4));
    }

    public (OriginalBattleStateStatus Status, IReadOnlyList<OriginalPpuWrite> Ppu, IReadOnlyList<OriginalMultiplicationWrite> Math, IReadOnlyList<OriginalDivisionWrite> Division) Execute()
    {
        ppu.Clear(); math.Clear(); divide.Clear(); var subphase = B(0xAC); B(0xAC, subphase + 1);
        var status = OriginalBattleStateStatus.SubphaseAdvanced;
        if (subphase == 0)
        {
            if (W(0x14E4) == 0x42) B(0x1420, 0xFE);
            new OriginalBattlePortrait(data, memory).RefreshLeft();
            if (B(0x1420) == 0xFE) B(0x1420, 9);
        }
        else if (subphase == 1) new OriginalBattlePortrait(data, memory).RefreshRight();
        else
        {
            if (subphase == 2)
            {
                new OriginalBattleSelectionHud(data, memory).Draw();
                new OriginalCounterattackPresentation(data, memory, Multiply).ResetScroll();
            }
            if (subphase == 2)
            {
                if (Special()) status = OriginalBattleStateStatus.Advanced;
            }
            else
            {
                ppu.AddRange(new OriginalBattleSelectionPresentation(data, memory, Multiply, Divide).Start());
                status = OriginalBattleStateStatus.Advanced;
            }
        }
        return (status, ppu.ToArray(), math.ToArray(), divide.ToArray());
    }

    private bool Special()
    {
        var active = (B(0x14C2) & 1) == 0 ? 0x1400 : 0x1440;
        if (B(0xEA3) is 0x56 or 0x6E && (data.ReadByte(0x0D8200 + (B(active + 1) & 127)) & 127) == 0 &&
            B(active + 0x1B) != 6 && B(active + 2) >= 47 && B(0x14D2) != 0)
        {
            Effect(0x68); B(0x1429, 0); RaiseActors(); B(0xC37, 0); B(0xC36, 0); B(0x1EE, 0); Phase(0x1A, false); return true;
        }
        if (B(0xEA3) == 0x4E && B(0xEA0) == 1)
        {
            B(0x14C2, 0); W(0x14E4, 0xF0); B(0xB6, 4); Effect(0x19); RaiseActors(); W(0x17E5, 0xAC); B(0xB0, 0x18); Phase(0xC); return true;
        }
        switch (W(0x14E4))
        {
            case 0xEE: case 0xEF: B(0xB6, 3); Phase(0x12); return true;
            case 0x5E: B(0xB6, 4); W(0x17DF, 0); B(0xB0, 0); Effect(0x16); RaiseActors(); Phase(0xC); return true;
            case 0x55: B(0x14C7, B(0x14C7) | 8); B(0xB6, (B(0x14C2) & 1) + 3); RaiseActors(); Effect(0x15); Phase(0x14); return true;
            case 0x45: B(0x14C7, B(0x14C7) | 8); B(0xB6, (B(0x14C2) & 1) + 3); RaiseActors(); Effect(0x17); Phase(0x17, false); return true;
            case 0x42: Effect(0x5C); RaiseActors(); B(0xB0, 0); new OriginalCounterattackPresentation(data, memory, Multiply).LoadPalette(0x1400); Phase(0x18); return true;
            case 0xEA: B(0xB6, 3); Phase(0x15); return true;
            default: return false;
        }
    }
}
