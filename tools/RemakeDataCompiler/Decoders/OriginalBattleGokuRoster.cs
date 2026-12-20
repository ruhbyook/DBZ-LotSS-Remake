using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

internal sealed class OriginalBattleGokuRoster(OriginalEffectData data, EffectVmMemory memory)
{
    // AE95 searches participating slots by base identity and returns the sentinel on failure.
    public int Find(int identity = 0)
    {
        memory.WriteByte(0, identity);
        for (var slot = 0; slot < 0x120; slot += 32)
            if ((memory.ReadByte(0xB00 + slot) & 0x40) != 0 &&
                (data.ReadByte(0x0D8200 + (memory.ReadByte(0xB01 + slot) & 127)) & 127) == identity)
                return 0xB00 + slot;
        return 0xC20;
    }

    public void Remove()
    {
        var target = Find();
        memory.WriteByte(target, memory.ReadByte(target) & 0xBF); memory.WriteWord(target + 3, 0);
    }
}
