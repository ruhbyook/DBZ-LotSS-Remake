using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

internal sealed class OriginalBattleStoryController(OriginalEffectData data, EffectVmMemory memory)
{
    private readonly List<OriginalPpuWrite> ppu = [];
    private readonly List<OriginalMultiplicationWrite> math = [];
    private int B(int a) => memory.ReadByte(a);
    private void B(int a, int value) => memory.WriteByte(a, value);
    private int W(int a) => memory.ReadWord(a);
    private void W(int a, int value) => memory.WriteWord(a, value);
    private void Multiply(byte a, byte b) { math.Add(new(0x4202, a)); math.Add(new(0x4203, b)); }
    private void Advance() => B(0xAC, B(0xAC) + 1);
    private void Message(int id) => new OriginalBattleVisualScript(data, memory).StartSelected(id);
    private void RaiseActors() { B(0x1427, 2); B(0x1467, 2); }
    private void Effect(int id)
    {
        ppu.AddRange(new OriginalBattleEffectSetup(memory).Start(id));
        var presentation = new OriginalCounterattackPresentation(data, memory, Multiply);
        presentation.InitializeActors(); presentation.ResetScroll();
    }

    // These controller calls use nonlocal stack returns to end the containing phase.
    public (OriginalBattleStateStatus Status, IReadOnlyList<OriginalPpuWrite> Ppu, IReadOnlyList<OriginalMultiplicationWrite> Math) Execute()
    {
        ppu.Clear(); math.Clear();
        var status = B(0x14C1) switch
        {
            0x13 => Sequence13(),
            0x17 => Sequence17(),
            0x1E => Sequence1E(),
            _ => OriginalBattleStateStatus.BattleExited
        };
        if (status == OriginalBattleStateStatus.BattleExited)
        {
            new OriginalBattleMenuRestoration(memory).Restore();
            new OriginalBattleExit(data, memory).CompleteWithMode(0x82);
        }
        return (status, ppu.ToArray(), math.ToArray());
    }

    private OriginalBattleStateStatus Sequence13()
    {
        var target = data.ReadWord(0x05C6D9 + ((B(0xAC) * 2) & 255));
        switch (target)
        {
            case 0xC6EB:
                B(0xB6, 2);
                if (B(0x71B) != 0) return OriginalBattleStateStatus.WaitingForMessage;
                Effect(4); B(0x14CC, 0); break;
            case 0xC6FF: B(0xB6, 3); Message(4); break;
            case 0xC70E:
                if (B(0x71B) != 0) return OriginalBattleStateStatus.WaitingForMessage;
                Effect(0x1F); break;
            case 0xC71B: B(0xB6, 2); B(0x14C2, 0); Message(0); break;
            case 0xC72D:
                if (B(0x71B) != 0) return OriginalBattleStateStatus.WaitingForMessage;
                Effect(8); B(0x14CC, 4); B(0x14CD, 4); break;
            case 0xC742: Effect(0x1F); B(0xB0, 0); break;
            case 0xC74D: Effect(0x65); B(0x14C2, 1); break;
            case 0xC75B:
                B(0x14FC, 128); B(0x17D2, 1); Effect(0x66); RaiseActors(); B(0xB0, 0); B(0x14C2, 1); break;
            case 0xC778: return OriginalBattleStateStatus.BattleExited;
            default: throw new NotSupportedException($"Story 13 subphase targets unmapped ${target:X4}.");
        }
        Advance(); return OriginalBattleStateStatus.SubphaseAdvanced;
    }

