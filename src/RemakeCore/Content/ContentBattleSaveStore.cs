using System.Text.Json;

namespace DbzLotss.RemakeCore.Content;

public static class ContentBattleSaveStore
{
    public const string CurrentFormatVersion = "1.0.0";
    public const string DefaultSchema = "battle-save.schema.json";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true
    };

    public static IReadOnlyList<ContentBattleSaveIssue> Validate(
        ContentBattleSaveState saveState,
        ContentPack? pack = null)
    {
        ArgumentNullException.ThrowIfNull(saveState);

        var issues = new List<ContentBattleSaveIssue>();
        if (!string.Equals(saveState.FormatVersion, CurrentFormatVersion, StringComparison.Ordinal))
        {
            issues.Add(new ContentBattleSaveIssue(
                "formatVersion",
                $"Unsupported battle save format version '{saveState.FormatVersion}'. Expected '{CurrentFormatVersion}'."));
        }

        ValidateRequiredId(saveState.PackId, "packId", issues);
        ValidateOptionalId(saveState.EncounterRef, "encounterRef", issues);
        ValidateActiveSide(saveState.ActiveSide, issues);
        ValidateByteValue(saveState.ScenarioId, "scenarioId", issues);
        ValidateByteValue(saveState.BattleFlowFlags, "battleFlowFlags", issues);
        ValidateByteValue(saveState.BattleModeFlags, "battleModeFlags", issues);
        ValidateByteValue(saveState.AttackScaleModifier, "attackScaleModifier", issues);
        ValidateByteValue(saveState.Card9AttackScaleState, "card9AttackScaleState", issues);
        ValidateByteValue(saveState.BodySwitchState, "bodySwitchState", issues);
        ValidateByteValue(saveState.FirstSideKoMarker, "firstSideKoMarker", issues);
        ValidateByteValue(saveState.SecondSideKoMarker, "secondSideKoMarker", issues);
        ValidateByteValue(saveState.DefeatedPartyBits, "defeatedPartyBits", issues);
        ValidateByteValue(saveState.PowerUpOnceMask, "powerUpOnceMask", issues);
        ValidateByteValue(saveState.GalickGunOnceMask, "galickGunOnceMask", issues);
        ValidateByteValue(saveState.StagedGalickGunMask, "stagedGalickGunMask", issues);
        ValidateByteValue(saveState.KaiokenState, "kaiokenState", issues);
        ValidateByteValue(saveState.SpiritBombState, "spiritBombState", issues);
        ValidateOptionalSide(saveState.BodySwitchSourceSide, "bodySwitchSourceSide", issues);
        ValidateOptionalSide(saveState.BodySwitchTargetSide, "bodySwitchTargetSide", issues);
        ValidateOptionalIndex(saveState.BodySwitchSourceIndex, "bodySwitchSourceIndex", issues);
        ValidateOptionalIndex(saveState.BodySwitchTargetIndex, "bodySwitchTargetIndex", issues);
        if (saveState.BodySwitchSourceSnapshot is not null)
        {
            ValidateRecord(saveState.BodySwitchSourceSnapshot, "bodySwitchSourceSnapshot", issues);
        }

        if (saveState.BodySwitchTargetSnapshot is not null)
        {
            ValidateRecord(saveState.BodySwitchTargetSnapshot, "bodySwitchTargetSnapshot", issues);
        }

        ValidateIds(saveState.EventTokens, "eventTokens", issues);
        ValidateIds(saveState.GlobalFlags, "globalFlags", issues);
        ValidateCounterMap(saveState.GlobalCounters, "globalCounters", issues);
        ValidateIds(saveState.PlayerCharacterRefs, "playerCharacterRefs", issues);
        ValidateIds(saveState.OpponentCharacterRefs, "opponentCharacterRefs", issues);
        ValidateRecords(saveState.PlayerRecords, "playerRecords", issues);
        ValidateRecords(saveState.OpponentRecords, "opponentRecords", issues);

        if (pack is not null &&
            !string.IsNullOrWhiteSpace(saveState.PackId) &&
            !string.Equals(saveState.PackId, pack.Metadata.PackId, StringComparison.OrdinalIgnoreCase))
        {
            issues.Add(new ContentBattleSaveIssue(
                "packId",
                $"Battle save is for pack '{saveState.PackId}', not '{pack.Metadata.PackId}'."));
        }

        if (pack is not null)
        {
            try
            {
                _ = ContentBattleSession.FromSaveState(pack, saveState);
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidDataException or InvalidOperationException or KeyNotFoundException)
            {
                issues.Add(new ContentBattleSaveIssue("battle", ex.Message));
            }
        }

        return issues;
    }

    public static string ToJson(ContentBattleSaveState saveState)
    {
        ArgumentNullException.ThrowIfNull(saveState);
        return JsonSerializer.Serialize(saveState, JsonOptions);
    }

    public static ContentBattleSaveState FromJson(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        return JsonSerializer.Deserialize<ContentBattleSaveState>(json, JsonOptions)
            ?? throw new InvalidDataException("Battle save state is empty.");
    }

    public static void SaveToFile(string path, ContentBattleSaveState saveState)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(saveState);

        var fullPath = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath) ?? Directory.GetCurrentDirectory());
        File.WriteAllText(fullPath, ToJson(saveState));
    }

    public static ContentBattleSaveState LoadFromFile(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        return FromJson(File.ReadAllText(path));
    }

    private static void ValidateActiveSide(
        string activeSide,
        ICollection<ContentBattleSaveIssue> issues)
    {
        if (string.IsNullOrWhiteSpace(activeSide))
        {
            issues.Add(new ContentBattleSaveIssue("activeSide", "Active side is required."));
            return;
        }

        if (!string.Equals(activeSide, "player", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(activeSide, "opponent", StringComparison.OrdinalIgnoreCase))
        {
            issues.Add(new ContentBattleSaveIssue("activeSide", "Active side must be 'player' or 'opponent'."));
        }
    }

    private static void ValidateRecords(
        IEnumerable<ContentBattleRecordSaveState>? records,
        string path,
        ICollection<ContentBattleSaveIssue> issues)
    {
        if (records is null)
        {
            issues.Add(new ContentBattleSaveIssue(path, "List is required."));
            return;
        }

        var index = 0;
        foreach (var record in records)
        {
            if (record is null)
            {
                issues.Add(new ContentBattleSaveIssue($"{path}[{index}]", "Record is required."));
                index++;
                continue;
            }

            ValidateRecord(record, $"{path}[{index}]", issues);
            index++;
        }
    }

    private static void ValidateRecord(
        ContentBattleRecordSaveState record,
        string path,
        ICollection<ContentBattleSaveIssue> issues)
    {
        ValidateRequiredId(record.CardRef, $"{path}.cardRef", issues);
        ValidateOptionalId(record.QueuedCardRef, $"{path}.queuedCardRef", issues);
        ValidateOptionalId(record.ActionRef, $"{path}.actionRef", issues);
        ValidateIds(record.Statuses?.Keys, $"{path}.statuses", issues);
        ValidateIds(record.Flags, $"{path}.flags", issues);
        ValidateNonNegative(record.CurrentHp, $"{path}.currentHp", issues);
        ValidateNonNegative(record.CurrentKi, $"{path}.currentKi", issues);
        ValidateNonNegative(record.MaxKi, $"{path}.maxKi", issues);
        ValidateNonNegative(record.Attack, $"{path}.attack", issues);
        ValidateNonNegative(record.Defense, $"{path}.defense", issues);
        ValidateNonNegative(record.Speed, $"{path}.speed", issues);
        ValidateNonNegative(record.BaseBattlePower, $"{path}.baseBattlePower", issues);
        ValidateNonNegative(record.EffectiveBattlePower, $"{path}.effectiveBattlePower", issues);
        ValidateNonNegative(record.MaxHp, $"{path}.maxHp", issues);
        ValidateNonNegative(record.DefenseScale, $"{path}.defenseScale", issues);
    }

    private static void ValidateOptionalSide(
        string side,
        string path,
        ICollection<ContentBattleSaveIssue> issues)
    {
        if (string.IsNullOrWhiteSpace(side))
        {
            return;
        }

        if (!string.Equals(side, "player", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(side, "opponent", StringComparison.OrdinalIgnoreCase))
        {
            issues.Add(new ContentBattleSaveIssue(path, "Side must be empty, 'player', or 'opponent'."));
        }
    }

    private static void ValidateOptionalIndex(
        int value,
        string path,
        ICollection<ContentBattleSaveIssue> issues)
    {
        if (value < -1)
        {
            issues.Add(new ContentBattleSaveIssue(path, "Value must be -1 or greater."));
        }
    }

    private static void ValidateCounterMap(
        IDictionary<string, int>? counters,
        string path,
        ICollection<ContentBattleSaveIssue> issues)
    {
        if (counters is null)
        {
            issues.Add(new ContentBattleSaveIssue(path, "Object is required."));
            return;
        }

        foreach (var counterId in counters.Keys)
        {
            ValidateRequiredId(counterId, $"{path}.{counterId}", issues);
        }
    }

    private static void ValidateIds(
        IEnumerable<string>? ids,
        string path,
        ICollection<ContentBattleSaveIssue> issues)
    {
        if (ids is null)
        {
            issues.Add(new ContentBattleSaveIssue(path, "List is required."));
            return;
        }

        var index = 0;
        foreach (var id in ids)
        {
            ValidateRequiredId(id, $"{path}[{index}]", issues);
            index++;
        }
    }

    private static void ValidateRequiredId(
        string id,
        string path,
        ICollection<ContentBattleSaveIssue> issues)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            issues.Add(new ContentBattleSaveIssue(path, "Id is required."));
            return;
        }

        ValidateOptionalId(id, path, issues);
    }

    private static void ValidateOptionalId(
        string id,
        string path,
        ICollection<ContentBattleSaveIssue> issues)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return;
        }

        if (!IsValidId(id))
        {
            issues.Add(new ContentBattleSaveIssue(
                path,
                "Ids must be 3-96 lowercase letters, digits, '.', '_' or '-', and start with a letter or digit."));
        }
    }

    private static void ValidateNonNegative(
        long value,
        string path,
        ICollection<ContentBattleSaveIssue> issues)
    {
        if (value < 0)
        {
            issues.Add(new ContentBattleSaveIssue(path, "Value cannot be negative."));
        }
    }

    private static void ValidateByteValue(
        int value,
        string path,
        ICollection<ContentBattleSaveIssue> issues)
    {
        if (value is < 0 or > 255)
        {
            issues.Add(new ContentBattleSaveIssue(path, "Value must be between 0 and 255."));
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
