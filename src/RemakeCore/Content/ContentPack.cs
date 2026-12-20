using System.Text.Json.Serialization;

namespace DbzLotss.RemakeCore.Content;

public sealed class ContentPack
{
    [JsonPropertyName("$schema")]
    public string Schema { get; set; } = "content-pack.schema.json";

    public ContentPackMetadata Metadata { get; set; } = new();

    public List<CharacterDefinition> Characters { get; set; } = new();

    public List<CardDefinition> Cards { get; set; } = new();

    public List<ActionDefinition> Actions { get; set; } = new();

    public List<EffectDefinition> Effects { get; set; } = new();

    public List<SpriteAsset> Sprites { get; set; } = new();

    public List<SoundAsset> Sounds { get; set; } = new();

    public List<EncounterDefinition> Encounters { get; set; } = new();

    public List<MapDefinition> Maps { get; set; } = new();

    public List<ItemDefinition> Items { get; set; } = new();

    public List<ShopDefinition> Shops { get; set; } = new();

    public List<LevelCurveDefinition> LevelCurves { get; set; } = new();

    public List<EncounterTableDefinition> EncounterTables { get; set; } = new();

    public List<CampaignDefinition> Campaigns { get; set; } = new();

    public List<StoryDefinition> Stories { get; set; } = new();

    public List<BehaviorDefinition> Behaviors { get; set; } = new();
}

public sealed class ContentPackMetadata
{
    public string SchemaVersion { get; set; } = "1.0.0";

    public string PackId { get; set; } = "";

    public string Name { get; set; } = "";

    public string Version { get; set; } = "0.1.0";

    public string License { get; set; } = "";

    public List<string> Authors { get; set; } = new();

    public string Homepage { get; set; } = "";

    public string Description { get; set; } = "";

    public List<ContentPackDependencyDefinition> Dependencies { get; set; } = new();
}

public sealed class ContentPackDependencyDefinition
{
    public string PackId { get; set; } = "";

    public string Version { get; set; } = "";

    public bool Optional { get; set; }
}

public sealed class CharacterDefinition
{
    public string Id { get; set; } = "";

    public string Role { get; set; } = "";

    public StatBlock Stats { get; set; } = new();

