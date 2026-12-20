using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

public sealed class OriginalActorShadows(OriginalEffectData data, EffectVmMemory memory)
{
    // 05:C2E2/C341. Only the two primary actors receive ground shadows.
    public int ExecuteTick()
    {
        var effect = memory.ReadByte(0xB7);
        if (effect == 0x12) return 0;
        if ((memory.ReadByte(0x1506) & 3) == 1 && effect < 0x70)
        {
            if (effect == 0x1F)
            {
                if (memory.ReadByte(0x14C1) is not (0x13 or 0x17)) return 0;
            }
            else if (effect >= 0x15 && effect is not (0x1A or 0x1B)) return 0;
        }
        var nearGround = (memory.ReadByte(0xB0) & 4) != 0;
        memory.WriteWord(0x35, memory.ReadWord(nearGround ? 0x17E1 : 0x17E5));
        memory.WriteWord(0x17EA, nearGround ? 0x70 : 0x1C8);
        var count = Draw(0x1400) + Draw(0x1440);
        memory.WriteWord(0x35, 0);
        return count;
    }

    private int Draw(int actor)
    {
        var identity = memory.ReadByte(actor + 0x20);
        if (memory.ReadByte(actor + 0x29) != 0 || identity >= 0x80) return 0;
        memory.WriteWord(0, 0xFD79 + identity * 2); memory.WriteByte(2, 1);
        var baseline = memory.ReadWord(0x17EA);
        var x = memory.ReadWord(actor + 0x24);
        if (memory.ReadByte(actor + 0x34) is 0 or 5) x = (x - 2) & 0xFFFF;
        memory.WriteWord(0x0C, x);
        // 05:C362/C3C7 retain the actor Y and then its scrolled Y in scratch.
        memory.WriteWord(0x0E, memory.ReadWord(actor + 0x26));
        memory.WriteWord(0x0A, baseline + data.ReadByte(0x01FD7A + identity * 2));
        var size = 10;
        if (identity != 0x35)
        {
            var mapped = data.ReadByte(0x0D8200 + identity) & 0x7F;
            if (mapped is not (0x0D or 0x0F or 0x34) && !(mapped is >= 3 and < 0x0B) && !(mapped is >= 0x25 and < 0x28)) size = 12;
        }
        var height = (memory.ReadWord(actor + 0x26) + memory.ReadWord(0x35)) & 0xFFFF;
        memory.WriteWord(0x0E, height);
        var distance = (baseline - height) & 0xFFFF;
        if (height > baseline)
        {
            if (distance < 0xFFFC) return 0;
        }
        else
        {
            size = distance >= 32 ? 14 : size - (distance / 8) * 2;
            if (size < 6) size = 14;
        }
        return new OriginalSpriteLayoutWriter(data, memory).AppendImpactLayout(size);
    }
}
