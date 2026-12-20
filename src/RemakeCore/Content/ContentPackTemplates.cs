namespace DbzLotss.RemakeCore.Content;

public static class ContentPackTemplates
{
    public const string StarterTemplate = "starter";
    public const string AdvancedTemplate = "advanced";

    public static ContentPack CreatePack(string packId, string name = "Starter Pack", string template = StarterTemplate)
    {
        return NormalizeTemplate(template) switch
        {
            StarterTemplate => CreateStarterPack(packId, name),
            AdvancedTemplate => CreateAdvancedPack(packId, name),
            _ => throw new ArgumentException($"Unknown content pack template '{template}'.", nameof(template))
        };
    }

    public static ContentPack CreateStarterPack(string packId, string name = "Starter Pack")
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(packId);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        var pack = new ContentPack
        {
            Metadata = new ContentPackMetadata
            {
                PackId = packId,
                Name = name,
                Version = "0.1.0",
                License = "CC0-1.0",
                Description = "Starter asset-free content pack. Replace placeholder paths with files you own."
            },
            Characters =
            {
                new CharacterDefinition
                {
                    Id = Id(packId, "hero"),
                    Role = "playable",
                    Stats = new StatBlock { Hp = 100, Ki = 20, Attack = 12, Defense = 8, Speed = 6 },
                    SpriteRefs = { ["battle"] = Id(packId, "hero.battle"), ["portrait"] = Id(packId, "hero.portrait") },
                    CardRefs = { Id(packId, "card.hero") },
                    ActionRefs = { Id(packId, "quick_strike") }
                },
                new CharacterDefinition
                {
                    Id = Id(packId, "enemy"),
                    Role = "enemy",
                    Stats = new StatBlock { Hp = 80, Ki = 10, Attack = 8, Defense = 6, Speed = 4 },
                    SpriteRefs = { ["battle"] = Id(packId, "enemy.battle") },
                    CardRefs = { Id(packId, "card.enemy") },
                    ActionRefs = { Id(packId, "quick_strike") }
                }
            },
            Cards =
            {
                new CardDefinition
                {
                    Id = Id(packId, "card.hero"),
                    Rank = 1,
                    Suit = Id(packId, "suit.power"),
                    BattlePower = 10,
                    ActionRefs = { Id(packId, "quick_strike") }
                },
                new CardDefinition
                {
                    Id = Id(packId, "card.enemy"),
                    Rank = 1,
                    Suit = Id(packId, "suit.strike"),
                    BattlePower = 8,
                    ActionRefs = { Id(packId, "quick_strike") }
                }
            },
            Actions =
            {
                new ActionDefinition
                {
                    Id = Id(packId, "quick_strike"),
                    Type = "physical",
                    Target = "opponent",
                    KiCost = 0,
                    SelectorMetadata = 1,
                    DamageScale = 8,
                    EffectRefs = { Id(packId, "quick_strike.effect") },
                    SpriteRefs = { ["impact"] = Id(packId, "impact.sprite") },
                    SoundRefs = { ["impact"] = Id(packId, "impact.sound") }
                }
            },
            Effects =
            {
                new EffectDefinition
                {
                    Id = Id(packId, "quick_strike.effect"),
                    Kind = "damage",
                    Operations =
                    {
                        new EffectOperation { Op = "playSound", SoundRef = Id(packId, "impact.sound") },
                        new EffectOperation { Op = "spawnSprite", SpriteRef = Id(packId, "impact.sprite") },
                        new EffectOperation { Op = "modifyHp", Target = "target", Amount = -8 }
                    }
                }
            },
            Sprites =
            {
                Sprite(Id(packId, "hero.battle"), "sheet", "sprites/hero-battle.png", frameWidth: 64, frameHeight: 64),
                Sprite(Id(packId, "hero.portrait"), "portrait", "sprites/hero-portrait.png"),
                Sprite(Id(packId, "enemy.battle"), "sheet", "sprites/enemy-battle.png", frameWidth: 64, frameHeight: 64),
                Sprite(Id(packId, "impact.sprite"), "animation", "sprites/impact.png", frameWidth: 32, frameHeight: 32)
            },
            Sounds =
            {
                Sound(Id(packId, "impact.sound"), "sfx", "sounds/impact.wav")
            },
            Encounters =
            {
                new EncounterDefinition
                {
                    Id = Id(packId, "encounter.training"),
                    Name = "Training Battle",
                    PlayerRefs = { Id(packId, "hero") },
                    OpponentRefs = { Id(packId, "enemy") },
                    Rewards =
                    {
                        Experience = 25,
                        Currency = 3,
                        FlagRefs = { Id(packId, "flag.training_reward") },
                        StatBonuses =
                        {
                            new EncounterStatRewardDefinition
                            {
                                CharacterRef = Id(packId, "hero"),
                                Stats = new StatBlock { Attack = 1 }
                            }
                        }
                    }
                }
            },
            Maps =
            {
                new MapDefinition
                {
                    Id = Id(packId, "map.training"),
                    Name = "Training Map",
                    StartNodeRef = Id(packId, "node.start"),
                    Nodes =
                    {
                        new MapNodeDefinition { Id = Id(packId, "node.start"), Name = "Start", Kind = "start", X = 0, Y = 0 },
                        new MapNodeDefinition
                        {
                            Id = Id(packId, "node.training"),
                            Name = "Training Battle",
                            Kind = "battle",
                            X = 1,
                            Y = 0,
                            EncounterRef = Id(packId, "encounter.training"),
                            SetFlagOnEncounterComplete = Id(packId, "flag.training_complete")
                        },
                        new MapNodeDefinition { Id = Id(packId, "node.reward"), Name = "Reward", Kind = "story", X = 2, Y = 0 }
                    },
                    Routes =
                    {
                        new MapRouteDefinition
                        {
                            FromNodeRef = Id(packId, "node.start"),
                            ToNodeRef = Id(packId, "node.training"),
                            Label = "Training"
                        },
                        new MapRouteDefinition
                        {
                            FromNodeRef = Id(packId, "node.training"),
                            ToNodeRef = Id(packId, "node.reward"),
                            Label = "Reward",
                            RequirementFlag = Id(packId, "flag.training_complete")
                        }
                    }
                }
            },
            Items =
            {
                new ItemDefinition
                {
                    Id = Id(packId, "item.training_capsule"),
                    Name = "Training Capsule",
                    Kind = "consumable",
                    Price = 5,
                    SellPrice = 2,
                    MaxStack = 9
                }
            },
            Shops =
            {
                new ShopDefinition
                {
                    Id = Id(packId, "shop.training"),
                    Name = "Training Shop",
                    Entries =
                    {
                        new ShopEntryDefinition
                        {
                            ItemRef = Id(packId, "item.training_capsule"),
                            Price = 5
                        }
                    }
                }
            },
            LevelCurves =
            {
                new LevelCurveDefinition
                {
                    Id = Id(packId, "curve.hero"),
                    CharacterRef = Id(packId, "hero"),
                    Levels =
                    {
                        new LevelCurveEntryDefinition
                        {
                            Level = 1,
                            Experience = 0,
                            Stats = new StatBlock { Hp = 100, Ki = 20, Attack = 12, Defense = 8, Speed = 6 }
                        },
                        new LevelCurveEntryDefinition
                        {
                            Level = 2,
                            Experience = 25,
                            Stats = new StatBlock { Hp = 105, Ki = 20, Attack = 13, Defense = 8, Speed = 6 },
                            ActionRefs = { Id(packId, "quick_strike") }
                        }
                    }
                }
            },
            EncounterTables =
            {
                new EncounterTableDefinition
                {
                    Id = Id(packId, "encounter_table.training"),
                    Name = "Training Encounters",
                    Entries =
                    {
                        new EncounterTableEntryDefinition
                        {
                            EncounterRef = Id(packId, "encounter.training"),
                            Weight = 1
                        }
                    }
                }
            },
            Campaigns =
            {
                new CampaignDefinition
                {
                    Id = Id(packId, "campaign.main"),
                    Name = "Main Campaign",
                    StartScriptRef = Id(packId, "script.start"),
                    Scripts =
                    {
                        new CampaignScriptDefinition
                        {
                            Id = Id(packId, "script.start"),
                            Steps =
                            {
                                new CampaignStepDefinition
                                {
                                    Id = Id(packId, "step.intro"),
                                    Kind = "dialogue",
                                    SpeakerRef = Id(packId, "hero"),
                                    Text = "Training begins."
                                },
                                new CampaignStepDefinition
                                {
                                    Id = Id(packId, "step.choice"),
                                    Kind = "choice",
                                    Choices =
                                    {
                                        new CampaignChoiceDefinition
                                        {
                                            Label = "Start training",
                                            ScriptRef = Id(packId, "script.training"),
                                            SetFlag = Id(packId, "flag.training_started")
                                        }
                                    }
                                }
                            }
                        },
                        new CampaignScriptDefinition
                        {
                            Id = Id(packId, "script.training"),
                            Steps =
                            {
                                new CampaignStepDefinition
                                {
                                    Id = Id(packId, "step.grant_item"),
                                    Kind = "grantItem",
                                    ItemRef = Id(packId, "item.training_capsule"),
                                    Quantity = 1
                                },
                                new CampaignStepDefinition
                                {
                                    Id = Id(packId, "step.open_shop"),
                                    Kind = "openShop",
                                    ShopRef = Id(packId, "shop.training")
                                },
                                new CampaignStepDefinition
                                {
                                    Id = Id(packId, "step.start_battle"),
                                    Kind = "startEncounter",
                                    EncounterRef = Id(packId, "encounter.training")
                                },
                                new CampaignStepDefinition
                                {
                                    Id = Id(packId, "step.end"),
                                    Kind = "end"
                                }
                            }
                        }
                    }
                }
            }
        };

