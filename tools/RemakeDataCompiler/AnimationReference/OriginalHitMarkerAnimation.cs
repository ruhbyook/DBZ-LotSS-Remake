using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

public sealed class OriginalHitMarkerAnimation(OriginalEffectData data, EffectVmMemory memory)
{
    // 05:C2B3 and 05:C3FB. The last frame is drawn before the marker is disabled.
    public int ExecuteTick()
    {
        var kind = memory.ReadByte(0x1552);
        if (kind == 0) return 0;
        var key = kind == 0x80 ? (memory.ReadByte(0x1553) >> 1) & 1 : kind;
        memory.WriteWord(0x0C, memory.ReadWord(0x1554));
        memory.WriteWord(0x0A, memory.ReadWord(0x1556));
        var sprites = new OriginalSpriteLayoutWriter(data, memory).AppendImpactLayout((key * 2) & 0xFF);
        var timer = (memory.ReadByte(0x1553) - 1) & 0xFF;
        memory.WriteByte(0x1553, timer);
        if (timer == 0) memory.WriteByte(0x1552, 0);
        return sprites;
    }
}