    private OriginalBattleStateStatus Sequence17()
    {
        var target = data.ReadWord(0x05C794 + ((B(0xAC) * 2) & 255));
        var presentation = new OriginalCounterattackPresentation(data, memory, Multiply);
        switch (target)
        {
            case 0xC806: case 0xC810: case 0xC815: case 0xC81A:
                var index = target == 0xC806 ? 0 : target == 0xC810 ? 1 : target == 0xC815 ? 2 : 3;
                if (index == 0) B(0x14C7, 2);
                B(0xB6, 2); presentation.ResetScroll();
                if (W(0x726) != 1 && B(0x71B) != 0) return OriginalBattleStateStatus.WaitingForMessage;
                W(0x726, 65535); Effect(data.ReadByte(0x05C84F + index));
                if (B(0xB7) >= 0x20) RaiseActors();
                B(0x14D3, 3); B(0x14CC, 4); B(0x14CD, 4); W(0x14CF, 65535); break;
            case 0xC853: B(0x1429, 0x8F); B(0xB6, 3); Message(2); break;
            case 0xC867:
                if (B(0x71B) != 0) return OriginalBattleStateStatus.WaitingForMessage;
                Effect(0x1F); RaiseActors(); B(0xB0, 0); break;
            case 0xC7B2: case 0xC7B6: case 0xC7BA:
                B(0, target == 0xC7B2 ? 2 : target == 0xC7B6 ? 3 : 4); B(0x10, 0);
                var found = -1;
                for (var slot = 0xB00; slot < 0xC20; slot += 32)
                {
                    if (B(slot) < 0xC0) continue;
                    B(0x10, B(0x10) + 1);
                    if (B(0x10) == B(0)) { found = slot; break; }
                }
                if (found < 0) return OriginalBattleStateStatus.BattleExited;
                B(0x1401, B(found + 1)); B(0x1429, 0);
                presentation.InitializeActors(); presentation.ResetScroll(); B(0xB0, 0);
                new OriginalBattlePortrait(data, memory).RefreshLeft();
                B(0x14FC, 128); B(0xB6, 2); Message(0); break;
            case 0xC879:
                return B(0x71B) != 0 ? OriginalBattleStateStatus.WaitingForMessage : OriginalBattleStateStatus.BattleExited;
            default: throw new NotSupportedException($"Story 17 subphase targets unmapped ${target:X4}.");
        }
        Advance(); return OriginalBattleStateStatus.SubphaseAdvanced;
    }

    private (int Queue, int Slot) PendingLevel()
    {
        for (var i = 0; i < 3; i++) if (B(0xD92 + i) != 255) return (i, B(0xD92 + i) * 2);
        return (3, -1);
    }

    private OriginalBattleStateStatus Sequence1E()
    {
        var target = data.ReadWord(0x05C8B2 + ((B(0xAC) * 2) & 255));
        switch (target)
        {
            case 0xC8BA:
                var pending = PendingLevel();
                if (pending.Slot < 0)
                    throw new NotSupportedException("Story level-up entry without a pending item depends on a retained CPU Y register.");
                Advance(); B(0xD92 + pending.Queue, 255); B(0, 47);
                var actor = 0xB00 + pending.Slot;
                if ((data.ReadByte(0x0D8200 + (B(actor + 1) & 127)) & 127) == 9) B(0, B(0) + 1);
                if (B(actor + 2) < B(0))
                {
                    new OriginalPlayerLevelProgression(data, memory, Multiply).SeedNextThreshold(actor);
                    B(0, B(actor + 2)); B(1, 0); B(2, 0);
                    new OriginalBattleResultNumber(memory).FormatValue(memory.ReadLong(0)); Message(0x65);
                }
                return OriginalBattleStateStatus.SubphaseAdvanced;
            case 0xC8F4:
                if (B(0x71B) != 0) return OriginalBattleStateStatus.WaitingForMessage;
                Advance();
                var next = PendingLevel();
                if (next.Slot < 0) return OriginalBattleStateStatus.SubphaseAdvanced;
                B(0x1401, B(0xB01 + next.Slot)); Effect(0x1F); RaiseActors(); B(0xB0, 0); Advance();
                return OriginalBattleStateStatus.SubphaseAdvanced;
            case 0xC913: return OriginalBattleStateStatus.BattleExited;
            case 0xC914:
                B(0xAC, 255); Effect(0x6C); RaiseActors(); B(0xB0, 0); Advance();
                return OriginalBattleStateStatus.SubphaseAdvanced;
            default: throw new NotSupportedException($"Story 1E subphase targets unmapped ${target:X4}.");
        }
    }
}
