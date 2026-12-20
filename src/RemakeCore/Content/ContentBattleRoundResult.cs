using DbzLotss.RemakeCore.Battle;

namespace DbzLotss.RemakeCore.Content;

public sealed class ContentBattleRoundResult
{
    public ContentBattleRoundResult(
        int roundIndex,
        ContentBattleSnapshot before,
        ContentBattleSnapshot after,
        IReadOnlyList<ContentActionExecutionResult> actions)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);

        RoundIndex = roundIndex;
        Before = before;
        After = after;
        Actions = actions;
    }

    public int RoundIndex { get; }

    public ContentBattleSnapshot Before { get; }

    public ContentBattleSnapshot After { get; }

    public IReadOnlyList<ContentActionExecutionResult> Actions { get; }

    public bool IsComplete => After.IsComplete;

    public BattleSide? Winner => After.Winner;
}
