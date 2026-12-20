using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

internal static class OriginalFieldEncounterTransition
{
    // 00:97E9 is shared by random encounters and field command 11.
    public static void RequestBattle(EffectVmMemory memory)
    {
        memory.WriteByte(0x716, 0xA1); memory.WriteByte(0x24, 2); memory.WriteByte(0x27, 2);
        memory.WriteByte(0x25, 3); memory.WriteByte(0x26, 4);
    }

    // 02:D314 advances an active field effect, retaining the original scratch byte.
    public static void AdvanceEffect(EffectVmMemory memory)
    {
        if (memory.ReadByte(0x1AE) < 128) return;
        var value = (memory.ReadByte(0x1AE) + 1) & 255;
        memory.WriteByte(0x1AE, value); memory.WriteByte(0, value & 7);
        if ((value & 7) >= (memory.ReadByte(0x1AF) == 0x10 ? 4 : 7)) memory.WriteByte(0x1AE, 0);
    }
}
