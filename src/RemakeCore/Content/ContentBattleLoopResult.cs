using DbzLotss.RemakeCore.Battle;

namespace DbzLotss.RemakeCore.Content;

public sealed class ContentBattleLoopResult
{
    public ContentBattleLoopResult(
        ContentBattleSnapshot initial,
        ContentBattleSnapshot final,
        IReadOnlyList<ContentBattleRoundResult> rounds,
        int maxRounds,
        bool reachedRoundLimit)
    {
        ArgumentNullException.ThrowIfNull(initial);
        ArgumentNullException.ThrowIfNull(final);

        Initial = initial;
        Final = final;
        Rounds = rounds;
        MaxRounds = maxRounds;
        ReachedRoundLimit = reachedRoundLimit;
    }

    public ContentBattleSnapshot Initial { get; }

    public ContentBattleSnapshot Final { get; }

    public IReadOnlyList<ContentBattleRoundResult> Rounds { get; }

    public int MaxRounds { get; }

    public bool ReachedRoundLimit { get; }

    public bool IsComplete => Final.IsComplete;

    public BattleSide? Winner => Final.Winner;
}
