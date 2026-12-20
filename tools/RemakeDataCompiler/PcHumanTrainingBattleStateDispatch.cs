// Offline unchanged source controller, using the already-linked shared helper/DTO.
using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

// Original battle dispatch. Unmapped handlers are never treated as successful ticks.
public sealed class OriginalBattleStateDispatch
{
    private readonly OriginalEffectData data;
    private readonly EffectVmMemory memory;
    private readonly OriginalActorAnimation actors;
    private readonly OriginalDivisionRegisters? division;

    public OriginalBattleStateDispatch(OriginalEffectData data, EffectVmMemory memory, OriginalDivisionRegisters? division = null)
    {
        _ = new OriginalBattleVisualScript(data, memory);
        this.data = data; this.memory = memory; actors = new(data, memory); this.division = division;
    }

    // 05:8336. ASL executes with an 8-bit accumulator, including high-bit phase aliases.
    public int ResolveHandler() => 0x050000 | data.ReadWord(0x05834E + ((memory.ReadByte(0xAB) * 2) & 255));

    public OriginalBattleStateTick ExecuteTick()
    {
        var phase = memory.ReadByte(0xAB);
        if (memory.ReadByte(0x1700) >= 0x80 && (memory.ReadByte(0x48) & 0x20) != 0)
        {
            new OriginalBattleMenuRestoration(memory).Restore();
            return new(phase, memory.ReadByte(0xAB), 0x059768, OriginalBattleStateStatus.MenuRestored, [], []);
        }
        var handler = ResolveHandler();
        if (handler is not (0x058BB3 or 0x058BD4 or 0x058C70 or 0x058D3A or 0x058D92 or 0x058CA1 or 0x058DA7 or 0x058D71 or 0x058BED or 0x058CBA or 0x058DAE or 0x05894A or 0x0589B8 or 0x058A25 or 0x058AF1 or 0x0590B3 or 0x0590CC or 0x0592FB or 0x059315 or 0x059115 or 0x059201 or 0x059281 or 0x0592C9 or 0x0592A4 or 0x058DC4 or 0x05872A or 0x058388 or 0x05844E))
            throw new NotSupportedException($"Battle phase ${phase:X2} targets unimplemented handler ${handler:X6}.");
        var updates = new List<OriginalActorUpdateTick>();
        var setupWrites = new List<OriginalPpuWrite>();
        var multiplicationWrites = new List<OriginalMultiplicationWrite>();
        var divisionWrites = new List<OriginalDivisionWrite>();
        var arithmeticReads = new List<OriginalArithmeticRead>();
        OriginalBattleStateTick Result(OriginalBattleStateStatus status) => new(phase, memory.ReadByte(0xAB), handler, status,
            updates, updates.SelectMany(a => a.PpuWrites).Concat(setupWrites).ToArray())
            { MultiplicationWrites = updates.SelectMany(a => a.Script.MultiplicationWrites).Concat(multiplicationWrites).ToArray(), DivisionWrites = divisionWrites.ToArray(), ArithmeticReads = arithmeticReads.ToArray() };
        if (handler == 0x059115)
        {
            var subphase = memory.ReadByte(0xAC);
            var messages = new OriginalBattleVisualScript(data, memory);
            var presentation = new OriginalCounterattackPresentation(data, memory);
            if (subphase == 0)
            {
                if (memory.ReadWord(0x14E4) is 0x13A or 0xF8 or 0x101)
                {
                    if (!MessageComplete) return Result(OriginalBattleStateStatus.WaitingForMessage);
                    messages.StartSelected(0x3D); return Result(OriginalBattleStateStatus.SubphaseAdvanced);
                }
                memory.WriteWord(0x726, 65535);
                updates.Add(actors.ExecuteActorUpdate(0x1400)); updates.Add(actors.ExecuteActorUpdate(0x1440));
                if (!ConsumeActorReadiness()) return Result(OriginalBattleStateStatus.WaitingForActors);
                var message = new OriginalBattleResultApplication(data, memory, division).Apply();
                if (message != 65535) messages.StartSelected(message);
                memory.WriteByte(0xAC, 1); return Result(OriginalBattleStateStatus.SubphaseAdvanced);
            }
            if (subphase == 1)
            {
                if (memory.ReadWord(0x726) == 65535) memory.WriteWord(0x726, 60);
                if (!MessageComplete) return Result(OriginalBattleStateStatus.WaitingForMessage);
                if (memory.ReadByte(0xEA3) == 0x55)
                {
                    memory.WriteByte(0xC40, 0);
                    var source = new OriginalBattleGokuRoster(data, memory).Find(0x61);
                    if (source != 0xC20 && memory.ReadByte(source + 2) >= 3)
                    {
                        memory.WriteWord(0x14C3, source - 0xB00);
                        for (var i = 0; i < 32; i++) memory.WriteByte(0x1400 + i, memory.ReadByte(source + i));
                        memory.WriteByte(0x1420, 0x61); new OriginalBattlePortrait(data, memory).RefreshLeft();
                        presentation.LoadPalette(0x1400); memory.WriteByte(0x14C2, 1); memory.WriteByte(0x14FC, 0x80);
                        memory.WriteByte(0xAC, 2); return Result(OriginalBattleStateStatus.SubphaseAdvanced);
                    }
                }
                multiplicationWrites.AddRange(new OriginalBattleExit(data, memory).Execute().MultiplicationWrites);
                return Result(OriginalBattleStateStatus.BattleExited);
            }
            if (subphase == 2)
            {
                setupWrites.AddRange(new OriginalBattleEffectSetup(memory).Start(0x1C)); presentation.ResetScroll();
                memory.WriteByte(0xAC, 3); return Result(OriginalBattleStateStatus.SubphaseAdvanced);
            }
            if (memory.ReadByte(0xB7) != 0x1C) presentation.ResetScroll();
            updates.Add(actors.ExecuteActorUpdate(0x1400)); updates.Add(actors.ExecuteActorUpdate(0x1440));
            if (!ConsumeActorReadiness()) return Result(OriginalBattleStateStatus.WaitingForActors);
            if (memory.ReadByte(0xB7) == 0x1C)
            {
                memory.WriteByte(0x14FC, 0x80); setupWrites.AddRange(new OriginalBattleEffectSetup(memory).Start(0x1D));
                presentation.ResetScroll(); memory.WriteByte(0x1427, 2); memory.WriteByte(0x1467, 2);
                return Result(OriginalBattleStateStatus.SubphaseAdvanced);
            }
            var target = 0xB00 + memory.ReadWord(0x14C3);
            memory.WriteByte(target, 0x80); memory.WriteWord(target + 3, 0);
            multiplicationWrites.AddRange(new OriginalBattleExit(data, memory).Execute().MultiplicationWrites);
            return Result(OriginalBattleStateStatus.BattleExited);
        }
        if (handler == 0x059201)
        {
            var messages = new OriginalBattleVisualScript(data, memory);
            var side = memory.ReadByte(0x14C2) & 1;
            if (memory.ReadByte(0xAC) == 0)
            {
                updates.Add(actors.ExecuteActorUpdate(0x1400)); updates.Add(actors.ExecuteActorUpdate(0x1440));
                if (!MessageComplete) return Result(OriginalBattleStateStatus.WaitingForMessage);
                if (memory.ReadWord(0x14E4) == 0x45)
                {
                    memory.WriteByte(0xB6, (side ^ 1) + 3); messages.StartSelected(0x46);
                    return Result(OriginalBattleStateStatus.SubphaseAdvanced);
                }
                if (!ConsumeActorReadiness()) return Result(OriginalBattleStateStatus.WaitingForActors);
                memory.WriteByte(0xAC, 1); memory.WriteByte(0xB6, side + 3); messages.StartSelected(0x47);
                return Result(OriginalBattleStateStatus.SubphaseAdvanced);
            }
            if (!MessageComplete) return Result(OriginalBattleStateStatus.WaitingForMessage);
            if (memory.ReadWord(0x14E4) == 0x47)
            {
                memory.WriteByte(0xB6, (side ^ 1) + 3); messages.StartSelected(1);
                memory.WriteWord(0x14CF, (memory.ReadByte(0x2F) & 7) + 4); memory.WriteByte(0x14D1, 0);
                new OriginalBattleResultNumber(memory).FormatPendingDamage();
                return Result(OriginalBattleStateStatus.SubphaseAdvanced);
            }
            if (memory.ReadWord(0x14E4) == 1 && new OriginalBattleResultApplication(data, memory, division).ApplyDamage() != 1)
            {
                new OriginalBattleGokuRoster(data, memory).Remove(); memory.WriteByte(0x1429, 0x8F);
                memory.WriteByte(0x14E8, memory.ReadByte(0x14E8) + 1); messages.StartSelected(0x49);
                return Result(OriginalBattleStateStatus.SubphaseAdvanced);
            }
            new OriginalBattleCompletion(data, memory).CompleteTurn(); return Result(OriginalBattleStateStatus.Advanced);
        }
        if (handler == 0x058388)
        {
            multiplicationWrites.AddRange(new OriginalBattleEntry(data, memory).Execute());
            return Result(OriginalBattleStateStatus.Advanced);
        }
        if (handler == 0x05844E)
        {
            var selection = new OriginalBattleSelection(data, memory, division).Execute();
            multiplicationWrites.AddRange(selection.Math); divisionWrites.AddRange(selection.Division);
            arithmeticReads.AddRange(selection.Reads);
            return Result(selection.Status);
        }
        if (handler == 0x05872A)
        {
            var action = new OriginalBattleActionPresentation(data, memory, division).Execute();
            setupWrites.AddRange(action.Ppu); multiplicationWrites.AddRange(action.Math); divisionWrites.AddRange(action.Division);
            return Result(action.Status);
        }
        if (handler == 0x058DC4)
        {
            var rewards = new OriginalBattleRewards(data, memory).Execute();
            setupWrites.AddRange(rewards.Ppu); multiplicationWrites.AddRange(rewards.Math);
            return Result(rewards.Status);
        }
        if (handler == 0x0592A4)
        {
            updates.Add(actors.ExecuteActorUpdate(0x1400)); updates.Add(actors.ExecuteActorUpdate(0x1440));
            if (!ConsumeActorReadiness()) return Result(OriginalBattleStateStatus.WaitingForActors);
            var story = new OriginalBattleStoryController(data, memory).Execute();
            setupWrites.AddRange(story.Ppu); multiplicationWrites.AddRange(story.Math);
            return Result(story.Status);
        }
        if (handler == 0x0592C9)
        {
            updates.Add(actors.ExecuteActorUpdate(0x1400)); updates.Add(actors.ExecuteActorUpdate(0x1440));
            if (!ConsumeActorReadiness()) return Result(OriginalBattleStateStatus.WaitingForActors);
            multiplicationWrites.AddRange(new OriginalBattleStoryReturn(data, memory).Execute());
            var target = new OriginalBattleGokuRoster(data, memory).Find();
            memory.WriteByte(target + 0x18, memory.ReadByte(target + 0x18) | 0x70);
            memory.WriteByte(0x153B, 0); memory.WriteByte(0xB6, 5);
            memory.WriteByte(0xAC, 0); memory.WriteByte(0xAB, 1);
            return Result(OriginalBattleStateStatus.Advanced);
        }
        if (handler == 0x059281)
        {
            memory.WriteWord(0x726, 65535);
            updates.Add(actors.ExecuteActorUpdate(0x1400)); updates.Add(actors.ExecuteActorUpdate(0x1440));
            if (!ConsumeActorReadiness()) return Result(OriginalBattleStateStatus.WaitingForActors);
            memory.WriteByte(0xB6, 5); memory.WriteByte(0xAC, 0); memory.WriteByte(0xAB, 1);
            return Result(OriginalBattleStateStatus.Advanced);
        }
        if (handler is 0x0592FB or 0x059315)
        {
            updates.Add(actors.ExecuteActorUpdate(0x1400)); updates.Add(actors.ExecuteActorUpdate(0x1440));
            if (!ConsumeActorReadiness()) return Result(OriginalBattleStateStatus.WaitingForActors);
            if (handler == 0x0592FB)
            {
                var target = new OriginalBattleGokuRoster(data, memory).Find(1);
                memory.WriteByte(target, 0x80); memory.WriteWord(target + 3, 0);
            }
            else if (memory.ReadWord(0x14E4) != 0xC5)
            {
                memory.WriteByte(0x1E4, memory.ReadByte(0x1E4) - 1);
                var hits = memory.ReadByte(0x14CC);
                var index = hits < 9 ? 0 : hits < 21 ? 1 : hits < 35 ? 2 : hits < 49 ? 3 : 4;
                memory.WriteWord(0xB0C, memory.ReadWord(0xB0C) + data.ReadByte(0x059366 + index));
            }
            new OriginalBattleExit(data, memory).Execute();
            return Result(OriginalBattleStateStatus.BattleExited);
        }
        if (handler == 0x0590CC)
        {
            if (memory.ReadByte(0x14E4) == 0xE8 && memory.ReadByte(0xAC) != 0)
            {
                memory.WriteByte(0xAC, memory.ReadByte(0xAC) + 1);
                memory.WriteWord(0x1420, 0xA40F); memory.WriteWord(0x1422, 0x42);
                memory.WriteWord(0x1424, 0x40); memory.WriteWord(0x1426, 0x70);
                new OriginalCounterattackPresentation(data, memory).LoadPalette(0x1400);
                memory.WriteByte(0xB7, 0);
            }
            if (!MessageComplete) return Result(OriginalBattleStateStatus.WaitingForMessage);
            if (memory.ReadByte(0x14E4) == 0xEA)
            { memory.WriteByte(0x14E4, 0); memory.WriteByte(0xAB, 0x82); }
            else memory.WriteByte(0xAB, 1);
            return Result(OriginalBattleStateStatus.Advanced);
        }
        if (handler == 0x058AF1)
        {
            setupWrites.AddRange(new OriginalBattleFollowupDecision(data, memory).Execute());
            return Result(OriginalBattleStateStatus.Advanced);
        }
        if (handler == 0x058A25)
        {
            updates.Add(actors.ExecuteActorUpdate(0x1400)); updates.Add(actors.ExecuteActorUpdate(0x1440));
            if (!ConsumeActorReadiness()) return Result(OriginalBattleStateStatus.WaitingForActors);
            if (memory.ReadWord(0x726) == 65535) memory.WriteWord(0x726, 60);
            if (!MessageComplete) return Result(OriginalBattleStateStatus.WaitingForMessage);
            return Result(new OriginalBattlePostSkill(data, memory).ExecuteReady());
        }
        if (handler == 0x0589B8)
        {
            if (memory.ReadWord(0x726) == 65535 && memory.ReadByte(0xB6) < 2) memory.WriteWord(0x726, 1);
            updates.Add(actors.ExecuteActorUpdate(0x1400)); updates.Add(actors.ExecuteActorUpdate(0x1440));
            if (!ConsumeActorReadiness()) return Result(OriginalBattleStateStatus.WaitingForActors);
            var message = new OriginalBattleResultApplication(data, memory, division).Apply();
            message = new OriginalBattleResultMessage(data, memory).Select(message);
            if (message != 65535)
            {
                new OriginalBattleVisualScript(data, memory).StartSelected(message);
                if (memory.ReadByte(0x1D6) < 0x80)
                {
                    var low = memory.ReadByte(0x14E4);
                    if (low == 0x50)
                    {
                        memory.WriteByte(0x1640, memory.ReadByte(0x14D5));
                        if (memory.ReadByte(0x14D6) != 0) memory.WriteByte(0xB6, 4);
                    }
                    else if (low == 0x4D) memory.WriteByte(0x1642, memory.ReadByte(((memory.ReadByte(0x14C2) & 1) == 0 ? 0x1400 : 0x1440) + 1));
                    else if (low != 0x53) new OriginalBattleResultNumber(memory).FormatPendingDamage();
                }
            }
            memory.WriteByte(0xAC, 0); memory.WriteByte(0xAB, phase + 1);
            return Result(OriginalBattleStateStatus.Advanced);
        }
        if (handler == 0x05894A)
        {
            if (memory.ReadByte(0xB7) < 0x20)
            {
                if (!MessageComplete) return Result(OriginalBattleStateStatus.WaitingForMessage);
            }
            else if (memory.ReadWord(0x726) != 65535)
            {
                if (memory.ReadWord(0x726) != 1) return Result(OriginalBattleStateStatus.WaitingForPresentation);
                memory.WriteWord(0x726, 65535);
            }
            if (memory.ReadByte(0xB7) == 0x4C)
            {
                new OriginalBattleSkillSetup(data, memory, (a, b) =>
                {
                    multiplicationWrites.Add(new(0x4202, a)); multiplicationWrites.Add(new(0x4203, b));
                    division?.CompleteMultiplication(b);
                }, (register, value) =>
                {
                    divisionWrites.Add(new(register, value)); division?.Write(register, value);
                }).CalculateImmediateResult();
            }
            else new OriginalBattleSkillSetup(data, memory).CalculateImmediateResult();
            var presentation = new OriginalCounterattackPresentation(data, memory);
            presentation.ResetScroll(); presentation.InitializeActors();
            var effect = memory.ReadByte(0xB7);
            if (effect is >= 0x20 and < 0x70)
            {
                if (effect == 0x6B) memory.WriteByte(0xB0, 0);
                memory.WriteByte(0x1427, 2); memory.WriteByte(0x1467, 2);
            }
            else memory.WriteByte(0xB6, memory.ReadByte(0x14C2) & 1);
            memory.WriteByte(0x1541, 2); setupWrites.AddRange(new OriginalImpactAnimation(data, memory).StartTierGraphics(5));
            memory.WriteByte(0xAB, phase + 1);
            return Result(OriginalBattleStateStatus.Advanced);
        }
        if (handler == 0x058DAE)
        {
            if (!MessageComplete) return Result(OriginalBattleStateStatus.WaitingForMessage);
            if (memory.ReadWord(0x14E4) == 0xEF)
            {
                memory.WriteByte(0xAB, 2); setupWrites.AddRange(new OriginalBattleSelectionPresentation(data, memory).Start());
            }
            else new OriginalBattleCompletion(data, memory).CompleteTurn();
            return Result(OriginalBattleStateStatus.Advanced);
        }
        if (handler == 0x058CBA)
        {
            updates.Add(actors.ExecuteActorUpdate(0x1400)); updates.Add(actors.ExecuteActorUpdate(0x1440));
            if (!ConsumeActorReadiness()) return Result(OriginalBattleStateStatus.WaitingForActors);
            setupWrites.AddRange(new OriginalBattleFollowup(data, memory).ExecuteReady());
            return Result(OriginalBattleStateStatus.Advanced);
        }
        if (handler == 0x058BED)
        {
            var subphase = memory.ReadByte(0xAC);
            if (subphase == 0)
            {
                var opposing = (memory.ReadByte(0x14C2) & 1) == 0 ? 0x1440 : 0x1400;
                var hits = new OriginalBattleHitCalculation(data, memory);
                if ((memory.ReadByte(opposing) & 0x40) == 0 || memory.ReadWord(opposing + 3) == 0 || !hits.TryCounterattack())
                {
                    new OriginalBattleCompletion(data, memory).CompleteTurn();
                    return Result(OriginalBattleStateStatus.Advanced);
                }
                memory.WriteByte(0x14CC, memory.ReadByte(0x10));
                new OriginalBattleVisualScript(data, memory).StartSelected(0x57); memory.WriteByte(0xB6, 2);
                hits.AdvanceRepeatedTarget(); new OriginalBattleDamageCalculation(data, memory).Calculate();
                if (memory.ReadByte(0x14CD) == 0) memory.WriteByte(0x14CD, 1);
                memory.WriteByte(0xAC, 1);
                if ((memory.ReadByte(0x1420) | memory.ReadByte(0x1460)) >= 0x80)
                {
                    memory.WriteByte(0x1429, 0x8F); memory.WriteByte(0x1469, 0x8F);
                    return Result(OriginalBattleStateStatus.SubphaseAdvanced);
                }
                // 05:8C29 branches past the RTL when both actors are active,
                // entering subphase one's setup in this same update.
                subphase = 1;
            }
            if (subphase == 1)
            {
                memory.WriteByte(0xAC, 2); memory.WriteByte(0x1427, 2); memory.WriteByte(0x1467, 2); memory.WriteByte(0x14FC, 0x80);
                return Result(OriginalBattleStateStatus.SubphaseAdvanced);
            }
            if ((memory.ReadByte(0x1429) & 0x7F) != 0) return Result(OriginalBattleStateStatus.WaitingForPresentation);
            var presentation = new OriginalCounterattackPresentation(data, memory);
            setupWrites.AddRange(presentation.SelectEffect()); setupWrites.AddRange(presentation.StartHighPowerImpact());
            presentation.ResetScroll(); presentation.InitializeActors();
            memory.WriteByte(0x1429, 0); memory.WriteByte(0x1469, 0); memory.WriteByte(0xAC, 0); memory.WriteByte(0xAB, phase + 1);
            return Result(OriginalBattleStateStatus.Advanced);
        }
        if (handler == 0x058D71)
        {
            new OriginalBattleVisualScript(data, memory).StartSelected(0x3F);
            memory.WriteByte(0x14CC, new OriginalBattleHitCalculation(data, memory).Calculate());
            new OriginalBattleDamageCalculation(data, memory).Calculate();
            if (memory.ReadByte(0x14CD) == 0) memory.WriteByte(0x14CD, 1);
            memory.WriteByte(0xAC, 0); memory.WriteByte(0xAB, phase + 1);
            return Result(OriginalBattleStateStatus.Advanced);
        }
        if (handler is 0x058CA1 or 0x058DA7 or 0x0590B3)
        {
            if (handler is 0x058CA1 or 0x0590B3)
            {
                updates.Add(actors.ExecuteActorUpdate(0x1400)); updates.Add(actors.ExecuteActorUpdate(0x1440));
                if (!ConsumeActorReadiness()) return Result(OriginalBattleStateStatus.WaitingForActors);
            }
            if (!MessageComplete) return Result(OriginalBattleStateStatus.WaitingForMessage);
            new OriginalBattleCompletion(data, memory).CompleteTurn();
            return Result(OriginalBattleStateStatus.Advanced);
        }
        if ((handler is 0x058D92 or 0x058C70) && memory.ReadByte(0xAC) == 0)
        {
            if (!MessageComplete) return Result(OriginalBattleStateStatus.WaitingForMessage);
            memory.WriteByte(0xB6, memory.ReadByte(0x14C2) & 1);
            memory.WriteByte(0xAC, 1);
            return Result(OriginalBattleStateStatus.SubphaseAdvanced);
        }
        if (handler == 0x058D3A && memory.ReadByte(0xAC) == 0)
        {
            new OriginalBattleVisualScript(data, memory).StartSelected(0xED);
            memory.WriteByte(0xB6, 3); memory.WriteByte(0xAC, 1);
            return Result(OriginalBattleStateStatus.SubphaseAdvanced);
        }
        if (handler != 0x058D92)
        {
            updates.Add(actors.ExecuteActorUpdate(0x1400));
            updates.Add(actors.ExecuteActorUpdate(0x1440));
            if (!ConsumeActorReadiness()) return Result(OriginalBattleStateStatus.WaitingForActors);
            if ((handler is 0x058BD4 or 0x058D3A) && !MessageComplete) return Result(OriginalBattleStateStatus.WaitingForMessage);
        }
        if (handler is 0x058BB3 or 0x058C70 or 0x058D3A)
        {
            var message = new OriginalBattleResultApplication(data, memory, division).Apply();
            new OriginalBattleVisualScript(data, memory).StartSelected(message);
            new OriginalBattleResultNumber(memory).FormatPendingDamage();
            if (handler != 0x058C70) memory.WriteByte(0xAC, 0);
        }
        memory.WriteByte(0xAB, phase + 1);
        return Result(OriginalBattleStateStatus.Advanced);
    }

    // 05:9488 exits its caller on any nonzero byte, not only on the message engine's active bit.
    public bool MessageComplete => memory.ReadByte(0x71B) == 0;

    // 05:DFE3. Callers must return immediately on false, retaining all earlier actor updates.
    public bool ConsumeActorReadiness()
    {
        if ((memory.ReadByte(0xB8) & 0xC0) != 0xC0) return false;
        for (var address = 0x1502; address <= 0x1505; address++) memory.WriteByte(address, 0);
        return true;
    }
}


public sealed record OriginalBattleStateTick(int PhaseBefore, int PhaseAfter, int Handler, OriginalBattleStateStatus Status,
    IReadOnlyList<OriginalActorUpdateTick> Actors, IReadOnlyList<OriginalPpuWrite> PpuWrites)
{
    public IReadOnlyList<OriginalMultiplicationWrite> MultiplicationWrites { get; init; } = [];
    public IReadOnlyList<OriginalDivisionWrite> DivisionWrites { get; init; } = [];
    public IReadOnlyList<OriginalArithmeticRead> ArithmeticReads { get; init; } = [];
}