    public Dictionary<string, string> SpriteRefs { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public Dictionary<string, string> SoundRefs { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public List<string> CardRefs { get; set; } = new();

    public List<string> ActionRefs { get; set; } = new();

    public string BehaviorRef { get; set; } = "";

    /// <summary>
    /// Maximum number of consecutive attacks this character performs per submitted action.
    /// </summary>
    public int AttackCount { get; set; } = 1;

    public List<string> Tags { get; set; } = new();
}

public sealed class BehaviorDefinition
{
    public string Id { get; set; } = "";

    public List<BehaviorRule> Rules { get; set; } = new();

    public List<string> Tags { get; set; } = new();
}

public sealed class BehaviorRule
{
    public string Condition { get; set; } = "always";

    public int Threshold { get; set; }

    public int Amount { get; set; }

    public string FlagId { get; set; } = "";

    public string Action { get; set; } = "useAction";

    public string ActionRef { get; set; } = "";

    public string Tag { get; set; } = "";

    public string TargetSelector { get; set; } = "default";
}

public sealed class StatBlock
{
    public int Hp { get; set; }

    public int Ki { get; set; }

    public int Attack { get; set; }

    public int Defense { get; set; }

    public int Speed { get; set; }
}

public sealed class CardDefinition
{
    public string Id { get; set; } = "";

    public int Rank { get; set; }

    public string Suit { get; set; } = "";

    public int BattlePower { get; set; }

    public int KiCost { get; set; }

    public List<string> ActionRefs { get; set; } = new();

    public List<string> EffectRefs { get; set; } = new();

    public string SpriteRef { get; set; } = "";

    public string SoundRef { get; set; } = "";

    public List<string> Tags { get; set; } = new();
}

public sealed class ActionDefinition
{
    public string Id { get; set; } = "";

    public string Type { get; set; } = "";

    public string Target { get; set; } = "";

    public int KiCost { get; set; }

    public int Priority { get; set; }

    public int SelectorMetadata { get; set; }

    public int DamageScale { get; set; }

    public List<string> EffectRefs { get; set; } = new();

    public Dictionary<string, string> SpriteRefs { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public Dictionary<string, string> SoundRefs { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public List<string> Tags { get; set; } = new();
}

public sealed class EffectDefinition
{
    public string Id { get; set; } = "";

    public string Kind { get; set; } = "";

    public double Chance { get; set; } = 1;

    public int DurationTurns { get; set; }

    public string Stacking { get; set; } = "";

    public List<EffectOperation> Operations { get; set; } = new();

    public List<string> Tags { get; set; } = new();
}

public sealed class EffectOperation
{
    public string Op { get; set; } = "";

    public string Target { get; set; } = "";

    public string Stat { get; set; } = "";

    public int CardId { get; set; }

    public int Amount { get; set; }

    public int BitMask { get; set; }

    public int BonusAmount { get; set; }

    public int RandomMask { get; set; }

    public int RandomEquals { get; set; }

    public double Percent { get; set; }

    public string StatusId { get; set; } = "";

    public string FlagId { get; set; } = "";

    public string EffectRef { get; set; } = "";

    public string SpriteRef { get; set; } = "";

    public string SoundRef { get; set; } = "";

    public int DurationTurns { get; set; }

    public int DurationMs { get; set; }

    public double Chance { get; set; } = 1;
}

public sealed class SpriteAsset
{
    public string Id { get; set; } = "";

    public string Kind { get; set; } = "";

    public string Path { get; set; } = "";

    public string MimeType { get; set; } = "";

    public int FrameWidth { get; set; }

    public int FrameHeight { get; set; }

    public List<SpriteFrameRect> Frames { get; set; } = new();

    public List<SpriteAnimation> Animations { get; set; } = new();

    public List<string> Tags { get; set; } = new();
}

public sealed class SpriteFrameRect
{
    public int X { get; set; }

    public int Y { get; set; }

    public int Width { get; set; }

    public int Height { get; set; }

    public double PivotX { get; set; }

    public double PivotY { get; set; }
}

public sealed class SpriteAnimation
{
    public string Id { get; set; } = "";

    public List<int> FrameIndexes { get; set; } = new();

    public double Fps { get; set; } = 12;

    public bool Loop { get; set; }
}

public sealed class SoundAsset
{
    public string Id { get; set; } = "";

    public string Kind { get; set; } = "";

    public string Path { get; set; } = "";

    public string MimeType { get; set; } = "";

    public double Volume { get; set; } = 1;

    public bool Loop { get; set; }

    public int StartMs { get; set; }

    public int EndMs { get; set; }

    public List<string> Tags { get; set; } = new();
}

public sealed class EncounterDefinition
{
    public string Id { get; set; } = "";

    public string Name { get; set; } = "";

    public List<string> PlayerRefs { get; set; } = new();

    public List<string> OpponentRefs { get; set; } = new();

    public EncounterRewardsDefinition Rewards { get; set; } = new();

    public List<string> Tags { get; set; } = new();
}

public sealed class EncounterRewardsDefinition
{
    public int Experience { get; set; }

    public int Currency { get; set; }

    public List<string> FlagRefs { get; set; } = new();

    public List<EncounterStatRewardDefinition> StatBonuses { get; set; } = new();

    public List<EncounterCharacterExperienceDefinition> CharacterExperience { get; set; } = new();
}

public sealed class EncounterStatRewardDefinition
{
    public string CharacterRef { get; set; } = "";

    public StatBlock Stats { get; set; } = new();
}

public sealed class EncounterCharacterExperienceDefinition
{
    public string CharacterRef { get; set; } = "";

    public int Amount { get; set; }
}

public sealed class MapDefinition
{
    public string Id { get; set; } = "";

    public string Name { get; set; } = "";

    public string StartNodeRef { get; set; } = "";

    public string BackgroundSpriteRef { get; set; } = "";

    public string MusicSoundRef { get; set; } = "";

    public List<MapNodeDefinition> Nodes { get; set; } = new();

    public List<MapRouteDefinition> Routes { get; set; } = new();

    public List<string> Tags { get; set; } = new();
}

public sealed class MapNodeDefinition
{
    public string Id { get; set; } = "";

    public string Name { get; set; } = "";

    public string Kind { get; set; } = "";

    public int X { get; set; }

    public int Y { get; set; }

    public string EncounterRef { get; set; } = "";

    public string SetFlagOnEncounterComplete { get; set; } = "";

    public string SpriteRef { get; set; } = "";

    public List<string> Tags { get; set; } = new();
}

public sealed class MapRouteDefinition
{
    public string FromNodeRef { get; set; } = "";

    public string ToNodeRef { get; set; } = "";

    public string Label { get; set; } = "";

    public bool OneWay { get; set; }

    public string RequirementFlag { get; set; } = "";

    public string SetFlag { get; set; } = "";

    public List<string> Tags { get; set; } = new();
}
