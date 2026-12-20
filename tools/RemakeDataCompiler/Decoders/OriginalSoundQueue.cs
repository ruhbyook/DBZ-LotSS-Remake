using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

public static class OriginalSoundQueue
{
    // 04:85B6. Even the reset request is dropped when all eight slots are occupied.
    public static void Enqueue(EffectVmMemory memory, int id)
    {
        ArgumentNullException.ThrowIfNull(memory);
        if ((uint)id > 255) throw new ArgumentOutOfRangeException(nameof(id));
        for (var i = 0; i < 8; i++)
        {
            if (memory.ReadByte(0x1309 + i) != 0) continue;
            if (id == 0x80)
            {
                for (var j = 0; j < 8; j++) memory.WriteByte(0x1309 + j, 0);
                memory.WriteByte(0x1309, 0x80); memory.WriteByte(0x1313, 0);
            }
            else memory.WriteByte(0x1309 + i, id);
            return;
        }
    }
}
