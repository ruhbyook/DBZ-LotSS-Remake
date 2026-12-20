using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

internal sealed class OriginalBattleSelection(OriginalEffectData data, EffectVmMemory memory, OriginalDivisionRegisters? division = null)
{
    private readonly List<OriginalMultiplicationWrite> math = [];
    private readonly List<OriginalDivisionWrite> divide = [];
    private readonly List<OriginalArithmeticRead> reads = [];
    private readonly OriginalDivisionRegisters registers = division ?? new(0);
    private int B(int a) => memory.ReadByte(a & 65535);
    private void B(int a, int v) => memory.WriteByte(a & 65535, v);
    private int W(int a) => memory.ReadWord(a & 65535);
    private void W(int a, int v) => memory.WriteWord(a & 65535, v);
    private int Active => (B(0x14C2) & 1) == 0 ? 0x1400 : 0x1440;
    private int Attribute(int id) => data.ReadByte(0x0D8200 + (id & 127));
    private int Find(int id) => new OriginalBattleGokuRoster(data, memory).Find(id);
    private bool EnemyHas(int id)
    {
        B(0, id);
        for (var a = 0xE00; a < 0xEA0; a += 32) if ((B(a) & 0x40) != 0 && (Attribute(B(a + 1)) & 127) == id) return true;
        return false;
    }
    private void Math(int register, byte value)
    {
        math.Add(new(register, value)); if (register == 0x4203) registers.CompleteMultiplication(value);
    }
    private void Multiply(byte a, byte b) { Math(0x4202, a); Math(0x4203, b); }
    private void Divide(int register, byte value) { divide.Add(new(register, value)); registers.Write(register, value); }
    private void Message(int id) => new OriginalBattleVisualScript(data, memory).StartSelected(id);
    private void CopyPlayer(int offset)
    {
        W(0x14C3, offset); for (var i = 0; i < 32; i++) B(0x1400 + i, B(0xB00 + offset + i));
    }
    private void CopyEnemy(int offset)
    {
        W(0x14C5, offset); for (var i = 0; i < 32; i++) B(0x1440 + i, B(0xE00 + offset + i));
    }

    public (OriginalBattleStateStatus Status, IReadOnlyList<OriginalMultiplicationWrite> Math, IReadOnlyList<OriginalDivisionWrite> Division, IReadOnlyList<OriginalArithmeticRead> Reads) Execute()
    {
        math.Clear(); divide.Clear(); reads.Clear(); B(0x14E4, 0); B(0x1506, 0); B(0x14C7, B(0x14C7) & 4);
        int? selected = null;
        if (B(0x14C7) != 0 && B(0x14EE) == 0 && NextTarget() is { } next)
        { B(0x14C7, B(0x14C7) | 0x10); B(3, B(0x14C2)); selected = next; }
        if (selected is null && B(0x14ED) == 0x81)
        {
            B(0x14ED, 0x82); B(3, 0);
            for (var i = 0; i < 0x120; i += 32) if ((Attribute(B(0xB01 + i)) & 127) == 15) { selected = i; break; }
        }
        if (selected is null && B(0x14EE) != 0)
        {
            var source = 0xB00 + W(0x14EF); W(0x14C5, 0x80);
            for (var i = 0; i < 32; i++) { var old = B(source + i); B(source + i, B(0xE80 + i)); B(0xE80 + i, old); }
            B(3, 0); selected = W(0x14C3); B(0x14C7, B(0x14C7) | 0x54); B(0x1418, B(0x1418) | 8);
        }
        if (selected is null)
        {
            selected = new OriginalBattleSelectionPolicy(data, memory, Divide).SelectPriority();
            if ((B(4) | B(0x14D8)) == 0)
            {
                if (!PrepareSupport())
                {
                    new OriginalBattleMenuRestoration(memory).Restore();
                    return (OriginalBattleStateStatus.MenuRestored, math.ToArray(), divide.ToArray(), reads.ToArray());
                }
                Finish(); return (OriginalBattleStateStatus.Advanced, math.ToArray(), divide.ToArray(), reads.ToArray());
            }
        }
        if (B(0x1D6) < 128) { B(0x17E0, B(0x17E0) ^ 1); B(0x17E4, B(0x17E4) ^ 1); }
        B(0x14FC, B(0x14FD)); B(0x14FD, 0x80); LoadRecords(selected.Value);
        if (B(0x1D6) >= 128) W(0x14E0, 0xA4 + (B(0x14C2) & 1));
        else if (!PrepareSpecialMessage())
        {
            PrepareScale(); B(0x14D3, B(0x10)); B(0x14D4, 0);
            new OriginalPurpleCometSelection(data, memory).Execute();
            new OriginalBattleSelectionMessage(data, memory, Multiply).Prepare();
            if (B(0x14ED) == 0x82)
            {
                B(0x14ED, 0x83); if (W(0x14E0) == 0) W(0x14E0, 0xEA); else Message(0xEA);
            }
        }
        Finish(); return (OriginalBattleStateStatus.Advanced, math.ToArray(), divide.ToArray(), reads.ToArray());
    }

