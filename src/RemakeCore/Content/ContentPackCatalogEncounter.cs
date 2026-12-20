namespace DbzLotss.RemakeCore.Content;

public sealed class ContentPackCatalogEncounter
{
    public ContentPackCatalogEncounter(
        string id,
        string name,
        IReadOnlyList<string> playerRefs,
        IReadOnlyList<string> opponentRefs,
        int experienceReward,
        int currencyReward,
        IReadOnlyList<string> flagRewards)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);

        Id = id;
        Name = name;
        PlayerRefs = playerRefs.ToArray();
        OpponentRefs = opponentRefs.ToArray();
        ExperienceReward = experienceReward;
        CurrencyReward = currencyReward;
        FlagRewards = flagRewards.ToArray();
    }

    public string Id { get; }

    public string Name { get; }

    public IReadOnlyList<string> PlayerRefs { get; }

    public IReadOnlyList<string> OpponentRefs { get; }

    public int ExperienceReward { get; }

    public int CurrencyReward { get; }

    public IReadOnlyList<string> FlagRewards { get; }
}
