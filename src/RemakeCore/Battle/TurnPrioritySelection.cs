namespace DbzLotss.RemakeCore.Battle;

public sealed class TurnPrioritySelection
{
    public static TurnPrioritySelection None(BattleSide side, int candidateCount)
    {
        return new TurnPrioritySelection(side, -1, null, candidateCount, 0, false);
    }

    public TurnPrioritySelection(
        BattleSide side,
        int recordIndex,
        BattleRecord? record,
        int candidateCount,
        int acceptedCount,
        bool usedRandomTieBreak)
    {
        Side = side;
        RecordIndex = recordIndex;
        Record = record;
        CandidateCount = candidateCount;
        AcceptedCount = acceptedCount;
        UsedRandomTieBreak = usedRandomTieBreak;
    }

    public BattleSide Side { get; }

    public int RecordIndex { get; }

    public BattleRecord? Record { get; }

    public int CandidateCount { get; }

    public int AcceptedCount { get; }

    public bool UsedRandomTieBreak { get; }

    public bool FoundRecord => Record is not null;
}
