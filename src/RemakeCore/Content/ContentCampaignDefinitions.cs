namespace DbzLotss.RemakeCore.Content;

public sealed class ItemDefinition
{
    public string Id { get; set; } = "";

    public string Name { get; set; } = "";

    public string Kind { get; set; } = "";

    public int Price { get; set; }

    public int SellPrice { get; set; }

    public int MaxStack { get; set; } = 99;

    public string SpriteRef { get; set; } = "";

    public string SoundRef { get; set; } = "";

    public List<string> EffectRefs { get; set; } = new();

    public string EquipSlot { get; set; } = "";

    public StatBlock StatModifiers { get; set; } = new();

    public List<string> Tags { get; set; } = new();
}

public sealed class ShopDefinition
{
    public string Id { get; set; } = "";

    public string Name { get; set; } = "";

    public string CurrencyName { get; set; } = "currency";

    public List<ShopEntryDefinition> Entries { get; set; } = new();

    public List<string> Tags { get; set; } = new();
}

public sealed class ShopEntryDefinition
{
    public string ItemRef { get; set; } = "";

    public int Price { get; set; }

    public int Stock { get; set; }

    public string RequirementFlag { get; set; } = "";

    public List<string> Tags { get; set; } = new();
}

public sealed class LevelCurveDefinition
{
    public string Id { get; set; } = "";

    public string CharacterRef { get; set; } = "";

    public List<LevelCurveEntryDefinition> Levels { get; set; } = new();

    public List<string> Tags { get; set; } = new();
}

public sealed class LevelCurveEntryDefinition
{
    public int Level { get; set; }

    public long Experience { get; set; }

    public long BattlePower { get; set; }

    public int Rage { get; set; }

    public StatBlock Stats { get; set; } = new();

    public List<string> ActionRefs { get; set; } = new();

    public List<string> CardRefs { get; set; } = new();
}

public sealed class EncounterTableDefinition
{
    public string Id { get; set; } = "";

    public string Name { get; set; } = "";

    public List<EncounterTableEntryDefinition> Entries { get; set; } = new();

    public List<string> Tags { get; set; } = new();
}

public sealed class EncounterTableEntryDefinition
{
    public string EncounterRef { get; set; } = "";

    public int Weight { get; set; } = 1;

    public string RequirementFlag { get; set; } = "";

    public int MinLevel { get; set; }

    public int MaxLevel { get; set; }

    public List<string> Tags { get; set; } = new();
}

public sealed class CampaignDefinition
{
    public string Id { get; set; } = "";

    public string Name { get; set; } = "";

    public string StartScriptRef { get; set; } = "";

    public List<CampaignScriptDefinition> Scripts { get; set; } = new();

    public List<string> Tags { get; set; } = new();
}

public sealed class CampaignScriptDefinition
{
    public string Id { get; set; } = "";

    public List<CampaignStepDefinition> Steps { get; set; } = new();
}

public sealed class CampaignStepDefinition
{
    public string Id { get; set; } = "";

    public string Kind { get; set; } = "";

    public string SpeakerRef { get; set; } = "";

    public string Text { get; set; } = "";

    public string RequirementFlag { get; set; } = "";

    public string SetFlag { get; set; } = "";

    public string ClearFlag { get; set; } = "";

    public string ScriptRef { get; set; } = "";

    public string EncounterRef { get; set; } = "";

    public string ShopRef { get; set; } = "";

    public string MapRef { get; set; } = "";

    public string NodeRef { get; set; } = "";

    public string ItemRef { get; set; } = "";

    public int Quantity { get; set; }

    public int Currency { get; set; }

    public List<CampaignChoiceDefinition> Choices { get; set; } = new();

    public List<string> Tags { get; set; } = new();
}

public sealed class CampaignChoiceDefinition
{
    public string Label { get; set; } = "";

    public string ScriptRef { get; set; } = "";

    public string RequirementFlag { get; set; } = "";

    public string SetFlag { get; set; } = "";

    public List<string> Tags { get; set; } = new();
}
