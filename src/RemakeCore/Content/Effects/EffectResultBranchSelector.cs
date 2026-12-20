using DbzLotss.RemakeCore.Battle.Damage;

namespace DbzLotss.RemakeCore.Content.Effects;

public static class EffectResultBranchSelector
{
    public static int SelectCommand08(BattleResultState result)
    {
        ArgumentNullException.ThrowIfNull(result);

        if (result.HitCount == 0)
        {
            return 0;
        }

        if (result.Rank <= 1)
        {
            return 1;
        }

        return result.Rank == 2 ? 2 : 3;
    }

    public static int SelectCommand2E(BattleResultState result)
    {
        ArgumentNullException.ThrowIfNull(result);

        if (result.HitCount == 0)
        {
            return 0;
        }

        return result.Rank switch
        {
            0 => 4,
            1 => 1,
            2 => 2,
            _ => 3
        };
    }

    public static int Select(int command, BattleResultState result)
    {
        return command switch
        {
            0x08 => SelectCommand08(result),
            0x2E => SelectCommand2E(result),
            _ => throw new ArgumentOutOfRangeException(nameof(command), command, "Unsupported result branch command.")
        };
    }

    public static bool IsFollowUpSuccessGateSkipped(byte effectId)
    {
        return effectId is 0x2A or 0x5F or 0x2C or 0x3A or 0x3D or 0x5A or 0x48 or 0x4B or 0x4D or 0x59;
    }
}
