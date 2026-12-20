using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

public sealed class OriginalActorPalettePulse(OriginalEffectData data, EffectVmMemory memory)
{
    // 05:C0ED/C116: independent of the remembered effect palettes at 05:F9B0.
    public int ExecuteTick()
    {
        var updates = 0;
        for (var lane = 0; lane < 2; lane++)
        {
            var control = memory.ReadByte(0x153B + lane);
            if (control == 0) continue;
            if (control == 0x80) memory.WriteByte(0x153B + lane, 0);
            var kind = control & 0x7F;
            memory.WriteByte(0, kind);
            var clock = memory.ReadByte(0x4F);
            var destination = 0x320 + lane * 0x20;
            if (kind == 0 || (clock & 4) == 0)
            {
                for (var offset = 0; offset < 32; offset++)
                    memory.WriteByte(destination + offset, memory.ReadByte(0x1701 + lane * 0x20 + offset));
            }
            else
            {
                if ((clock & 3) != 0) continue;
                memory.WriteWord(0, kind * 4); memory.WriteWord(2, 15);
                for (var offset = 0; offset < 32; offset += 2)
                {
                    var color = memory.ReadWord(destination + offset);
                    var delta = data.ReadWord(0x05C1B8 + kind * 4 + (color == 0 ? 2 : 0));
                    var red = Math.Min(31, (color & 31) + (delta & 31));
                    var green = Math.Min(31, ((color >> 5) & 31) + ((delta >> 5) & 31));
                    var blue = Math.Min(31, ((color >> 10) & 31) + ((delta >> 10) & 31));
                    memory.WriteWord(4, delta); memory.WriteWord(6, delta & 0x7C00);
                    memory.WriteWord(0x10, red | (green << 5));
                    memory.WriteWord(destination + offset, red | (green << 5) | (blue << 10));
                    memory.WriteWord(2, memory.ReadWord(2) - 1);
                }
            }
            memory.WriteByte(0x715, memory.ReadByte(0x715) + 1);
            updates++;
        }
        return updates;
    }
}
