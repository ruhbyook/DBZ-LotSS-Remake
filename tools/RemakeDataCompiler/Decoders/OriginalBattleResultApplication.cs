using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

// 05:A435 result paths, including A581 skill effects and their nonlocal returns.
public sealed class OriginalBattleResultApplication
{
    private readonly OriginalEffectData data;
    private readonly EffectVmMemory memory;
    private readonly OriginalBattleEffectSetup effects;
    private readonly OriginalDivisionRegisters? division;

    public OriginalBattleResultApplication(OriginalEffectData data, EffectVmMemory memory, OriginalDivisionRegisters? division = null)
    {
        _ = new OriginalBattleVisualScript(data, memory); effects = new(memory);
        this.data = data; this.memory = memory; this.division = division;
    }

    public int Apply()
    {
        var side = memory.ReadByte(0x14C2) & 1; var target = side == 0 ? 0x1440 : 0x1400;
        memory.WriteByte(0xB6, (side ^ 1) + 3); memory.WriteByte(0x1527, 0); memory.WriteByte(0x1528, 0);
        if (memory.ReadByte(0x1D6) < 0x80 && IsTransformed(memory.ReadByte(target + 1)) && !IsTransformed(memory.ReadByte(target + 0x20)))
        {
            // A52E discards its own return so the remainder of A435 is bypassed, even on a miss.
            memory.WriteByte(target + 1, memory.ReadByte(target + 0x20));
            RestoreBattlePower(target); return 0x40;
        }
        if (memory.ReadByte(0x1D6) < 0x80 && new OriginalBattleSkillApplication(data, memory, KnockOut, division).Apply() is { } skillMessage)
            return skillMessage;
        if (memory.ReadByte(0x14CC) == 0) return 4;
        var rank = memory.ReadByte(0x14CD);
        if (rank == 0) return 7;
        if (rank == 1 || memory.ReadLong(0x14CF) == 0) return 3;

        return ApplyDamage();
    }

    // 05:A46B can also be entered directly by the staged phase-17 sequence.
    internal int ApplyDamage()
    {
        var side = memory.ReadByte(0x14C2) & 1; var target = side == 0 ? 0x1440 : 0x1400;

        var skip = memory.ReadByte(0x1700) & 3;
        var protectedTarget = skip == 3 || skip == 1 && target == 0x1400 || skip == 2 && target == 0x1440;
        var carry = true;
        if (!protectedTarget)
        {
            var hp = memory.ReadWord(target + 3); var damage = memory.ReadWord(0x14CF);
            memory.WriteWord(target + 3, hp - damage);
            carry = hp >= damage && memory.ReadByte(0x14D1) == 0;
        }
        if (carry && memory.ReadWord(target + 3) != 0)
        {
            if (target == 0x1440) ApplyStagedThreshold();
            return 1;
        }
        if (target == 0x1440 && memory.ReadByte(0xEA3) == 0x51 && memory.ReadByte(0x15F1) != 2)
        { memory.WriteWord(target + 3, 1); return 1; }

        KnockOut(target);
        if (side != 0) return 2;
        var scenario = memory.ReadByte(0xEA3);
        if (scenario == 0x59 || scenario is >= 0x53 and < 0x58 && scenario != 0x56) return 1;
        if (memory.ReadByte(0x14E8) != 2) return 0x67;
        new OriginalBattleGokuRoster(data, memory).Remove();
        memory.WriteByte(0x1489, 0x8F); return 0x4A;
    }

    private bool IsTransformed(int id) => (data.ReadByte(0x0D8200 + (id & 0x7F)) & 0x80) != 0;
    private int BaseIdentity(int id) => data.ReadByte(0x0D8200 + (id & 0x7F)) & 0x7F;

    private void ApplyStagedThreshold()
    {
        var threshold = memory.ReadByte(0x1441) switch { 0x35 => 300, 0x36 => 20, 0x1E => 30, 0x37 => 50, _ => -1 };
        if (threshold < memory.ReadWord(0x1443)) return;
        memory.WriteWord(0x1443, threshold); memory.WriteByte(0x1440, 0); AddOpponentReward();
    }

    private void AddOpponentReward()
    {
        // 1D:17C1 is a low-WRAM mirror containing the encounter's original enemy identities.
        var id = memory.ReadByte(0x17C1 + (memory.ReadWord(0x14C5) >> 5));
        memory.WriteWord(0, id * 2);
        var address = 0x02B21F + id * 14;
        var reward = data.ReadWord(address) | data.ReadByte(address + 2) << 16;
        WriteLong(0x14F3, memory.ReadLong(0x14F3) + reward);
    }

    internal void KnockOut(int target)
    {
        memory.WriteByte(target == 0x1400 ? 0x153B : 0x153C, 0x83);
        if (target == 0x1440) AddOpponentReward();
        memory.WriteByte(target, memory.ReadByte(target) & 0xBF); memory.WriteWord(target + 3, 0);
        effects.Start(0x1E);
        if (target == 0x1440)
        {
            if (memory.ReadByte(0x14EE) == 0) memory.WriteByte(0xEA0, memory.ReadByte(0xEA0) - 1);
            return;
        }
        var identity = BaseIdentity(memory.ReadByte(target + 1));
        memory.WriteWord(0, 1);
        for (var i = 0; i < 7; i++)
        {
            if (data.ReadByte(0x05AA0B + i) == identity)
            { memory.WriteByte(0x14D2, memory.ReadByte(0x14D2) | memory.ReadByte(0)); return; }
            memory.WriteByte(0, memory.ReadByte(0) << 1);
        }
        memory.WriteByte(0, 0);
    }

    private void RestoreBattlePower(int target)
    {
        WriteLong(0x17EA, memory.ReadLong(target + 7)); memory.WriteWord(0x17ED, 0);
        memory.WriteWord(0x17EF, 10); memory.WriteWord(0x17F1, 0); memory.WriteByte(0x17F3, 0);
        new OriginalBattleArithmetic(memory).Divide40();
        WriteLong(target + 7, memory.ReadLong(0x17EA));
    }

    private void WriteLong(int address, int value) { memory.WriteWord(address, value); memory.WriteByte(address + 2, value >> 16); }
}
