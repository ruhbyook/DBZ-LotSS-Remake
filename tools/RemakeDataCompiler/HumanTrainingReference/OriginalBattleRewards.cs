using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

internal sealed class OriginalBattleRewards(OriginalEffectData data, EffectVmMemory memory)
{
    private readonly List<OriginalPpuWrite> ppu = [];
    private readonly List<OriginalMultiplicationWrite> math = [];
    private int B(int a) => memory.ReadByte(a);
    private void B(int a, int v) => memory.WriteByte(a, v);
    private int W(int a) => memory.ReadWord(a);
    private void W(int a, int v) => memory.WriteWord(a, v);
    private void Multiply(byte a, byte b) { math.Add(new(0x4202, a)); math.Add(new(0x4203, b)); }
    private void Music(int id) { B(0x1306, id); B(0x1308, 0); if ((id & 255) == 0x88) B(0x1318, id >> 8); }
    private void Message(int id) => new OriginalBattleVisualScript(data, memory).StartSelected(id);
    private void Number(int value) { W(0, value); B(2, value >> 16); new OriginalBattleResultNumber(memory).FormatValue(value); }
    private void Advance() => B(0xAC, B(0xAC) + 1);
    private bool Won => B(0x15FA) == 0x80 || (B(0x1E7) & 2) != 0;

    public (OriginalBattleStateStatus Status, IReadOnlyList<OriginalPpuWrite> Ppu, IReadOnlyList<OriginalMultiplicationWrite> Math) Execute()
    {
        ppu.Clear(); math.Clear();
        var target = data.ReadWord(0x058DCE + ((B(0xAC) * 2) & 255));
        var status = target switch
        {
            0x8DDA => Start(), 0x8EF8 => RewardMessage(), 0x8F3A => GiveItem(),
            0x8FAA => GiveExperience(), 0x8F95 => LevelMessage(),
            0x8F8E => B(0x71B) != 0 ? OriginalBattleStateStatus.WaitingForMessage : Finish(),
            _ => throw new NotSupportedException($"Battle rewards subphase targets unmapped ${target:X4}.")
        };
        return (status, ppu.ToArray(), math.ToArray());
    }

    private OriginalBattleStateStatus Start()
    {
        OriginalBattlePartyPower.Restore(memory);
        for (var actor = 0xB00; actor < 0xC20; actor += 32)
        {
            B(actor + 1, B(actor + 1) switch { 0x10 => 9, 0x11 => 15, 0x4D => 0x42, var id => id });
            B(actor, B(actor) & 0xFD);
        }
        if (!Won)
        {
            if (B(0xEA3) == 0x51) { B(0xB00, B(0xB00) | 0x40); W(0xB03, 1); return Finish(); }
            if (B(0x1D6) >= 128) { Message(0x49); Advance(); return OriginalBattleStateStatus.SubphaseAdvanced; }
            if (B(0xEA3) != 0x26 || (B(0xE20) & B(0xE40) & 0x40) != 0) return Finish();
            Message(0x107); Advance(); return OriginalBattleStateStatus.SubphaseAdvanced;
        }
        B(0x14C2, 0); Music(2);
        if ((B(0x1D6) & 0x40) != 0) return Finish();
        if (B(0x1D6) >= 128 && (B(0x1E7) & 2) == 0)
        {
            var levels = new OriginalPlayerLevelProgression(data, memory, Multiply);
            levels.SeedNextThreshold(0xB00); levels.SeedNextThreshold(0xB00);
            B(0xB02, B(0xB02) - 2); levels.ApplyExperience(0xB00);
            Number(B(0xB02)); Message(0x65); B(0xAC, 5); Music(3);
            return OriginalBattleStateStatus.SubphaseAdvanced;
        }
        if (memory.ReadLong(0x14F3) == 0)
        {
            if ((B(0x1E7) & 2) == 0) return Finish();
            W(0x14F3, B(0x1D6) >= 128 ? 0x20 : B(0xEA3) == 0x52 ? 0xC8 : 0x30);
            if (B(0x15FA) == 0x82) { Message(0xA8); Advance(); return OriginalBattleStateStatus.SubphaseAdvanced; }
            B(0xB00, B(0xB00) | 0x40); W(0xB03, 6); Advance(); return OriginalBattleStateStatus.SubphaseAdvanced;
        }
        if (B(0xEA3) is not (0x38 or 0x53 or 0x54 or 0x55))
        {
            W(0, 0xB00); B(2, 0); new OriginalBattleRoster(data, memory).CountEligible(0xB00, 0);
            var value = ((B(0x1441) - 0x55) & 255); if (value == 0) value = 1;
            Number((value * 10) & 255);
            Message(B(0x1D6) >= 128 ? 0xA6 : B(0x10) < 2 ? 0x5F : 0x60);
        }
        Advance(); return OriginalBattleStateStatus.SubphaseAdvanced;
    }