    private int? NextTarget()
    {
        B(0x10, 0); var side = B(0x14C2) & 1; var start = side == 0 ? 0xE00 : 0xB00;
        var offset = W(side == 0 ? 0x14C5 : 0x14C3);
        for (var a = start + offset + 32; a < (side == 0 ? 0xEA0 : 0xC20); a += 32)
            if ((B(a) & 0x40) != 0 && (side == 0 || B(a + 0x18) >= 128))
            {
                B(0x10, 1); B(3, side); W(side == 0 ? 0x14C5 : 0x14C3, a - start);
                return W(side == 0 ? 0x14C3 : 0x14C5);
            }
        B(0x14C7, 0); return null;
    }

    private void RemoveItem(int slot)
    {
        B(0x101 + slot, 0);
        for (var i = 0; i < 48; i += 2)
            if (B(0x101 + i) == 0)
            {
                W(0x100 + i, W(0x102 + i)); W(0x102 + i, 0);
                W(0x2BA0 + i, W(0x2BA2 + i)); W(0x2BA2 + i, 0);
            }
        B(0x1B2, B(0x1B2) - 1); if (B(0x1B2) >= 128) B(0x1B2, 0);
    }
    private bool PrepareSupport()
    {
        int id;
        if ((B(0xC35) & 0x30) == 0x20)
        {
            B(0xC35, 0x30); B(0xC42, B(0xC42) | 0x40);
            for (var i = 31; i >= 0; i--) B(0x1400 + i, data.ReadByte(0x1D9502 + i));
            B(0xB6, 2); id = 0x42;
        }
        else
        {
            if ((B(0xC35) & 8) == 0) return false;
            B(0xC35, B(0xC35) & 0xF7); var actor = Find(9); if (actor == 0xC20) return false;
            CopyPlayer(actor - 0xB00); B(0x11, 0x14); var slot = 32;
            if (B(0x1B2) != 0)
            {
                B(0x10, B(0x1B2)); slot = 0;
                while (B(0x100 + slot) != B(0x11)) { slot += 2; B(0x10, B(0x10) - 1); if (B(0x10) == 0) break; }
            }
            RemoveItem(slot); B(0xB6, 3); id = 0x148; W(0x14E0, id);
        }
        B(0x14C2, 0); Message(id); CopyEnemy(0); return true;
    }
    private void LoadRecords(int selected)
    {
        var support = false;
        if (B(0x14ED) != 0x82 && B(0x14D8) != 0)
        {
            var wins = B(4) == 0;
            if (!wins) { W(0, B(3) == 0 ? 0xB14 : 0xE14); B(2, 0x1D); wins = B(0x14D8) >= B(W(0) + selected); }
            if (wins)
            {
                for (var i = 31; i >= 0; i--) B(0x1400 + i, data.ReadByte(0x1D8BDC + i));
                W(0x1414, W(0x14D8)); B(0x1416, B(0x14DA)); B(0x1418, B(0x1418) | B(0xC73) >> 5);
                RemoveItem(((B(0x1B2) - 1) * 2) & 255); B(0x14D8, 0); B(0x14C2, 0); B(3, 0); selected = 0; support = true;
            }
        }
        var enemy = B(3) != 0;
        if (enemy) { B(0x14C2, 1); CopyEnemy(selected); }
        else if (!support) { B(0x14C2, 0); CopyPlayer(selected); }
        var targetOffset = W(enemy ? 0x14C3 : 0x14C5);
        if ((B(0x14C7) & 4) == 0)
        {
            B(0x11, 0); B(0x12, 0); var actor = enemy ? 0x1440 : 0x1400; var control = B(actor + 0x18) & 15;
            if ((B(actor) & 0x10) == 0 && control < 8)
            {
                B(0x11, control);
                if (enemy || control == 7 || B(actor + 1) != 0x53 && B(0xD81) != 0)
                    new OriginalBattleSelectionPolicy(data, memory, Divide).SelectTarget(B(actor + 1));
            }
            var capacity = enemy ? 9 : 5; var found = false;
            for (var attempts = 0; attempts <= capacity; attempts++)
            {
                targetOffset = W(0x11) * 32 & 65535; var target = (enemy ? 0xB00 : 0xE00) + targetOffset;
                if ((B(target) & 0x40) != 0 && (!enemy || B(target + 0x18) >= 128)) { found = true; break; }
                B(0x11, B(0x11) + 1); if (B(0x11) >= capacity) B(0x11, 0);
            }
            if (!found) throw new InvalidDataException("Original selection has no reachable opposing target.");
        }
        if (enemy) { B(0x1412, 0); CopyPlayer(targetOffset); }
        else { B(0x1452, 0); CopyEnemy(targetOffset); }
    }

