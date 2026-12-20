using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

internal static class OriginalBattlePartyPower
{
    // 01:FE7E restores the saved power of participating physical party records.
    internal static void Restore(EffectVmMemory memory)
    {
        for (var actor = 0xB00; actor < 0xC20; actor += 32)
        {
            if (memory.ReadByte(actor) < 0xC0) continue;
            var id = memory.ReadByte(actor + 0x1C); var index = (id * 3) & 255;
            memory.WriteByte(0, id);
            memory.WriteWord(actor + 7, memory.ReadWord(0x4C00 + index));
            memory.WriteByte(actor + 9, memory.ReadByte(0x4C02 + index));
        }
    }
}
