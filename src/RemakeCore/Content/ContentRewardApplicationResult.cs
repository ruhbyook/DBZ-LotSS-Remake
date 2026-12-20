namespace DbzLotss.RemakeCore.Content;

public sealed class ContentRewardApplicationResult
{
    public ContentRewardApplicationResult(ContentEncounterRewardGrant rewards, bool applied)
    {
        Rewards = rewards ?? throw new ArgumentNullException(nameof(rewards));
        Applied = applied;
    }

    public ContentEncounterRewardGrant Rewards { get; }

    public bool Applied { get; }
}
