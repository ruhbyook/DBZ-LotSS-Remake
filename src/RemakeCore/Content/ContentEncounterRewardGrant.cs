namespace DbzLotss.RemakeCore.Content;

public sealed class ContentEncounterRewardGrant
{
    public ContentEncounterRewardGrant(
        string encounterId,
        int experience,
        int currency,
        IReadOnlyList<string> flagRefs,
        IReadOnlyList<ContentStatRewardGrant> statBonuses)
        : this(encounterId, experience, currency, flagRefs, statBonuses, Array.Empty<ContentCharacterExperienceGrant>())
    {
    }

    public ContentEncounterRewardGrant(
        string encounterId,
        int experience,
        int currency,
        IReadOnlyList<string> flagRefs,
        IReadOnlyList<ContentStatRewardGrant> statBonuses,
        IReadOnlyList<ContentCharacterExperienceGrant> characterExperience)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(encounterId);

        EncounterId = encounterId;
        Experience = experience;
        Currency = currency;
        FlagRefs = flagRefs ?? throw new ArgumentNullException(nameof(flagRefs));
        StatBonuses = statBonuses ?? throw new ArgumentNullException(nameof(statBonuses));
        CharacterExperience = characterExperience ?? throw new ArgumentNullException(nameof(characterExperience));
    }

    public string EncounterId { get; }

    public int Experience { get; }

    public int Currency { get; }

    public IReadOnlyList<string> FlagRefs { get; }

    public IReadOnlyList<ContentStatRewardGrant> StatBonuses { get; }

    public IReadOnlyList<ContentCharacterExperienceGrant> CharacterExperience { get; }

    public bool IsEmpty => Experience == 0 &&
        Currency == 0 &&
        FlagRefs.Count == 0 &&
        StatBonuses.Count == 0 &&
        CharacterExperience.Count == 0;
}