    private bool PrepareSpecialMessage()
    {
        if ((B(0x14C2) & 1) != 0 && B(0x14E8) == 2)
        {
            var actor = Find(0); if (actor != 0xC20) { CopyPlayer(actor - 0xB00); Message(0x45); return true; }
        }
        if (B(Active + 0x19) >= 128)
        {
            if (B(Active + 0x19) > 128) B(Active + 0x19, B(Active + 0x19) - 1);
            Message(0x55); return true;
        }
        if ((B(0x14C2) & 1) != 0 && (B(0x14C7) & 0x10) == 0 && SpecialAttack(B(0x1441) & 127))
        {
            var actor = Find(15); if (actor != 0xC20) CopyPlayer(actor - 0xB00);
            B(0x14C7, B(0x14C7) | 1); Message(0x5E); return true;
        }
        if ((B(0x14C2) & 1) == 0 && (Attribute(B(0x1401)) & 127) == 9 && B(0x14EA) < 0x40 && (B(0x14EA) & 3) != 0)
        {
            if ((B(0x14EA) & 0x10) == 0)
            {
                B(0x14EA, B(0x14EA) | 128);
                foreach (var a in new[] {0x1507,0x1517,0x1560,0x1568}) B(a, 0);
                Message(0xEE); return true;
            }
            B(0x14EA, B(0x14EA) | 0x40); Message(0xEF);
        }
        return false;
    }
    private bool SpecialAttack(int identity)
    {
        var packed = data.ReadByte(0x0D83D9 + identity); var selector = ((B(0x2F) & 0x40) != 0 ? packed >> 4 : packed) & 15;
        B(0xA, selector); B(0, 0); B(1, 0); B(2, 0); B(0x10, 0);
        bool Roll(int mask) { if ((B(0x2F) & mask) == 0) B(0x10, B(0x10) + 1); return B(0x10) != 0; }
        switch (selector)
        {
            case 0: case 8: return false;
            case 1: if (B(0xC40) >= 3) B(0x10, 1); return B(0x10) != 0;
            case 2: case 3:
                Math(0x4203, (byte)(selector == 2 ? 4 : 10)); Math(0x4202, (byte)W(0xE0A)); Math(0x4203, (byte)(W(0xE0A) >> 8));
                var difference = W(0xE03) - registers.Quotient; reads.Add(new(0x05BCC5, difference & 65535, difference >= 0));
                return difference < 0 && Roll(3);
            case 4: if (W(0xE05) == 0) B(0x10, 1); return B(0x10) != 0;
            case 5: case 6:
                for (var a = 0xB00; a < 0xC20; a += 32)
                {
                    if ((B(a) & 0x40) == 0 || selector != 6 && (Attribute(B(a + 1)) & 127) != 15) continue;
                    var low = W(a + 7) - W(0xE07);
                    if (B(0x1909) - B(0xE09) - (low < 0 ? 1 : 0) < 0) return false;
                    return Roll(selector == 6 ? 3 : 1);
                }
                return false;
            case 7:
                var count = new OriginalBattleRoster(data, memory).CountEligible(0, 0xE00); B(0x10, 0);
                return B(0xEA0) != (count & 255) && Roll(1);
            default: throw new NotSupportedException($"Unmapped special-attack selector {selector:X}.");
        }
    }
    private void PrepareScale()
    {
        B(0x10, 0); if (B(Active + 0x12) is not (3 or 7 or 15 or 0x37)) return;
        B(0x14C7, B(0x14C7) | 2); B(0x10, 1);
        if (Attribute(B((Active ^ 0x40) + 1)) >= 128) return;
        if (B(0x14E8) == 2) { B(0x10, 4); return; }
        var roll = B(0x2F) & 15; B(0x10, roll < 3 ? 1 : roll < 9 ? 2 : roll < 13 ? 3 : 4);
    }
    private void Finish()
    {
        for (var i = 0; i < 32; i++) { B(0x1420 + i, 0); B(0x1460 + i, 0); }
        B(0x1429, 15); B(0x1469, 15); new OriginalCounterattackPresentation(data, memory, Multiply).InitializeActors();
        foreach (var actor in new[] {0x1400,0x1440})
        {
            var flags = B(actor) & 0x24;
            B(actor == 0x1400 ? 0x153B : 0x153C, (Attribute(B(actor + 0x20)) & 127) == 0 && B(0x1EE) >= 128 ? 0x81 : flags == 0x20 ? 0x82 : flags == 0x24 ? 0x83 : 0x80);
        }
        B(0xAC, 0); B(0xAB, B(0xAB) + 1); if (B(0x1480) != 0x69) B(0x1480, 128); B(0x14A0, 128);
    }
}
