using DbzLotss.RemakeCore.Battle;

namespace DbzLotss.RemakeCore.Content;

public sealed class ContentBattleSnapshot
{
    public ContentBattleSnapshot(
        IReadOnlyList<ContentBattleActorSnapshot> players,
        IReadOnlyList<ContentBattleActorSnapshot> opponents,
        bool isComplete,
        BattleSide? winner)
    {
        Players = players;
        Opponents = opponents;
        IsComplete = isComplete;
        Winner = winner;
    }

    public IReadOnlyList<ContentBattleActorSnapshot> Players { get; }

    public IReadOnlyList<ContentBattleActorSnapshot> Opponents { get; }

    public bool IsComplete { get; }

    public BattleSide? Winner { get; }
}
