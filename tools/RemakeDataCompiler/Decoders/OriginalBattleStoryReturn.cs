using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

internal sealed class OriginalBattleStoryReturn(OriginalEffectData data, EffectVmMemory memory)
{
    // 03:8683, called by 05:C45F with A=0. This search uses roster identity,
    // unlike the subsequent battle search, which resolves the displayed form.
    public IReadOnlyList<OriginalMultiplicationWrite> Execute()
    {
        memory.WriteByte(0, 0);
        var target = 0xC20;
        for (var slot = 0xB00; slot < 0xC20; slot += 32)
            if (memory.ReadByte(slot) >= 0xC0 && memory.ReadByte(slot + 0x1C) == 0)
            { target = slot; break; }
        if (target == 0xC20 || memory.ReadByte(target + 2) < 0x2F || memory.ReadByte(0xEA3) != 0x56)
            return [];
        if (memory.ReadByte(0x1BB) >= memory.ReadByte(0xD9A))
        {
            for (var slot = 0xB00; slot < 0xC20; slot += 32)
                if (memory.ReadByte(slot) >= 0xC0) memory.WriteByte(0, memory.ReadByte(0) + 1);
            if (memory.ReadByte(0) >= memory.ReadByte(0xD9A)) return [];
        }

        // 03:85F0 reloads the form's level/BP/HP/Ki/speed and battler defense.
        memory.WriteByte(target + 1, data.ReadByte(0x03867B));
        memory.WriteWord(0x22, target - 0xB00);
        memory.WriteByte(2, 2);
        var pointer = data.ReadWord(0x02C13B);
        memory.WriteWord(0, pointer);
        var level = data.ReadByte(0x03850E);
        memory.WriteByte(target + 2, level + 1);
        var stats = 0x020000 + pointer + level * 11;
        memory.WriteWord(target + 7, data.ReadWord(stats));
        memory.WriteByte(target + 9, data.ReadByte(stats + 2));
        memory.WriteWord(target + 10, data.ReadWord(stats + 6));
        memory.WriteWord(target + 3, data.ReadWord(stats + 6));
        memory.WriteWord(target + 12, data.ReadWord(stats + 8));
        memory.WriteWord(target + 5, data.ReadWord(stats + 8));
        memory.WriteByte(target + 14, data.ReadByte(stats + 10));
        var identity = memory.ReadByte(target + 1);
        memory.WriteByte(target + 0x17, data.ReadByte(0x02B21D + identity * 14));
        memory.WriteByte(target + 0x1B, 6);
        memory.WriteByte(0x4C02, memory.ReadByte(target + 9));
        memory.WriteWord(0x4C00, memory.ReadWord(target + 7));
        memory.WriteByte(target, memory.ReadByte(target) & 0xD9);
        memory.WriteByte(0xC36, 0); memory.WriteByte(0xC37, 0);
        return [new(0x4202, (byte)level), new(0x4203, 11), new(0x4202, (byte)identity), new(0x4203, 14)];
    }
}
