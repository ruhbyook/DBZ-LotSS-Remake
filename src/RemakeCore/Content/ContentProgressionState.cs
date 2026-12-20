namespace DbzLotss.RemakeCore.Content;

public sealed class ContentProgressionState
{
    private readonly HashSet<string> flags = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> completedEncounterRefs = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, StatBlock> characterStatBonuses = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, long> characterExperience = new(StringComparer.OrdinalIgnoreCase);

    public ContentProgressionState(string packId)
    {
        RequireOptionalId(packId, nameof(packId));
        PackId = packId;
    }

    public string PackId { get; }

    public long Experience { get; private set; }

    public long Currency { get; private set; }

    public IReadOnlySet<string> Flags => flags;

    public IReadOnlySet<string> CompletedEncounterRefs => completedEncounterRefs;

    public IReadOnlyList<ContentStatRewardGrant> StatBonuses =>
        characterStatBonuses
            .OrderBy(item => item.Key, StringComparer.OrdinalIgnoreCase)
            .Select(item => CreateStatRewardGrant(item.Key, item.Value))
            .ToArray();

    public IReadOnlyDictionary<string, long> CharacterExperience =>
        characterExperience
            .OrderBy(item => item.Key, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(item => item.Key, item => item.Value, StringComparer.OrdinalIgnoreCase);

    public static ContentProgressionState FromSaveState(ContentProgressionSaveState saveState)
    {
        ArgumentNullException.ThrowIfNull(saveState);
        RequireOptionalId(saveState.PackId, nameof(saveState.PackId));
        if (saveState.Experience < 0)
        {
            throw new InvalidDataException("Progression save experience cannot be negative.");
        }

        if (saveState.Currency < 0)
        {
            throw new InvalidDataException("Progression save currency cannot be negative.");
        }

        var state = new ContentProgressionState(saveState.PackId)
        {
            Experience = saveState.Experience,
            Currency = saveState.Currency
        };

        foreach (var flag in saveState.Flags)
        {
            state.SetFlag(flag);
        }

        foreach (var encounterRef in saveState.CompletedEncounterRefs)
        {
            state.MarkEncounterCompleted(encounterRef);
        }

        foreach (var (characterRef, stats) in saveState.CharacterStatBonuses)
        {
            state.SetCharacterStatBonus(characterRef, stats);
        }

        foreach (var (characterRef, amount) in saveState.CharacterExperience)
        {
            state.SetCharacterExperience(characterRef, amount);
        }

        return state;
    }

    public ContentProgressionSaveState CreateSaveState()
    {
        return new ContentProgressionSaveState
        {
            PackId = PackId,
            Experience = Experience,
            Currency = Currency,
            Flags = flags
                .OrderBy(flag => flag, StringComparer.OrdinalIgnoreCase)
                .ToList(),
            CompletedEncounterRefs = completedEncounterRefs
                .OrderBy(encounterRef => encounterRef, StringComparer.OrdinalIgnoreCase)
                .ToList(),
            CharacterStatBonuses = characterStatBonuses
                .OrderBy(item => item.Key, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(
                    item => item.Key,
                    item => CloneStats(item.Value),
                    StringComparer.OrdinalIgnoreCase),
            CharacterExperience = characterExperience
                .OrderBy(item => item.Key, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(
                    item => item.Key,
                    item => item.Value,
                    StringComparer.OrdinalIgnoreCase)
        };
    }

    public bool HasFlag(string flag)
    {
        RequireId(flag, nameof(flag));
        return flags.Contains(flag);
    }

    public void SetFlag(string flag)
    {
        RequireId(flag, nameof(flag));
        flags.Add(flag);
    }

    public bool ClearFlag(string flag)
    {
        RequireId(flag, nameof(flag));
        return flags.Remove(flag);
    }

    public bool HasCompletedEncounter(string encounterRef)
    {
        RequireId(encounterRef, nameof(encounterRef));
        return completedEncounterRefs.Contains(encounterRef);
    }

    public void MarkEncounterCompleted(string encounterRef)
    {
        RequireId(encounterRef, nameof(encounterRef));
        completedEncounterRefs.Add(encounterRef);
    }

    public StatBlock GetCharacterStatBonus(string characterRef)
    {
        RequireId(characterRef, nameof(characterRef));
        return characterStatBonuses.TryGetValue(characterRef, out var stats)
            ? CloneStats(stats)
            : new StatBlock();
    }

    public long GetCharacterExperience(string characterRef)
    {
        RequireId(characterRef, nameof(characterRef));
        return characterExperience.TryGetValue(characterRef, out var amount) ? amount : 0L;
    }

    public long AddCharacterExperience(string characterRef, int amount)
    {
        RequireId(characterRef, nameof(characterRef));
        if (amount < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(amount), "Character experience grants cannot be negative.");
        }

        var current = characterExperience.TryGetValue(characterRef, out var existing) ? existing : 0L;
        var updated = current + amount;
        characterExperience[characterRef] = updated;
        return updated;
    }

    public ContentRewardApplicationResult ApplyEncounterRewards(ContentPack pack, string encounterRef)
    {
        ArgumentNullException.ThrowIfNull(pack);
        ArgumentException.ThrowIfNullOrWhiteSpace(encounterRef);
        if (!string.IsNullOrWhiteSpace(PackId) &&
            !string.Equals(PackId, pack.Metadata.PackId, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"Progression state is for pack '{PackId}', not '{pack.Metadata.PackId}'.");
        }

        return ApplyEncounterRewards(ContentEncounterRewardResolver.Resolve(pack, encounterRef));
    }

    public ContentRewardApplicationResult ApplyEncounterRewards(ContentEncounterRewardGrant rewards)
    {
        ArgumentNullException.ThrowIfNull(rewards);
        if (completedEncounterRefs.Contains(rewards.EncounterId))
        {
            return new ContentRewardApplicationResult(rewards, applied: false);
        }

        MarkEncounterCompleted(rewards.EncounterId);
        Experience += rewards.Experience;
        Currency += rewards.Currency;

        foreach (var flag in rewards.FlagRefs)
        {
            SetFlag(flag);
        }

        foreach (var reward in rewards.StatBonuses)
        {
            AddCharacterStatBonus(reward);
        }

        foreach (var grant in rewards.CharacterExperience)
        {
            AddCharacterExperience(grant.CharacterRef, grant.Amount);
        }

        return new ContentRewardApplicationResult(rewards, applied: true);
    }

    private void AddCharacterStatBonus(ContentStatRewardGrant reward)
    {
        RequireId(reward.CharacterRef, nameof(reward.CharacterRef));
        var stats = characterStatBonuses.TryGetValue(reward.CharacterRef, out var existing)
            ? existing
            : new StatBlock();

        stats.Hp += reward.Hp;
        stats.Ki += reward.Ki;
        stats.Attack += reward.Attack;
        stats.Defense += reward.Defense;
        stats.Speed += reward.Speed;
        characterStatBonuses[reward.CharacterRef] = stats;
    }

    private void SetCharacterStatBonus(string characterRef, StatBlock stats)
    {
        RequireId(characterRef, nameof(characterRef));
        ArgumentNullException.ThrowIfNull(stats);
        if (stats.Hp < 0 || stats.Ki < 0 || stats.Attack < 0 || stats.Defense < 0 || stats.Speed < 0)
        {
            throw new InvalidDataException($"Progression stat bonuses cannot be negative for '{characterRef}'.");
        }

        characterStatBonuses[characterRef] = CloneStats(stats);
    }

    private void SetCharacterExperience(string characterRef, long amount)
    {
        RequireId(characterRef, nameof(characterRef));
        if (amount < 0)
        {
            throw new InvalidDataException($"Progression character experience cannot be negative for '{characterRef}'.");
        }

        characterExperience[characterRef] = amount;
    }

    private static ContentStatRewardGrant CreateStatRewardGrant(string characterRef, StatBlock stats)
    {
        return new ContentStatRewardGrant(
            characterRef,
            stats.Hp,
            stats.Ki,
            stats.Attack,
            stats.Defense,
            stats.Speed);
    }

    private static StatBlock CloneStats(StatBlock stats)
    {
        return new StatBlock
        {
            Hp = stats.Hp,
            Ki = stats.Ki,
            Attack = stats.Attack,
            Defense = stats.Defense,
            Speed = stats.Speed
        };
    }

    private static void RequireOptionalId(string id, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return;
        }

        RequireId(id, parameterName);
    }

    private static void RequireId(string id, string parameterName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id, parameterName);
        if (!IsValidId(id))
        {
            throw new ArgumentException(
                "Ids must be 3-96 lowercase letters, digits, '.', '_' or '-', and start with a letter or digit.",
                parameterName);
        }
    }

    private static bool IsValidId(string id)
    {
        if (id.Length is < 3 or > 96)
        {
            return false;
        }

        if (!IsLowercaseIdStart(id[0]))
        {
            return false;
        }

        for (var index = 1; index < id.Length; index++)
        {
            if (!IsLowercaseIdPart(id[index]))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsLowercaseIdStart(char value)
    {
        return value is >= 'a' and <= 'z' or >= '0' and <= '9';
    }

    private static bool IsLowercaseIdPart(char value)
    {
        return IsLowercaseIdStart(value) || value is '.' or '_' or '-';
    }
}
