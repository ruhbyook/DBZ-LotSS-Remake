using System.Text.Json;

namespace DbzLotss.RemakeCore.Content;

public static class ContentGameSaveStore
{
    public const string CurrentFormatVersion = "1.0.0";
    public const string DefaultSchema = "game-save.schema.json";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true
    };

    public static ContentGameSaveState Create(
        ContentPack pack,
        ContentProgressionState progression,
        ContentMapSession? map = null,
        DateTimeOffset? savedAtUtc = null,
        ContentBattleSession? battle = null,
        ContentInventoryState? inventory = null)
    {
        ArgumentNullException.ThrowIfNull(pack);
        ArgumentNullException.ThrowIfNull(progression);
        EnsurePackMatch(pack.Metadata.PackId, progression.PackId, "progression");
        if (map is not null)
        {
            EnsurePackMatch(pack.Metadata.PackId, map.Pack.Metadata.PackId, "map");
        }

        if (battle is not null)
        {
            EnsurePackMatch(pack.Metadata.PackId, battle.Pack.Metadata.PackId, "battle");
        }

        if (inventory is not null)
        {
            EnsurePackMatch(pack.Metadata.PackId, inventory.PackId, "inventory");
        }

        return new ContentGameSaveState
        {
            PackId = pack.Metadata.PackId,
            PackVersion = pack.Metadata.Version,
            SavedAtUtc = savedAtUtc ?? DateTimeOffset.UtcNow,
            Progression = progression.CreateSaveState(),
            Inventory = inventory?.CreateSaveState(),
            Map = map?.CreateSaveState(),
            Battle = battle?.CreateSaveState()
        };
    }

    public static IReadOnlyList<ContentGameSaveIssue> Validate(
        ContentGameSaveState saveState,
        ContentPack? pack = null)
    {
        ArgumentNullException.ThrowIfNull(saveState);

        var issues = new List<ContentGameSaveIssue>();
        if (!string.Equals(saveState.FormatVersion, CurrentFormatVersion, StringComparison.Ordinal))
        {
            issues.Add(new ContentGameSaveIssue(
                "formatVersion",
                $"Unsupported game save format version '{saveState.FormatVersion}'. Expected '{CurrentFormatVersion}'."));
        }

        ValidateRequiredId(saveState.PackId, "packId", issues);
        if (string.IsNullOrWhiteSpace(saveState.PackVersion))
        {
            issues.Add(new ContentGameSaveIssue("packVersion", "Game save pack version is required."));
        }

        if (pack is not null &&
            !string.IsNullOrWhiteSpace(saveState.PackId) &&
            !string.Equals(saveState.PackId, pack.Metadata.PackId, StringComparison.OrdinalIgnoreCase))
        {
            issues.Add(new ContentGameSaveIssue(
                "packId",
                $"Game save is for pack '{saveState.PackId}', not '{pack.Metadata.PackId}'."));
        }

        ValidateProgression(saveState, pack, issues);
        ValidateInventory(saveState, pack, issues);
        ValidateMap(saveState, pack, issues);
        ValidateBattle(saveState, pack, issues);
        return issues;
    }

    public static string ToJson(ContentGameSaveState saveState)
    {
        ArgumentNullException.ThrowIfNull(saveState);
        return JsonSerializer.Serialize(saveState, JsonOptions);
    }

    public static ContentGameSaveState FromJson(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        return JsonSerializer.Deserialize<ContentGameSaveState>(json, JsonOptions)
            ?? throw new InvalidDataException("Game save state is empty.");
    }

    public static void SaveToFile(string path, ContentGameSaveState saveState)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(saveState);

        var fullPath = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath) ?? Directory.GetCurrentDirectory());
        File.WriteAllText(fullPath, ToJson(saveState));
    }

    public static ContentGameSaveState LoadFromFile(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        return FromJson(File.ReadAllText(path));
    }

    public static ContentProgressionState RestoreProgression(ContentPack pack, ContentGameSaveState saveState)
    {
        ArgumentNullException.ThrowIfNull(pack);
        ArgumentNullException.ThrowIfNull(saveState);
        EnsureSupportedFormat(saveState);
        EnsurePackMatch(pack.Metadata.PackId, saveState.PackId, "game save");

        var progression = ContentProgressionState.FromSaveState(saveState.Progression);
        EnsurePackMatch(pack.Metadata.PackId, progression.PackId, "progression");
        return progression;
    }

    public static ContentInventoryState? RestoreInventory(ContentPack pack, ContentGameSaveState saveState)
    {
        ArgumentNullException.ThrowIfNull(pack);
        ArgumentNullException.ThrowIfNull(saveState);
        EnsureSupportedFormat(saveState);
        EnsurePackMatch(pack.Metadata.PackId, saveState.PackId, "game save");
        if (saveState.Inventory is null)
        {
            return null;
        }

        var inventory = ContentInventoryState.FromSaveState(saveState.Inventory);
        EnsurePackMatch(pack.Metadata.PackId, inventory.PackId, "inventory");
        return inventory;
    }

    public static ContentMapSession? RestoreMap(ContentPack pack, ContentGameSaveState saveState)
    {
        ArgumentNullException.ThrowIfNull(pack);
        ArgumentNullException.ThrowIfNull(saveState);
        EnsureSupportedFormat(saveState);
        EnsurePackMatch(pack.Metadata.PackId, saveState.PackId, "game save");
        return saveState.Map is null
            ? null
            : ContentMapSession.FromSaveState(pack, saveState.Map);
    }

    public static ContentBattleSession? RestoreBattle(
        ContentPack pack,
        ContentGameSaveState saveState,
        ContentBattleSessionOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(pack);
        ArgumentNullException.ThrowIfNull(saveState);
        EnsureSupportedFormat(saveState);
        EnsurePackMatch(pack.Metadata.PackId, saveState.PackId, "game save");
        return saveState.Battle is null
            ? null
            : ContentBattleSession.FromSaveState(pack, saveState.Battle, options);
    }

    private static void ValidateProgression(
        ContentGameSaveState saveState,
        ContentPack? pack,
        ICollection<ContentGameSaveIssue> issues)
    {
        if (saveState.Progression is null)
        {
            issues.Add(new ContentGameSaveIssue("progression", "Game save progression state is required."));
            return;
        }

        try
        {
            var progression = ContentProgressionState.FromSaveState(saveState.Progression);
            if (!string.IsNullOrWhiteSpace(progression.PackId) &&
                !string.IsNullOrWhiteSpace(saveState.PackId) &&
                !string.Equals(progression.PackId, saveState.PackId, StringComparison.OrdinalIgnoreCase))
            {
                issues.Add(new ContentGameSaveIssue(
                    "progression.packId",
                    $"Progression state is for pack '{progression.PackId}', not save pack '{saveState.PackId}'."));
            }

            if (pack is not null &&
                !string.IsNullOrWhiteSpace(progression.PackId) &&
                !string.Equals(progression.PackId, pack.Metadata.PackId, StringComparison.OrdinalIgnoreCase))
            {
                issues.Add(new ContentGameSaveIssue(
                    "progression.packId",
                    $"Progression state is for pack '{progression.PackId}', not '{pack.Metadata.PackId}'."));
            }
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidDataException)
        {
            issues.Add(new ContentGameSaveIssue("progression", ex.Message));
        }
    }

    private static void ValidateMap(
        ContentGameSaveState saveState,
        ContentPack? pack,
        ICollection<ContentGameSaveIssue> issues)
    {
        if (saveState.Map is null)
        {
            return;
        }

        ValidateOptionalId(saveState.Map.PackId, "map.packId", issues);
        ValidateRequiredId(saveState.Map.MapId, "map.mapId", issues);
        ValidateRequiredId(saveState.Map.CurrentNodeRef, "map.currentNodeRef", issues);
        ValidateIds(saveState.Map.VisitedNodeRefs, "map.visitedNodeRefs", issues);
        ValidateIds(saveState.Map.Flags, "map.flags", issues);

        if (!string.IsNullOrWhiteSpace(saveState.Map.PackId) &&
            !string.IsNullOrWhiteSpace(saveState.PackId) &&
            !string.Equals(saveState.Map.PackId, saveState.PackId, StringComparison.OrdinalIgnoreCase))
        {
            issues.Add(new ContentGameSaveIssue(
                "map.packId",
                $"Map state is for pack '{saveState.Map.PackId}', not save pack '{saveState.PackId}'."));
        }

        if (pack is null)
        {
            return;
        }

        try
        {
            _ = ContentMapSession.FromSaveState(pack, saveState.Map);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            issues.Add(new ContentGameSaveIssue("map", ex.Message));
        }
    }

    private static void ValidateInventory(
        ContentGameSaveState saveState,
        ContentPack? pack,
        ICollection<ContentGameSaveIssue> issues)
    {
        if (saveState.Inventory is null)
        {
            return;
        }

        ValidateOptionalId(saveState.Inventory.PackId, "inventory.packId", issues);
        if (saveState.Inventory.Currency < 0)
        {
            issues.Add(new ContentGameSaveIssue("inventory.currency", "Value cannot be negative."));
        }

        ValidateIds(saveState.Inventory.Items?.Keys, "inventory.items", issues);
        if (saveState.Inventory.Items is not null)
        {
            foreach (var (itemRef, quantity) in saveState.Inventory.Items)
            {
                if (quantity < 0)
                {
                    issues.Add(new ContentGameSaveIssue($"inventory.items[{itemRef}]", "Value cannot be negative."));
                }

                if (pack is not null &&
                    !pack.Items.Any(item => string.Equals(item.Id, itemRef, StringComparison.OrdinalIgnoreCase)))
                {
                    issues.Add(new ContentGameSaveIssue($"inventory.items[{itemRef}]", $"Unknown item id '{itemRef}'."));
                }
            }
        }

        if (!string.IsNullOrWhiteSpace(saveState.Inventory.PackId) &&
            !string.IsNullOrWhiteSpace(saveState.PackId) &&
            !string.Equals(saveState.Inventory.PackId, saveState.PackId, StringComparison.OrdinalIgnoreCase))
        {
            issues.Add(new ContentGameSaveIssue(
                "inventory.packId",
                $"Inventory state is for pack '{saveState.Inventory.PackId}', not save pack '{saveState.PackId}'."));
        }

        if (pack is not null &&
            !string.IsNullOrWhiteSpace(saveState.Inventory.PackId) &&
            !string.Equals(saveState.Inventory.PackId, pack.Metadata.PackId, StringComparison.OrdinalIgnoreCase))
        {
            issues.Add(new ContentGameSaveIssue(
                "inventory.packId",
                $"Inventory state is for pack '{saveState.Inventory.PackId}', not '{pack.Metadata.PackId}'."));
        }
    }

    private static void ValidateBattle(
        ContentGameSaveState saveState,
        ContentPack? pack,
        ICollection<ContentGameSaveIssue> issues)
    {
        if (saveState.Battle is null)
        {
            return;
        }

        ValidateOptionalId(saveState.Battle.PackId, "battle.packId", issues);
        ValidateOptionalId(saveState.Battle.EncounterRef, "battle.encounterRef", issues);
        if (!string.Equals(saveState.Battle.FormatVersion, ContentBattleSaveStore.CurrentFormatVersion, StringComparison.Ordinal))
        {
            issues.Add(new ContentGameSaveIssue(
                "battle.formatVersion",
                $"Unsupported battle save format version '{saveState.Battle.FormatVersion}'. Expected '{ContentBattleSaveStore.CurrentFormatVersion}'."));
        }

        ValidateBattleByte(saveState.Battle.ScenarioId, "battle.scenarioId", issues);
        ValidateBattleByte(saveState.Battle.BattleFlowFlags, "battle.battleFlowFlags", issues);
        ValidateBattleByte(saveState.Battle.BattleModeFlags, "battle.battleModeFlags", issues);
        ValidateBattleByte(saveState.Battle.AttackScaleModifier, "battle.attackScaleModifier", issues);
        ValidateBattleByte(saveState.Battle.Card9AttackScaleState, "battle.card9AttackScaleState", issues);
        ValidateBattleByte(saveState.Battle.BodySwitchState, "battle.bodySwitchState", issues);
        ValidateBattleByte(saveState.Battle.FirstSideKoMarker, "battle.firstSideKoMarker", issues);
        ValidateBattleByte(saveState.Battle.SecondSideKoMarker, "battle.secondSideKoMarker", issues);
        ValidateBattleByte(saveState.Battle.DefeatedPartyBits, "battle.defeatedPartyBits", issues);
        ValidateBattleByte(saveState.Battle.PowerUpOnceMask, "battle.powerUpOnceMask", issues);
        ValidateBattleByte(saveState.Battle.GalickGunOnceMask, "battle.galickGunOnceMask", issues);
        ValidateBattleByte(saveState.Battle.StagedGalickGunMask, "battle.stagedGalickGunMask", issues);
        ValidateBattleByte(saveState.Battle.KaiokenState, "battle.kaiokenState", issues);
        ValidateBattleByte(saveState.Battle.SpiritBombState, "battle.spiritBombState", issues);
        ValidateIds(saveState.Battle.PlayerCharacterRefs, "battle.playerCharacterRefs", issues);
        ValidateIds(saveState.Battle.OpponentCharacterRefs, "battle.opponentCharacterRefs", issues);
        ValidateBattleRecords(saveState.Battle.PlayerRecords, "battle.playerRecords", issues);
        ValidateBattleRecords(saveState.Battle.OpponentRecords, "battle.opponentRecords", issues);

        if (!string.IsNullOrWhiteSpace(saveState.Battle.PackId) &&
            !string.IsNullOrWhiteSpace(saveState.PackId) &&
            !string.Equals(saveState.Battle.PackId, saveState.PackId, StringComparison.OrdinalIgnoreCase))
        {
            issues.Add(new ContentGameSaveIssue(
                "battle.packId",
                $"Battle state is for pack '{saveState.Battle.PackId}', not save pack '{saveState.PackId}'."));
        }

        if (pack is null)
        {
            return;
        }

        try
        {
            _ = ContentBattleSession.FromSaveState(pack, saveState.Battle);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidDataException or InvalidOperationException or KeyNotFoundException)
        {
            issues.Add(new ContentGameSaveIssue("battle", ex.Message));
        }
    }

    private static void ValidateBattleByte(
        int value,
        string path,
        ICollection<ContentGameSaveIssue> issues)
    {
        if (value < 0 || value > 0xFF)
        {
            issues.Add(new ContentGameSaveIssue(path, "Value must be between 0 and 255."));
        }
    }

    private static void ValidateBattleRecords(
        IEnumerable<ContentBattleRecordSaveState>? records,
        string path,
        ICollection<ContentGameSaveIssue> issues)
    {
        if (records is null)
        {
            issues.Add(new ContentGameSaveIssue(path, "List is required."));
            return;
        }

        var index = 0;
        foreach (var record in records)
        {
            if (record is null)
            {
                issues.Add(new ContentGameSaveIssue($"{path}[{index}]", "Record is required."));
                index++;
                continue;
            }

            ValidateRequiredId(record.CardRef, $"{path}[{index}].cardRef", issues);
            ValidateOptionalId(record.ActionRef, $"{path}[{index}].actionRef", issues);
            ValidateIds(record.Statuses?.Keys, $"{path}[{index}].statuses", issues);
            ValidateIds(record.Flags, $"{path}[{index}].flags", issues);
            if (record.CurrentHp < 0)
            {
                issues.Add(new ContentGameSaveIssue($"{path}[{index}].currentHp", "Value cannot be negative."));
            }

            if (record.MaxHp < 0)
            {
                issues.Add(new ContentGameSaveIssue($"{path}[{index}].maxHp", "Value cannot be negative."));
            }

            if (record.CurrentKi < 0)
            {
                issues.Add(new ContentGameSaveIssue($"{path}[{index}].currentKi", "Value cannot be negative."));
            }

            if (record.MaxKi < 0)
            {
                issues.Add(new ContentGameSaveIssue($"{path}[{index}].maxKi", "Value cannot be negative."));
            }

            index++;
        }
    }

    private static void ValidateIds(
        IEnumerable<string>? ids,
        string path,
        ICollection<ContentGameSaveIssue> issues)
    {
        if (ids is null)
        {
            issues.Add(new ContentGameSaveIssue(path, "List is required."));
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
        ICollection<ContentGameSaveIssue> issues)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            issues.Add(new ContentGameSaveIssue(path, "Id is required."));
            return;
        }

        ValidateOptionalId(id, path, issues);
    }

    private static void ValidateOptionalId(
        string id,
        string path,
        ICollection<ContentGameSaveIssue> issues)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return;
        }

        if (!IsValidId(id))
        {
            issues.Add(new ContentGameSaveIssue(
                path,
                "Ids must be 3-96 lowercase letters, digits, '.', '_' or '-', and start with a letter or digit."));
        }
    }

    private static void EnsureSupportedFormat(ContentGameSaveState saveState)
    {
        if (!string.Equals(saveState.FormatVersion, CurrentFormatVersion, StringComparison.Ordinal))
        {
            throw new InvalidDataException(
                $"Unsupported game save format version '{saveState.FormatVersion}'. Expected '{CurrentFormatVersion}'.");
        }
    }

    private static void EnsurePackMatch(string expectedPackId, string actualPackId, string label)
    {
        if (string.IsNullOrWhiteSpace(actualPackId) ||
            string.Equals(expectedPackId, actualPackId, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        throw new InvalidOperationException($"{label} is for pack '{actualPackId}', not '{expectedPackId}'.");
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
