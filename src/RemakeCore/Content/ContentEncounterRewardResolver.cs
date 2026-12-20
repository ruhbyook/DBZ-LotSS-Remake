namespace DbzLotss.RemakeCore.Content;

public static class ContentEncounterRewardResolver
{
    public static ContentEncounterRewardGrant Resolve(ContentPack pack, string encounterRef)
    {
        ArgumentNullException.ThrowIfNull(pack);
        ArgumentException.ThrowIfNullOrWhiteSpace(encounterRef);

        ContentPackLoader.Validate(pack);
        var encounter = pack.Encounters.FirstOrDefault(candidate =>
            string.Equals(candidate.Id, encounterRef, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException($"Pack has no encounter '{encounterRef}'.");

        return Resolve(encounter);
    }

    public static ContentEncounterRewardGrant Resolve(EncounterDefinition encounter)
    {
        ArgumentNullException.ThrowIfNull(encounter);
        var rewards = encounter.Rewards ?? new EncounterRewardsDefinition();

        return new ContentEncounterRewardGrant(
            encounter.Id,
            rewards.Experience,
            rewards.Currency,
            rewards.FlagRefs.ToArray(),
            rewards.StatBonuses.Select(CreateStatReward).ToArray(),
            rewards.CharacterExperience.Select(CreateCharacterExperience).ToArray());
    }

    private static ContentStatRewardGrant CreateStatReward(EncounterStatRewardDefinition reward)
    {
        var stats = reward.Stats ?? new StatBlock();
        return new ContentStatRewardGrant(
            reward.CharacterRef,
            stats.Hp,
            stats.Ki,
            stats.Attack,
            stats.Defense,
            stats.Speed);
    }

    private static ContentCharacterExperienceGrant CreateCharacterExperience(EncounterCharacterExperienceDefinition reward)
    {
        return new ContentCharacterExperienceGrant(reward.CharacterRef, reward.Amount);
    }
}
