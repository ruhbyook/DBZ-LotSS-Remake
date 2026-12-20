using DbzLotss.RemakeCore.Battle;

namespace DbzLotss.RemakeCore.Content;

public sealed class ContentPackEncounterReadiness
{
    public ContentPackEncounterReadiness(
        string encounterId,
        int roundsRun,
        int maxRounds,
        bool isComplete,
        bool reachedRoundLimit,
        BattleSide? winner,
        ContentEncounterRewardGrant rewards)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(encounterId);

        EncounterId = encounterId;
        RoundsRun = roundsRun;
        MaxRounds = maxRounds;
        IsComplete = isComplete;
        ReachedRoundLimit = reachedRoundLimit;
        Winner = winner;
        Rewards = rewards ?? throw new ArgumentNullException(nameof(rewards));
    }

    public string EncounterId { get; }

    public int RoundsRun { get; }

    public int MaxRounds { get; }

    public bool IsComplete { get; }

    public bool ReachedRoundLimit { get; }

    public BattleSide? Winner { get; }

    public ContentEncounterRewardGrant Rewards { get; }
}