        ContentPackLoader.Validate(pack);
        return pack;
    }

    public static ContentPack CreateAdvancedPack(string packId, string name = "Advanced Authoring Pack")
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(packId);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        var pack = new ContentPack
        {
            Metadata = new ContentPackMetadata
            {
                PackId = packId,
                Name = name,
                Version = "0.1.0",
                License = "CC0-1.0",
                Description = "Advanced asset-free recipe pack. Replace placeholder paths with files you own."
            },
            Characters =
            {
                new CharacterDefinition
                {
                    Id = Id(packId, "hero"),
                    Role = "playable",
                    Stats = new StatBlock { Hp = 120, Ki = 10, Attack = 14, Defense = 7, Speed = 6 },
                    SpriteRefs = { ["battle"] = Id(packId, "hero.battle"), ["portrait"] = Id(packId, "hero.portrait") },
                    CardRefs = { Id(packId, "card.hero_tactics") },
                    ActionRefs =
                    {
                        Id(packId, "focus"),
                        Id(packId, "combo_strike"),
                        Id(packId, "burst_beam")
                    }
                },
                new CharacterDefinition
                {
                    Id = Id(packId, "guardian"),
                    Role = "enemy",
                    Stats = new StatBlock { Hp = 95, Ki = 12, Attack = 9, Defense = 7, Speed = 5 },
                    SpriteRefs = { ["battle"] = Id(packId, "guardian.battle") },
                    CardRefs = { Id(packId, "card.guardian_pattern") },
                    ActionRefs = { Id(packId, "claw"), Id(packId, "taunt") }
                }
            },
            Cards =
            {
                new CardDefinition
                {
                    Id = Id(packId, "card.hero_tactics"),
                    Rank = 2,
                    Suit = Id(packId, "suit.focus"),
                    BattlePower = 12,
                    ActionRefs =
                    {
                        Id(packId, "focus"),
                        Id(packId, "combo_strike"),
                        Id(packId, "burst_beam")
                    }
                },
                new CardDefinition
                {
                    Id = Id(packId, "card.guardian_pattern"),
                    Rank = 1,
                    Suit = Id(packId, "suit.pressure"),
                    BattlePower = 8,
                    ActionRefs = { Id(packId, "claw"), Id(packId, "taunt") }
                }
            },
            Actions =
            {
                new ActionDefinition
                {
                    Id = Id(packId, "focus"),
                    Type = "support",
                    Target = "self",
                    SelectorMetadata = 16,
                    EffectRefs = { Id(packId, "focus.effect") },
                    SpriteRefs = { ["aura"] = Id(packId, "focus.aura") },
                    SoundRefs = { ["charge"] = Id(packId, "focus.sound") }
                },
                new ActionDefinition
                {
                    Id = Id(packId, "combo_strike"),
                    Type = "physical",
                    Target = "opponent",
                    SelectorMetadata = 17,
                    DamageScale = 10,
                    EffectRefs = { Id(packId, "combo.effect") },
                    SpriteRefs = { ["impact"] = Id(packId, "combo.slash") },
                    SoundRefs = { ["impact"] = Id(packId, "combo.sound") }
                },
                new ActionDefinition
                {
                    Id = Id(packId, "burst_beam"),
                    Type = "energy",
                    Target = "opponent",
                    KiCost = 8,
                    SelectorMetadata = 18,
                    DamageScale = 18,
                    EffectRefs = { Id(packId, "burst.effect") },
                    SpriteRefs = { ["beam"] = Id(packId, "burst.beam") },
                    SoundRefs = { ["cast"] = Id(packId, "burst.sound") }
                },
                new ActionDefinition
                {
                    Id = Id(packId, "claw"),
                    Type = "physical",
                    Target = "opponent",
                    SelectorMetadata = 32,
                    DamageScale = 7,
                    EffectRefs = { Id(packId, "claw.effect") },
                    SpriteRefs = { ["impact"] = Id(packId, "claw.slash") },
                    SoundRefs = { ["impact"] = Id(packId, "claw.sound") }
                },
                new ActionDefinition
                {
                    Id = Id(packId, "taunt"),
                    Type = "status",
                    Target = "opponent",
                    SelectorMetadata = 33,
                    EffectRefs = { Id(packId, "taunt.effect") },
                    SoundRefs = { ["voice"] = Id(packId, "taunt.sound") }
                }
            },
            Effects =
            {
                new EffectDefinition
                {
                    Id = Id(packId, "focus.effect"),
                    Kind = "resource",
                    Operations =
                    {
                        new EffectOperation { Op = "playSound", SoundRef = Id(packId, "focus.sound") },
                        new EffectOperation { Op = "spawnSprite", SpriteRef = Id(packId, "focus.aura") },
                        new EffectOperation { Op = "modifyStat", Target = "self", Stat = "attack", Amount = 3 },
                        new EffectOperation { Op = "modifyKi", Target = "self", Amount = 4 },
                        new EffectOperation { Op = "applyStatus", Target = "self", StatusId = Id(packId, "status.focused"), DurationTurns = 2 },
                        new EffectOperation { Op = "wait", DurationMs = 90 }
                    }
                },
                new EffectDefinition
                {
                    Id = Id(packId, "combo.effect"),
                    Kind = "damage",
                    Operations =
                    {
                        new EffectOperation { Op = "playSound", SoundRef = Id(packId, "combo.sound") },
                        new EffectOperation { Op = "spawnSprite", SpriteRef = Id(packId, "combo.slash") },
                        new EffectOperation { Op = "modifyHp", Target = "target", Amount = -14 },
                        new EffectOperation { Op = "runEffect", EffectRef = Id(packId, "combo.bleed") }
                    }
                },
                new EffectDefinition
                {
                    Id = Id(packId, "combo.bleed"),
                    Kind = "status",
                    Operations =
                    {
                        new EffectOperation { Op = "applyStatus", Target = "target", StatusId = Id(packId, "status.bleeding"), DurationTurns = 3 },
                        new EffectOperation { Op = "modifyHp", Target = "target", Amount = -4 }
                    }
                },
                new EffectDefinition
                {
                    Id = Id(packId, "burst.effect"),
                    Kind = "damage",
                    Operations =
                    {
                        new EffectOperation { Op = "playSound", SoundRef = Id(packId, "burst.sound") },
                        new EffectOperation { Op = "spawnSprite", SpriteRef = Id(packId, "burst.beam") },
                        new EffectOperation { Op = "wait", DurationMs = 140 },
                        new EffectOperation { Op = "modifyKi", Target = "self", Amount = -8 },
                        new EffectOperation { Op = "modifyHp", Target = "target", Amount = -28 },
                        new EffectOperation { Op = "clearStatus", Target = "self", StatusId = Id(packId, "status.focused") }
                    }
                },
                new EffectDefinition
                {
                    Id = Id(packId, "claw.effect"),
                    Kind = "damage",
                    Operations =
                    {
                        new EffectOperation { Op = "playSound", SoundRef = Id(packId, "claw.sound") },
                        new EffectOperation { Op = "spawnSprite", SpriteRef = Id(packId, "claw.slash") },
                        new EffectOperation { Op = "modifyHp", Target = "target", Amount = -8 }
                    }
                },
                new EffectDefinition
                {
                    Id = Id(packId, "taunt.effect"),
                    Kind = "status",
                    Operations =
                    {
                        new EffectOperation { Op = "playSound", SoundRef = Id(packId, "taunt.sound") },
                        new EffectOperation { Op = "applyStatus", Target = "target", StatusId = Id(packId, "status.shaken"), DurationTurns = 2 },
                        new EffectOperation { Op = "modifyStat", Target = "target", Stat = "defense", Amount = -1 },
                        new EffectOperation { Op = "setFlag", Target = "target", FlagId = Id(packId, "flag.taunted") }
                    }
                }
            },
            Sprites =
            {
                Sprite(Id(packId, "hero.battle"), "sheet", "sprites/hero-battle.png", frameWidth: 64, frameHeight: 64),
                Sprite(Id(packId, "hero.portrait"), "portrait", "sprites/hero-portrait.png"),
                Sprite(Id(packId, "guardian.battle"), "sheet", "sprites/guardian-battle.png", frameWidth: 64, frameHeight: 64),
                FocusAuraSprite(packId),
                Sprite(Id(packId, "combo.slash"), "animation", "sprites/combo-slash.png", frameWidth: 32, frameHeight: 32),
                Sprite(Id(packId, "burst.beam"), "animation", "sprites/burst-beam.png", frameWidth: 48, frameHeight: 24),
                Sprite(Id(packId, "claw.slash"), "animation", "sprites/claw-slash.png", frameWidth: 32, frameHeight: 32),
                Sprite(Id(packId, "map.background"), "single", "sprites/map-background.png"),
                Sprite(Id(packId, "map.camp"), "ui", "sprites/map-camp.png"),
                Sprite(Id(packId, "map.duel"), "ui", "sprites/map-duel.png"),
                Sprite(Id(packId, "map.reward"), "ui", "sprites/map-reward.png")
            },
            Sounds =
            {
                Sound(Id(packId, "focus.sound"), "sfx", "sounds/focus.wav", volume: 0.75),
                Sound(Id(packId, "combo.sound"), "sfx", "sounds/combo.wav", volume: 0.9),
                Sound(Id(packId, "burst.sound"), "sfx", "sounds/burst.wav", volume: 0.85),
                Sound(Id(packId, "claw.sound"), "sfx", "sounds/claw.wav", volume: 0.85),
                Sound(Id(packId, "taunt.sound"), "voice", "sounds/taunt.wav", volume: 0.8),
                Sound(Id(packId, "map.music"), "music", "sounds/map-theme.ogg", mimeType: "audio/ogg", volume: 0.6, loop: true)
            },
            Encounters =
            {
                new EncounterDefinition
                {
                    Id = Id(packId, "encounter.guardian_duel"),
                    Name = "Guardian Duel",
                    PlayerRefs = { Id(packId, "hero") },
                    OpponentRefs = { Id(packId, "guardian") },
                    Rewards =
                    {
                        Experience = 50,
                        Currency = 10,
                        FlagRefs = { Id(packId, "flag.duel_reward") },
                        StatBonuses =
                        {
                            new EncounterStatRewardDefinition
                            {
                                CharacterRef = Id(packId, "hero"),
                                Stats = new StatBlock { Hp = 5, Ki = 2, Attack = 1 }
                            }
                        }
                    }
                }
            },
            Maps =
            {
                new MapDefinition
                {
                    Id = Id(packId, "map.training_path"),
                    Name = "Training Path",
                    StartNodeRef = Id(packId, "node.camp"),
                    BackgroundSpriteRef = Id(packId, "map.background"),
                    MusicSoundRef = Id(packId, "map.music"),
                    Nodes =
                    {
                        new MapNodeDefinition
                        {
                            Id = Id(packId, "node.camp"),
                            Name = "Camp",
                            Kind = "start",
                            X = 0,
                            Y = 0,
                            SpriteRef = Id(packId, "map.camp")
                        },
                        new MapNodeDefinition
                        {
                            Id = Id(packId, "node.duel"),
                            Name = "Guardian Duel",
                            Kind = "battle",
                            X = 1,
                            Y = 0,
                            EncounterRef = Id(packId, "encounter.guardian_duel"),
                            SetFlagOnEncounterComplete = Id(packId, "flag.duel_complete"),
                            SpriteRef = Id(packId, "map.duel")
                        },
                        new MapNodeDefinition
                        {
                            Id = Id(packId, "node.reward"),
                            Name = "Reward",
                            Kind = "story",
                            X = 2,
                            Y = 0,
                            SpriteRef = Id(packId, "map.reward")
                        }
                    },
                    Routes =
                    {
                        new MapRouteDefinition
                        {
                            FromNodeRef = Id(packId, "node.camp"),
                            ToNodeRef = Id(packId, "node.duel"),
                            Label = "Challenge"
                        },
                        new MapRouteDefinition
                        {
                            FromNodeRef = Id(packId, "node.duel"),
                            ToNodeRef = Id(packId, "node.reward"),
                            Label = "Claim Reward",
                            RequirementFlag = Id(packId, "flag.duel_complete"),
                            SetFlag = Id(packId, "flag.reward_path_seen")
                        }
                    }
                }
            },
            Items =
            {
                new ItemDefinition
                {
                    Id = Id(packId, "item.focus_capsule"),
                    Name = "Focus Capsule",
                    Kind = "consumable",
                    Price = 12,
                    SellPrice = 6,
                    MaxStack = 9,
                    EffectRefs = { Id(packId, "focus.effect") }
                }
            },
            Shops =
            {
                new ShopDefinition
                {
                    Id = Id(packId, "shop.camp"),
                    Name = "Camp Supplies",
                    Entries =
                    {
                        new ShopEntryDefinition
                        {
                            ItemRef = Id(packId, "item.focus_capsule"),
                            Price = 12
                        }
                    }
                }
            },
            LevelCurves =
            {
                new LevelCurveDefinition
                {
                    Id = Id(packId, "curve.hero"),
                    CharacterRef = Id(packId, "hero"),
                    Levels =
                    {
                        new LevelCurveEntryDefinition
                        {
                            Level = 1,
                            Experience = 0,
                            Stats = new StatBlock { Hp = 120, Ki = 10, Attack = 14, Defense = 7, Speed = 6 }
                        },
                        new LevelCurveEntryDefinition
                        {
                            Level = 2,
                            Experience = 50,
                            Stats = new StatBlock { Hp = 125, Ki = 12, Attack = 15, Defense = 7, Speed = 6 },
                            ActionRefs = { Id(packId, "burst_beam") },
                            CardRefs = { Id(packId, "card.hero_tactics") }
                        }
                    }
                }
            },
            EncounterTables =
            {
                new EncounterTableDefinition
                {
                    Id = Id(packId, "encounter_table.training_path"),
                    Name = "Training Path Encounters",
                    Entries =
                    {
                        new EncounterTableEntryDefinition
                        {
                            EncounterRef = Id(packId, "encounter.guardian_duel"),
                            Weight = 1
                        }
                    }
                }
            },
            Campaigns =
            {
                new CampaignDefinition
                {
                    Id = Id(packId, "campaign.main"),
                    Name = "Main Campaign",
                    StartScriptRef = Id(packId, "script.camp"),
                    Scripts =
                    {
                        new CampaignScriptDefinition
                        {
                            Id = Id(packId, "script.camp"),
                            Steps =
                            {
                                new CampaignStepDefinition
                                {
                                    Id = Id(packId, "step.camp_intro"),
                                    Kind = "dialogue",
                                    SpeakerRef = Id(packId, "hero"),
                                    Text = "Prepare for the guardian duel."
                                },
                                new CampaignStepDefinition
                                {
                                    Id = Id(packId, "step.camp_choice"),
                                    Kind = "choice",
                                    Choices =
                                    {
                                        new CampaignChoiceDefinition
                                        {
                                            Label = "Challenge the guardian",
                                            ScriptRef = Id(packId, "script.guardian_duel"),
                                            SetFlag = Id(packId, "flag.challenge_accepted")
                                        }
                                    }
                                }
                            }
                        },
                        new CampaignScriptDefinition
                        {
                            Id = Id(packId, "script.guardian_duel"),
                            Steps =
                            {
                                new CampaignStepDefinition
                                {
                                    Id = Id(packId, "step.grant_focus"),
                                    Kind = "grantItem",
                                    ItemRef = Id(packId, "item.focus_capsule"),
                                    Quantity = 1
                                },
                                new CampaignStepDefinition
                                {
                                    Id = Id(packId, "step.shop"),
                                    Kind = "openShop",
                                    ShopRef = Id(packId, "shop.camp")
                                },
                                new CampaignStepDefinition
                                {
                                    Id = Id(packId, "step.encounter"),
                                    Kind = "startEncounter",
                                    EncounterRef = Id(packId, "encounter.guardian_duel")
                                },
                                new CampaignStepDefinition
                                {
                                    Id = Id(packId, "step.map_reward"),
                                    Kind = "moveMap",
                                    MapRef = Id(packId, "map.training_path"),
                                    NodeRef = Id(packId, "node.reward")
                                },
                                new CampaignStepDefinition
                                {
                                    Id = Id(packId, "step.end"),
                                    Kind = "end"
                                }
                            }
                        }
                    }
                }
            }
        };

        ContentPackLoader.Validate(pack);
        return pack;
    }

    public static string NormalizeTemplate(string template)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(template);
        return template.Trim().ToLowerInvariant() switch
        {
            "basic" => StarterTemplate,
            StarterTemplate => StarterTemplate,
            AdvancedTemplate => AdvancedTemplate,
            _ => template.Trim().ToLowerInvariant()
        };
    }

    private static string Id(string packId, string suffix)
    {
        return $"{packId}.{suffix}";
    }

    private static SpriteAsset Sprite(
        string id,
        string kind,
        string path,
        string mimeType = "image/png",
        int frameWidth = 0,
        int frameHeight = 0)
    {
        return new SpriteAsset
        {
            Id = id,
            Kind = kind,
            Path = path,
            MimeType = mimeType,
            FrameWidth = frameWidth,
            FrameHeight = frameHeight
        };
    }

    private static SpriteAsset FocusAuraSprite(string packId)
    {
        var sprite = Sprite(Id(packId, "focus.aura"), "animation", "sprites/focus-aura.png", frameWidth: 48, frameHeight: 48);
        sprite.Frames.Add(new SpriteFrameRect { X = 0, Y = 0, Width = 48, Height = 48, PivotX = 24, PivotY = 42 });
        sprite.Frames.Add(new SpriteFrameRect { X = 48, Y = 0, Width = 48, Height = 48, PivotX = 24, PivotY = 42 });
        sprite.Frames.Add(new SpriteFrameRect { X = 96, Y = 0, Width = 48, Height = 48, PivotX = 24, PivotY = 42 });
        sprite.Animations.Add(new SpriteAnimation
        {
            Id = Id(packId, "anim.focus.loop"),
            FrameIndexes = { 0, 1, 2 },
            Fps = 12,
            Loop = true
        });

        return sprite;
    }

    private static SoundAsset Sound(
        string id,
        string kind,
        string path,
        string mimeType = "audio/wav",
        double volume = 1,
        bool loop = false)
    {
        return new SoundAsset
        {
            Id = id,
            Kind = kind,
            Path = path,
            MimeType = mimeType,
            Volume = volume,
            Loop = loop
        };
    }
}
