using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

internal sealed class OriginalBattleEntry(OriginalEffectData data, EffectVmMemory memory)
{
    private readonly List<OriginalMultiplicationWrite> math = [];
    private int B(int a) => memory.ReadByte(a);
    private void B(int a, int v) => memory.WriteByte(a, v);
    private int W(int a) => memory.ReadWord(a);
    private void W(int a, int v) => memory.WriteWord(a, v);
    private void Multiply(byte a, byte b) { math.Add(new(0x4202, a)); math.Add(new(0x4203, b)); }
    private int Find(int identity) => new OriginalBattleGokuRoster(data, memory).Find(identity);

    public IReadOnlyList<OriginalMultiplicationWrite> Execute()
    {
        math.Clear();
        var expectedEnemy = B(0xEA3) switch { 0x15 => 0x0F, 0x53 => 0x35, 0x56 => 0x38, 0x6E => 0x68, _ => -1 };
        if (expectedEnemy >= 0 && B(0x17C1) != expectedEnemy) ResetEncounter();
        foreach (var a in new[] { 0x153B, 0x153C, 0x15FA, 0x14C7, 0x14E4, 0x143, 0x1507, 0x1517, 0x1560, 0x1568 }) B(a, 0);
        if (B(0x1D6) >= 128 && (B(0x1E7) & 2) != 0)
        {
            for (var i = 15; i >= 0; i--) B(0x1480 + i, data.ReadByte(0x1D9522 + i));
            new OriginalCounterattackPresentation(data, memory).LoadPalette(0x1460);
        }
        ForceQueuedAction();
        var goku = Find(0);
        if (goku != 0xC20)
        {
            if (B(0xC36) == 0) B(0x1EF, 0);
            if (B(goku + 0x12) == 0x33)
            {
                W(0x1EB, W(goku + 7)); B(0x1ED, B(goku + 9)); B(0xC36, 0); B(goku + 1, 0x39);
            }
        }
        B(0x1EE, B(0xC36)); MarkSpecialActions(); PrepareGohan(); PrepareCardTransfer();
        if (B(0x14EB) is 0x80 or 0x83)
        {
            new OriginalBattleVisualScript(data, memory).StartSelected(B(0x14EB) == 0x80 ? 0xE8 : 0xE9);
            B(0x1642, B(0x14EC)); B(0x1643, 0x80);
            new OriginalCounterattackPresentation(data, memory).ResetScroll(); B(0xAB, 0x14);
            var flags = B(0xB00 + W(8)) & 0x24; B(0x153B, flags == 0x20 ? 0x82 : flags == 0x24 ? 0x83 : 0x80);
        }
        PrepareSupportItems(); B(0xB6, 5); B(0xAC, 255);
        B(0xAB, B(0xAB) + 1);
        return math.ToArray();
    }

    // 05:9701 initializes encounter state, not the music queue.
    private void ResetEncounter()
    {
        new OriginalBattlePlanningRoster(data, memory).ResetBattleState();
    }

    private void ForceQueuedAction()
    {
        if (B(0x14E8) != 0 || B(0xC42) < 128) return;
        var actor = Find(0); if (actor == 0xC20) return;
        B(actor + 0x12, 0x3C); B(0xC42, B(0xC42) | 8); B(0x14E8, B(0x14E8) + 1);
    }

    private void MarkSpecialActions()
    {
        for (var a = 0xB00; a < 0xC20; a += 32)
            if (B(a) >= 0xC0 && B(a + 0x18) >= 128 && TurnPrioritySelector.IsSpecialMarkerAction((byte)B(a + 0x12))) B(a + 0x18, B(a + 0x18) | 8);
        for (var a = 0xE00; a < 0xEA0; a += 32)
            if ((B(a) & 0x40) != 0 && B(a + 0x18) >= 128 &&
                (TurnPrioritySelector.IsSpecialMarkerAction((byte)B(a + 0x12)) || B(a + 0x12) == 0x1A && B(a + 1) == 0x27)) B(a + 0x18, B(a + 0x18) | 8);
    }

    private void PrepareGohan()
    {
        B(0x14EA, B(0x14EA) & 0xC0); if (B(0x14EA) != 0) return;
        var actor = Find(9); if (actor == 0xC20 || B(actor + 0x18) < 128) return;
        if (B(actor + 2) >= 11) B(0x14EA, B(0x14EA) | 0x10);
        W(0x17EA, W(actor + 7)); B(0x17EC, B(actor + 9)); W(0x17ED, 10);
        new OriginalBattleArithmetic(memory, Multiply).Multiply24By16();
        if (W(0x17F2) == 0)
            for (var a = 0xE00; a < 0xEA0; a += 32)
                if ((B(a) & 0x40) != 0 && memory.ReadLong(a + 7) >= memory.ReadLong(0x17EF)) { B(0x14EA, B(0x14EA) | 1); break; }
        for (var a = 0xB00; a < 0xC20; a += 32)
        {
            if ((B(a) & 0x40) == 0 || W(a + 3) >= 20) continue;
            W(0, W(a + 3) * 2);
            if (W(a + 3) * 10 < W(a + 10)) { B(0x14EA, B(0x14EA) | 2); break; }
        }
    }

    private void PrepareCardTransfer()
    {
        B(0x14EB, 0); var actor = Find(0x0F);
        if (actor == 0xC20 || B(actor + 1) != 0x50 || B(actor + 0x18) < 128) return;
        W(8, actor - 0xB00); B(0x14EB, data.ReadByte(0x05AD95 + (B(0x4F) & 7)));
        if (B(0x14EB) != 0x80)
        {
            if (B(0x14ED) >= 128) return;
            B(0x14ED, 0x80); if ((B(0x4F) & 3) != 0) B(0x14ED, B(0x14ED) + 1); return;
        }
        W(0, 0xB00); B(2, 0);
        if (new OriginalBattleRoster(data, memory).CountEligible(0xB00, 0) >= 2) { B(actor + 0x18, 0); return; }
        var target = 0xB00 + (B(0x2F) & 0x60);
        for (var attempts = 0; attempts < 9; attempts++)
        {
            if (target != actor && (B(target) & 0x40) != 0 && B(target + 0x1C) < 11)
            {
                B(0x14EC, B(target + 1)); B(target + 0x18, 0xF0); W(target + 0x14, W(actor + 0x14));
                B(target + 0x16, B(actor + 0x16)); B(target + 0x1A, B(actor + 0x1A)); B(actor + 0x18, 0); B(0x14EB, 0x83); return;
            }
            target += 32; if (target == 0xC20) target = 0xB00;
        }
        throw new InvalidDataException("Original card transfer has no eligible recipient and would loop indefinitely.");
    }

    internal void PrepareSupportItems()
    {
        void Add(int id) { B(0x100 + ((B(0x1B2) * 2) & 255), id); B(0x1B2, B(0x1B2) + 1); }
        if ((B(0xC35) & 8) != 0) Add(0x14);
        B(0x14D8, 0);
        if ((B(0xC35) & 0x40) == 0) return;
        Add(0x12); B(0xC35, B(0xC35) & 0xBF);
        new OriginalBattleCardRefresh(data, memory, Multiply).GenerateCard(0x53);
        W(0x14D8, W(0)); B(0x14DA, B(2));
    }
}