    private OriginalBattleStateStatus RewardMessage()
    {
        if (B(0x71B) != 0) return OriginalBattleStateStatus.WaitingForMessage;
        if (!Won)
        {
            if (B(0x1D6) >= 128) return Finish();
            Message(0x108); Advance(); return OriginalBattleStateStatus.SubphaseAdvanced;
        }
        Message(B(0xEA3) is 0x53 or 0x54 ? 0x13F : 0x61); Number(memory.ReadLong(0x14F3));
        SelectDrops(); Advance(); return OriginalBattleStateStatus.SubphaseAdvanced;
    }

    private void SelectDrops()
    {
        var pointer = (0x934E + B(0xEA3) * 4) & 65535; W(0, pointer); B(2, 0x1D);
        B(0x14F6, 255); B(0x14F7, 255); B(0x14F8, 255); B(0x10, B(0x2F) & 15);
        var output = 0;
        for (var i = 0; i < 4; i += 2)
        {
            var threshold = data.ReadByte(0x1D0000 + pointer + i);
            if (threshold > B(0x10)) { B(0x10, 15); B(0x14F6 + output++, data.ReadByte(0x1D0000 + pointer + i + 1)); }
            else B(0x10, B(0x10) - threshold);
        }
        if (B(0xEA3) == 0x36 && B(0x14F6) == 255) B(0x14F6, 2);
        else if (B(0xEA3) == 0x68) B(0x14F8, 11);
    }

    private OriginalBattleStateStatus GiveItem()
    {
        if (B(0x71B) != 0) return OriginalBattleStateStatus.WaitingForMessage;
        if (!Won) return Finish();
        if (B(0x15FA) == 128 && B(0x1B2) < 24)
            for (var i = 0; i < 3; i++)
            {
                var item = B(0x14F6 + i); if (item == 255) continue;
                B(0x14F6 + i, 255); Message(0x64); B(0x1641, 0x40); B(0x1640, item);
                B(0x100 + ((B(0x1B2) * 2) & 255), item); B(0x1B2, B(0x1B2) + 1);
                OriginalSoundQueue.Enqueue(memory, 15); return OriginalBattleStateStatus.SubphaseAdvanced;
            }
        W(0x14F9, 0); Advance(); return OriginalBattleStateStatus.SubphaseAdvanced;
    }

    private OriginalBattleStateStatus GiveExperience()
    {
        if (B(0x71B) != 0) return OriginalBattleStateStatus.WaitingForMessage;
        B(0x1F, 0); var offset = W(0x14F9); if (offset >= 0x120) return Finish();
        var actor = 0xB00 + offset;
        if ((B(actor) & 0x40) != 0 && B(actor + 1) != 0x4A)
        {
            var experience = memory.ReadLong(actor + 15) + memory.ReadLong(0x14F3);
            W(actor + 15, experience); B(actor + 17, experience >> 16);
            new OriginalPlayerLevelProgression(data, memory, Multiply).ApplyExperience(actor);
        }
        W(0x14F9, offset + 32);
        if (B(0x1F) < 128) return OriginalBattleStateStatus.SubphaseAdvanced;
        Music(3); var display = B(0x1420); B(0x1401, B(actor + 1)); B(0x1420, B(actor + 1)); B(0x1402, B(actor + 2));
        new OriginalBattlePortrait(data, memory).RefreshLeft(); B(0x1420, display); Advance();
        return OriginalBattleStateStatus.SubphaseAdvanced;
    }

    private OriginalBattleStateStatus LevelMessage()
    {
        B(0xAC, B(0xAC) - 1); Number(B(0x1402)); Message(0x65); return OriginalBattleStateStatus.SubphaseAdvanced;
    }

    private OriginalBattleStateStatus Finish()
    {
        var presentation = new OriginalCounterattackPresentation(data, memory, Multiply);
        if (Won && B(0x1441) is 0x1E or 0x35 or 0x37)
        {
            B(0x14C2, 1); B(0x153C, 0); Music(B(0x15DB) | 0x40);
            var message = B(0x1441) == 0x1E ? 0x13A : B(0x1441) == 0x35 ? 0xF8 : 0x101;
            W(0x14E0, message); Message(message); presentation.ResetScroll(); B(0xB0, 0); presentation.InitializeActors();
            B(0x1427, 2); B(0x1467, 2); ppu.AddRange(new OriginalBattleEffectSetup(memory).Start(0x2A));
            B(0xAB, 0x16); B(0xB6, 4); B(0xAC, 0); return OriginalBattleStateStatus.Advanced;
        }
        if (Won && B(0xEA3) == 0x14)
        {
            var actor = new OriginalBattleGokuRoster(data, memory).Find(1);
            if (actor != 0xC20)
            {
                B(0x153B, 0); W(0x14C3, actor - 0xB00);
                for (var i = 0; i < 32; i++) B(0x1400 + i, B(actor + i));
                B(0x14C2, 1); presentation.ResetScroll(); B(0xB0, 0); presentation.InitializeActors();
                B(0x1427, 2); B(0x1467, 2); ppu.AddRange(new OriginalBattleEffectSetup(memory).Start(0x69));
                Music(4); B(0xAB, 0x1B); B(0xAC, 0); return OriginalBattleStateStatus.Advanced;
            }
        }
        math.AddRange(new OriginalBattleExit(data, memory).Execute().MultiplicationWrites);
        return OriginalBattleStateStatus.BattleExited;
    }
}
