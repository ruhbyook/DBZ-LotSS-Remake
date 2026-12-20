using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

public sealed class OriginalBattleRoster
{
    private readonly OriginalEffectData data;
    private readonly EffectVmMemory memory;

    public OriginalBattleRoster(OriginalEffectData data, EffectVmMemory memory)
    {
        _ = new OriginalBattleVisualScript(data, memory); this.data = data; this.memory = memory;
    }

    // Shared 05:B663/B655 loop. The latter skips the selected record before checking the boundary.
    public int CountEligible(int pointer, int cursor, bool skipFirst = false)
    {
        var count = 0;
        bool Advance()
        {
            cursor = ((cursor & 0xFFE0) + 0x20) & 65535;
            var next = (pointer + cursor) & 65535;
            return next < (next < 0xE00 ? 0xC20 : 0xEA0);
        }
        if (!skipFirst || Advance())
        {
            do
            {
                var address = (pointer + cursor) & 65535;
                if ((memory.ReadByte(address) & 0x40) != 0 && (address >= 0xE00 || memory.ReadByte(address + 0x18) >= 0x80)) count++;
            } while (Advance());
        }
        memory.WriteWord(0x10, count); return count;
    }

    public int ResolveDefeatHandler()
    {
        if (memory.ReadByte(0xEA3) == 0x26) return 0x050000 | data.ReadWord(0x05A17F + 20);
        var context = memory.ReadByte(0x1A0);
        if (memory.ReadByte(0x1A1) >= 0x80) context = data.ReadByte(0x06F98D + memory.ReadByte(0x1BD));
        var selector = data.ReadByte(0x05A15F + (context & 31));
        return 0x050000 | data.ReadWord(0x05A17F + ((selector * 2) & 255));
    }

    // 05:A136. Zero means the caller continues, independently of the accumulator value.
    public OriginalBattleDefeatCheck CheckPlayerDefeat()
    {
        var handler = ResolveDefeatHandler(); (int Value, bool Zero, int Offset) result;
        switch (handler)
        {
            case 0x05A1B0:
                memory.WriteWord(0, 0); memory.WriteByte(2, 0);
                result = CountEligible(0, 0xB00) == 0 ? (255, false, 0xB00) : (0, true, 0xB00); break;
            case 0x05A1C7:
                result = memory.ReadByte(0xEA3) == 5 && (memory.ReadByte(0xE00) & 0x40) == 0 ? PlayerClass(1) : PlayerClass(0);
                if (!(memory.ReadByte(0xEA3) == 5 && (memory.ReadByte(0xE00) & 0x40) == 0) && result.Zero) result = PlayerClass(1);
                break;
            case 0x05A1E2:
                result = PlayerClass(0); if (!result.Zero) result = PlayerClass(1); break;
            case 0x05A1EF: result = PlayerClass(9); break;
            case 0x05A1F5:
                result = PlayerClass(9); if (result.Zero) result = PlayerClass(1); break;
            case 0x05A202:
                result = PlayerClass(0); if (result.Zero) result = PlayerClass(9); break;
            case 0x05A20F:
                result = PlayerClass(0); if (!result.Zero) result = PlayerClass(9); break;
            case 0x05A223: result = Scenario26Enemies(); break;
            case 0x05A23A: result = PlayerClass(0); break;
            case 0x05A240: result = PlayerClass(1); break;
            case 0x05A21C:
                result = PlayerClass(9); if (result.Zero) result = Scenario26Enemies(); break;
            case 0x05A197:
                result = PlayerClass(9);
                if (!result.Zero)
                {
                    result = PlayerClass(0);
                    if (result.Zero && result.Offset == 0x120) result = (255, false, result.Offset);
                }
                break;
            default: throw new NotSupportedException($"Unmapped player-defeat predicate ${handler:X6}.");
        }
        return new(handler, result.Value, result.Zero);
    }

    private (int Value, bool Zero, int Offset) PlayerClass(int identity)
    {
        memory.WriteByte(0, identity); memory.WriteByte(1, 0);
        for (var offset = 0; offset < 0x120; offset += 0x20)
        {
            var flags = memory.ReadByte(0xB00 + offset);
            if (BaseIdentity(memory.ReadByte(0xB01 + offset)) == identity && flags >= 0x80)
            {
                var value = (flags & 0x40) ^ 0x40;
                return (value, value == 0, offset);
            }
            if ((flags & 0xC0) == 0xC0) memory.WriteByte(1, memory.ReadByte(1) + 1);
        }
        return memory.ReadByte(1) == 0 ? (255, false, 0x120) : (0, true, 0x120);
    }

    private (int Value, bool Zero, int Offset) Scenario26Enemies()
    {
        if (memory.ReadByte(0xEA3) != 0x26) return (0, true, 0);
        var first = EnemyClass(0x23);
        return first.Zero ? EnemyClass(0x24) : first;
    }

    private (int Value, bool Zero, int Offset) EnemyClass(int identity)
    {
        memory.WriteByte(0, identity);
        for (var offset = 0; offset < 0xA0; offset += 0x20)
            if ((memory.ReadByte(0xE00 + offset) & 0x40) != 0 && BaseIdentity(memory.ReadByte(0xE01 + offset)) == identity)
                return (identity, true, offset);
        return (255, false, 0xA0);
    }

    private int BaseIdentity(int id) => data.ReadByte(0x0D8200 + (id & 127)) & 127;
}

public sealed record OriginalBattleDefeatCheck(int Handler, int Accumulator, bool Zero);
