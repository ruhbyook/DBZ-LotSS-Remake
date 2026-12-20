namespace DbzLotss.RemakeCore.Battle.Damage;

public sealed class ActionPropertyFlagResult
{
    public ActionPropertyFlagResult(
        int hitCount,
        int rank,
        bool forcedHitCount,
        bool forcedRankFloor)
    {
        HitCount = hitCount;
        Rank = rank;
        ForcedHitCount = forcedHitCount;
        ForcedRankFloor = forcedRankFloor;
    }

    public int HitCount { get; }

    public int Rank { get; }

    public bool ForcedHitCount { get; }

    public bool ForcedRankFloor { get; }
}
