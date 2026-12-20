using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

public sealed class OriginalAuxiliaryActorAnimation(EffectVmMemory memory)
{
    // 1D:8ABD runs after display, updating the actor at base 1460 (identity 1480).
    public OriginalAuxiliaryActorTick ExecuteTick()
    {
        if (memory.ReadByte(0x1D6) < 0x80 || (memory.ReadByte(0x1E7) & 2) == 0) return new(false, false, false);
        var clock = memory.ReadByte(0x4F);
        var alternate = (memory.ReadByte(0x50) & 1) != 0;
        var held = memory.ReadByte(0x15FA) == 0x80;
        var moved = false;
        if (!held && (alternate || clock >= 0x40) && (clock & 1) == 0)
        {
            var left = (memory.ReadByte(0x1482) & 0x40) != 0;
            var x = (memory.ReadWord(0x1484) + (left ? -1 : 1)) & 0xFFFF;
            memory.WriteWord(0x1484, x); moved = true;
            if (left ? x < 0x40 : x >= 0xC0 && x < 0x100)
                memory.WriteByte(0x1482, memory.ReadByte(0x1482) ^ 0x40);
        }
        // The held-state branch jumps directly to the two INCs at 1D:8B2D.
        var poseBase = held ? 2 : 0;
        if (!held && !alternate)
        {
            if (clock == 0) memory.WriteByte(0x1481, 3);
            if (clock < 0x40) poseBase = 2;
        }
        memory.WriteByte(0, poseBase);
        var poseWritten = (clock & 15) == 0;
        if (poseWritten) memory.WriteByte(0x1481, ((memory.ReadByte(0x1481) ^ 1) & 1) | poseBase | 0x80);
        return new(true, moved, poseWritten);
    }
}

public sealed record OriginalAuxiliaryActorTick(bool Enabled, bool Moved, bool PoseWritten);
