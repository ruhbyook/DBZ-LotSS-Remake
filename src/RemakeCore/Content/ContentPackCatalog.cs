namespace DbzLotss.RemakeCore.Content;

public sealed class ContentPackCatalog
{
    public ContentPackCatalog(
        string packId,
        string name,
        string version,
        string license,
        IReadOnlyList<string> authors,
        string homepage,
        string description,
        IReadOnlyList<ContentPackDependencyDefinition> dependencies,
        IReadOnlyList<ContentPackCatalogRuntimeId> cardIds,
        IReadOnlyList<ContentPackCatalogRuntimeId> actionIds,
        IReadOnlyList<ContentPackCatalogCharacter> characters,
        IReadOnlyList<ContentPackCatalogEncounter> encounters,
        IReadOnlyList<ContentPackCatalogMap> maps,
        int itemCount,
        int shopCount,
        int levelCurveCount,
        int encounterTableCount,
        int campaignCount,
        int spriteCount,
        int soundCount,
        IReadOnlyList<string> assetPaths)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(packId);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(version);

        PackId = packId;
        Name = name;
        Version = version;
        License = license;
        Authors = authors.ToArray();
        Homepage = homepage;
        Description = description;
        Dependencies = dependencies.ToArray();
        CardIds = cardIds.ToArray();
        ActionIds = actionIds.ToArray();
        Characters = characters.ToArray();
        Encounters = encounters.ToArray();
        Maps = maps.ToArray();
        ItemCount = itemCount;
        ShopCount = shopCount;
        LevelCurveCount = levelCurveCount;
        EncounterTableCount = encounterTableCount;
        CampaignCount = campaignCount;
        SpriteCount = spriteCount;
        SoundCount = soundCount;
        AssetPaths = assetPaths.ToArray();
    }

    public string PackId { get; }

    public string Name { get; }

    public string Version { get; }

    public string License { get; }

    public IReadOnlyList<string> Authors { get; }

    public string Homepage { get; }

    public string Description { get; }

    public IReadOnlyList<ContentPackDependencyDefinition> Dependencies { get; }

    public IReadOnlyList<ContentPackCatalogRuntimeId> CardIds { get; }

    public IReadOnlyList<ContentPackCatalogRuntimeId> ActionIds { get; }

    public IReadOnlyList<ContentPackCatalogCharacter> Characters { get; }

    public IReadOnlyList<ContentPackCatalogEncounter> Encounters { get; }

    public IReadOnlyList<ContentPackCatalogMap> Maps { get; }

    public int ItemCount { get; }

    public int ShopCount { get; }

    public int LevelCurveCount { get; }

    public int EncounterTableCount { get; }

    public int CampaignCount { get; }

    public int SpriteCount { get; }

    public int SoundCount { get; }

    public IReadOnlyList<string> AssetPaths { get; }
}
