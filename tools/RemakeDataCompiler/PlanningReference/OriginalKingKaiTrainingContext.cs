using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

internal static class OriginalKingKaiTrainingContext
{
    // Native 4B reads 03:CC5C: stage limits are ten, six and three.
    // A returned hand is legal before the stage's final combat round.
    internal static bool IsRetainedRound(OriginalEffectData data, EffectVmMemory memory)
    {
        var stage = memory.ReadByte(0x1DB);
        if (stage > 2) return false;
        var limit = data.ReadByte(0x03CC5C + stage);
        var round = memory.ReadByte(0xC40);
        return memory.ReadByte(0x7B7) == limit && round > 0 && round < limit;
    }
}
