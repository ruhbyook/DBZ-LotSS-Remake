namespace DbzLotss.RemakeCore.Content;

public static class ContentPackCatalogBuilder
{
    public static ContentPackCatalog Build(ContentPack pack)
    {
        ArgumentNullException.ThrowIfNull(pack);

        var runtime = ContentPackRuntimeBuilder.Build(pack);
        return Build(pack, runtime);
    }

    public static ContentPackCatalog Build(ContentPack pack, ContentPackRuntimeCatalog runtime)
    {
        ArgumentNullException.ThrowIfNull(pack);
        ArgumentNullException.ThrowIfNull(runtime);
        ContentPackLoader.Validate(pack);

        return new ContentPackCatalog(
            pack.Metadata.PackId,
            pack.Metadata.Name,
            pack.Metadata.Version,
            pack.Metadata.License,
            pack.Metadata.Authors,
            pack.Metadata.Homepage,
            pack.Metadata.Description,
            pack.Metadata.Dependencies,
            CreateRuntimeIds(runtime.CardIds),
            CreateRuntimeIds(runtime.ActionIds),
            pack.Characters.Select(CreateCharacter).ToArray(),
            pack.Encounters.Select(CreateEncounter).ToArray(),
            pack.Maps.Select(CreateMap).ToArray(),
            pack.Items.Count,
            pack.Shops.Count,
            pack.LevelCurves.Count,
            pack.EncounterTables.Count,
            pack.Campaigns.Count,
            pack.Sprites.Count,
            pack.Sounds.Count,
            CreateAssetPaths(pack));
    }

    private static IReadOnlyList<ContentPackCatalogRuntimeId> CreateRuntimeIds(
        IReadOnlyDictionary<string, byte> runtimeIds)
    {
        return runtimeIds
            .OrderBy(pair => pair.Value)
            .Select(pair => new ContentPackCatalogRuntimeId(pair.Key, pair.Value))
            .ToArray();
    }

    private static ContentPackCatalogCharacter CreateCharacter(CharacterDefinition character)
    {
        return new ContentPackCatalogCharacter(
            character.Id,
            character.Role,
            character.Stats.Hp,
            character.Stats.Ki,
            character.Stats.Attack,
            character.Stats.Defense,
            character.Stats.Speed,
            character.CardRefs,
            character.ActionRefs,
            character.AttackCount,
            character.Tags);
    }

    private static ContentPackCatalogEncounter CreateEncounter(EncounterDefinition encounter)
    {
        return new ContentPackCatalogEncounter(
            encounter.Id,
            encounter.Name,
            encounter.PlayerRefs,
            encounter.OpponentRefs,
            encounter.Rewards.Experience,
            encounter.Rewards.Currency,
            encounter.Rewards.FlagRefs);
    }

    private static ContentPackCatalogMap CreateMap(MapDefinition map)
    {
        return new ContentPackCatalogMap(
            map.Id,
            map.Name,
            map.StartNodeRef,
            map.Nodes.Count,
            map.Routes.Count,
            map.BackgroundSpriteRef,
            map.MusicSoundRef);
    }

    private static IReadOnlyList<string> CreateAssetPaths(ContentPack pack)
    {
        return pack.Sprites
            .Select(sprite => sprite.Path)
            .Concat(pack.Sounds.Select(sound => sound.Path))
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }
}
