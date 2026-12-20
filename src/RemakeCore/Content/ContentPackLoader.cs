using System.Text.Json;
using System.Text.RegularExpressions;

namespace DbzLotss.RemakeCore.Content;

public static class ContentPackLoader
{
    private static readonly Regex VersionPattern = new(
        @"^(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)(?:[-+][0-9A-Za-z.-]+)?$",
        RegexOptions.CultureInvariant);
    private static readonly Regex DependencyVersionPattern = new(
        @"^(?:0|[1-9]\d*|[xX*])(?:\.(?:0|[1-9]\d*|[xX*])){0,2}$",
        RegexOptions.CultureInvariant);

    private static readonly HashSet<string> CharacterRoles = CreateSet("playable", "enemy", "support", "neutral");
    private static readonly HashSet<string> ActionTypes = CreateSet("physical", "energy", "status", "support", "movement", "transform", "custom");
    private static readonly HashSet<string> Targets = CreateSet("self", "source", "target", "ally", "opponent", "all-allies", "all-opponents", "all-combatants", "all-records", "field");
    private static readonly HashSet<string> EffectKinds = CreateSet("damage", "healing", "stat-modifier", "status", "resource", "transform", "summon", "presentation", "custom");
    private static readonly HashSet<string> EffectStackingModes = CreateSet("replace", "stack", "refresh", "ignore");
    private static readonly HashSet<string> EffectOperations = CreateSet("modifyHp", "modifyKi", "modifyStat", "applyStatus", "clearStatus", "spawnSprite", "playSound", "runEffect", "wait", "setFlag", "clearFlag", "setControlBits", "setStatHalfPlusQuarter", "applyStatusCounter", "applySharedStatusCounter", "transferHpQuarter", "knockOut", "copyQueuedCardAndMultiplyBattlePower", "restoreQueuedCardAndDivideBattlePower", "copyStrongestEligiblePlayerRecord", "boostRandomActiveOpponentDefense", "drainKiByDivisorTable", "boostBattlePowerHalfOrQuarterOnce", "setKaiokenState", "runEffect28StagedResultForce", "runFollowUpPhaseEmitter", "runAttackScaleModifierPrepass", "setCard9AttackScaleStateBits", "runCard9AttackScaleGate", "runBattleHealPresentation", "stageSupportHpRecoveryTarget", "applySupportHpRecoveryStep", "stageSupportKiRecoveryTarget", "applySupportKiRecoveryStep", "runRoshiSupportBoostSetup", "runBulmaSupportCompactSetup", "runMrPopoSupportCompactSetup", "runPuarSupportFlag", "runKaioSupportSwapAndLoop", "runSpiritBombChargeGate", "runSpiritBombChargeProgress", "clearSpiritBombChargeState", "runBodySwitchPrepass", "runBodySwitchExecutor", "stageBodySwitchSwap", "restoreBodySwitchStagedRecords", "runBodySwitchCopyBack", "runDefeatedPartyScenarioTransition", "setGlobalFlag", "setGlobalFlagIfActiveCardEquals", "clearGlobalFlag", "setGlobalCounter", "setGlobalCounterIfActiveCardEquals", "incrementGlobalCounter", "clearGlobalCounter");
    private static readonly HashSet<string> Stats = CreateSet("hp", "ki", "attack", "defense", "defenseScale", "speed", "battlePower");
    private static readonly HashSet<string> SpriteKinds = CreateSet("single", "sheet", "atlas", "animation", "portrait", "ui");
    private static readonly HashSet<string> SpriteMimeTypes = CreateSet("image/png", "image/webp", "image/jpeg");
    private static readonly HashSet<string> SoundKinds = CreateSet("sfx", "music", "voice", "ambient", "ui");
    private static readonly HashSet<string> SoundMimeTypes = CreateSet("audio/ogg", "audio/wav", "audio/mpeg", "audio/flac");
    private static readonly HashSet<string> MapNodeKinds = CreateSet("start", "battle", "story", "shop", "rest", "choice", "custom");
    private static readonly HashSet<string> ItemKinds = CreateSet("consumable", "equipment", "key", "card", "quest", "material", "custom");
    private static readonly HashSet<string> EquipSlots = CreateSet("weapon", "armor", "accessory", "support");
    private static readonly HashSet<string> CampaignStepKinds = CreateSet("dialogue", "setFlag", "clearFlag", "grantItem", "grantCurrency", "startEncounter", "openShop", "moveMap", "choice", "jump", "end", "custom");

    private static readonly HashSet<string> StoryInstructionOps = CreateSet("say", "wait", "setFlag", "clearFlag", "label", "goto", "branchIfFlag", "branchIfNotFlag", "jumpScript", "end");

    private static readonly HashSet<string> BehaviorConditions = CreateSet("always", "selfHpBelowPercent", "selfKiAtLeast", "chance", "flagSet", "flagClear");

    private static readonly HashSet<string> BehaviorActions = CreateSet("useAction", "preferTag", "highestKiCost", "lowestKiCost", "cursorFallback");

    private static readonly HashSet<string> BehaviorTargetSelectors = CreateSet("default", "self", "firstAlive", "lowestHpEnemy", "highestHpEnemy");

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        AllowTrailingCommas = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        WriteIndented = true
    };

    public static ContentPack LoadFromFile(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        using var stream = File.OpenRead(path);
        return Load(stream);
    }

    public static ContentPack Load(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        var pack = JsonSerializer.Deserialize<ContentPack>(stream, JsonOptions)
            ?? throw new InvalidDataException("Content pack JSON was empty.");

        Validate(pack);
        return pack;
    }

    public static string ToJson(ContentPack pack)
    {
        ArgumentNullException.ThrowIfNull(pack);
        Validate(pack);
        return JsonSerializer.Serialize(pack, JsonOptions);
    }

    public static void Validate(ContentPack pack)
    {
        ArgumentNullException.ThrowIfNull(pack);

        if (pack.Metadata is null)
        {
            throw new InvalidDataException("Missing required object at metadata.");
        }

        var characters = RequireList(pack.Characters, "characters");
        var cards = RequireList(pack.Cards, "cards");
        var actions = RequireList(pack.Actions, "actions");
        var effects = RequireList(pack.Effects, "effects");
        var sprites = RequireList(pack.Sprites, "sprites");
        var sounds = RequireList(pack.Sounds, "sounds");
        var encounters = RequireList(pack.Encounters, "encounters");
        var maps = RequireList(pack.Maps, "maps");
        var items = RequireList(pack.Items, "items");
        var shops = RequireList(pack.Shops, "shops");
        var levelCurves = RequireList(pack.LevelCurves, "levelCurves");
        var encounterTables = RequireList(pack.EncounterTables, "encounterTables");
        var campaigns = RequireList(pack.Campaigns, "campaigns");
        var stories = RequireList(pack.Stories, "stories");
        var behaviors = RequireList(pack.Behaviors, "behaviors");

        ValidateMetadata(pack.Metadata);
        RequireId(pack.Metadata.PackId, "metadata.packId");
        var characterIds = RequireUniqueIds(characters.Select(item => item.Id), "characters");
        var cardIds = RequireUniqueIds(cards.Select(item => item.Id), "cards");
        var actionIds = RequireUniqueIds(actions.Select(item => item.Id), "actions");
        var effectIds = RequireUniqueIds(effects.Select(item => item.Id), "effects");
        var spriteIds = RequireUniqueIds(sprites.Select(item => item.Id), "sprites");
        var soundIds = RequireUniqueIds(sounds.Select(item => item.Id), "sounds");
        var encounterIds = RequireUniqueIds(encounters.Select(item => item.Id), "encounters");
        var mapIds = RequireUniqueIds(maps.Select(item => item.Id), "maps");
        var itemIds = RequireUniqueIds(items.Select(item => item.Id), "items");
        var shopIds = RequireUniqueIds(shops.Select(item => item.Id), "shops");
        _ = RequireUniqueIds(levelCurves.Select(item => item.Id), "levelCurves");
        _ = RequireUniqueIds(encounterTables.Select(item => item.Id), "encounterTables");
        _ = RequireUniqueIds(campaigns.Select(item => item.Id), "campaigns");
        _ = RequireUniqueIds(stories.Select(item => item.Id), "stories");
        var behaviorIds = RequireUniqueIds(behaviors.Select(item => item.Id), "behaviors");

        foreach (var sprite in sprites)
        {
            RequireOptionalEnum(sprite.Kind, SpriteKinds, $"sprites[{sprite.Id}].kind");
            RequireOptionalEnum(sprite.MimeType, SpriteMimeTypes, $"sprites[{sprite.Id}].mimeType");
            RequireOptionalRange(sprite.FrameWidth, 1, 4096, $"sprites[{sprite.Id}].frameWidth");
            RequireOptionalRange(sprite.FrameHeight, 1, 4096, $"sprites[{sprite.Id}].frameHeight");
            RequireSpriteFrames(sprite.Frames, $"sprites[{sprite.Id}].frames");
            RequireSpriteAnimations(sprite.Animations, sprite.Frames.Count, $"sprites[{sprite.Id}].animations");
            RequireTags(sprite.Tags, $"sprites[{sprite.Id}].tags");
            RequireSafeRelativePath(sprite.Path, $"sprites[{sprite.Id}].path");
        }

        foreach (var sound in sounds)
        {
            RequireOptionalEnum(sound.Kind, SoundKinds, $"sounds[{sound.Id}].kind");
            RequireOptionalEnum(sound.MimeType, SoundMimeTypes, $"sounds[{sound.Id}].mimeType");
            RequireRange(sound.Volume, 0, 1, $"sounds[{sound.Id}].volume");
            RequireRange(sound.StartMs, 0, 600000, $"sounds[{sound.Id}].startMs");
            RequireOptionalRange(sound.EndMs, 1, 600000, $"sounds[{sound.Id}].endMs");
            if (sound.EndMs > 0 && sound.EndMs < sound.StartMs)
            {
                throw new InvalidDataException(
                    $"Value at sounds[{sound.Id}].endMs must be greater than or equal to startMs.");
            }

            RequireTags(sound.Tags, $"sounds[{sound.Id}].tags");
            RequireSafeRelativePath(sound.Path, $"sounds[{sound.Id}].path");
        }

        foreach (var character in characters)
        {
            RequireOptionalEnum(character.Role, CharacterRoles, $"characters[{character.Id}].role");
            RequireStatBlock(character.Stats, $"characters[{character.Id}].stats");
            RequireRange(character.AttackCount, 1, 32, $"characters[{character.Id}].attackCount");
            RequireTags(character.Tags, $"characters[{character.Id}].tags");
            RequireRefs(character.CardRefs, cardIds, $"characters[{character.Id}].cardRefs", "card");
            RequireRefs(character.ActionRefs, actionIds, $"characters[{character.Id}].actionRefs", "action");
            RequireOptionalRef(character.BehaviorRef, behaviorIds, $"characters[{character.Id}].behaviorRef", "behavior");
            RequireMapRefs(character.SpriteRefs, spriteIds, $"characters[{character.Id}].spriteRefs", "sprite");
            RequireMapRefs(character.SoundRefs, soundIds, $"characters[{character.Id}].soundRefs", "sound");
        }

        foreach (var card in cards)
        {
            RequireRange(card.Rank, 0, 99, $"cards[{card.Id}].rank");
            RequireOptionalId(card.Suit, $"cards[{card.Id}].suit");
            RequireRange(card.BattlePower, 0, 999999999, $"cards[{card.Id}].battlePower");
            RequireRange(card.KiCost, 0, 999999, $"cards[{card.Id}].kiCost");
            RequireTags(card.Tags, $"cards[{card.Id}].tags");
            RequireRefs(card.ActionRefs, actionIds, $"cards[{card.Id}].actionRefs", "action");
            RequireRefs(card.EffectRefs, effectIds, $"cards[{card.Id}].effectRefs", "effect");
            RequireOptionalRef(card.SpriteRef, spriteIds, $"cards[{card.Id}].spriteRef", "sprite");
            RequireOptionalRef(card.SoundRef, soundIds, $"cards[{card.Id}].soundRef", "sound");
        }

        foreach (var action in actions)
        {
            RequireEnum(action.Type, ActionTypes, $"actions[{action.Id}].type");
            RequireEnum(action.Target, Targets, $"actions[{action.Id}].target");
            RequireRange(action.KiCost, 0, 999999, $"actions[{action.Id}].kiCost");
            RequireRange(action.Priority, -999, 999, $"actions[{action.Id}].priority");
            RequireByteValue(action.SelectorMetadata, $"actions[{action.Id}].selectorMetadata");
            RequireByteValue(action.DamageScale, $"actions[{action.Id}].damageScale");
            RequireTags(action.Tags, $"actions[{action.Id}].tags");
            RequireRefs(action.EffectRefs, effectIds, $"actions[{action.Id}].effectRefs", "effect");
            RequireMapRefs(action.SpriteRefs, spriteIds, $"actions[{action.Id}].spriteRefs", "sprite");
            RequireMapRefs(action.SoundRefs, soundIds, $"actions[{action.Id}].soundRefs", "sound");
        }

        foreach (var effect in effects)
        {
            RequireEnum(effect.Kind, EffectKinds, $"effects[{effect.Id}].kind");
            RequireRange(effect.Chance, 0, 1, $"effects[{effect.Id}].chance");
            RequireRange(effect.DurationTurns, 0, 99, $"effects[{effect.Id}].durationTurns");
            RequireOptionalEnum(effect.Stacking, EffectStackingModes, $"effects[{effect.Id}].stacking");
            RequireTags(effect.Tags, $"effects[{effect.Id}].tags");

            var operations = RequireList(effect.Operations, $"effects[{effect.Id}].operations");
            for (var index = 0; index < operations.Count; index++)
            {
                var operation = operations[index];
                var path = $"effects[{effect.Id}].operations[{index}]";

                RequireEnum(operation.Op, EffectOperations, $"{path}.op");
                RequireOptionalEnum(operation.Target, Targets, $"{path}.target");
                RequireOptionalEnum(operation.Stat, Stats, $"{path}.stat");
                RequireRange(operation.Amount, -999999, 999999, $"{path}.amount");
                RequireRange(operation.BitMask, 0, 255, $"{path}.bitMask");
                RequireRange(operation.BonusAmount, 0, 127, $"{path}.bonusAmount");
                RequireRange(operation.RandomMask, 0, 255, $"{path}.randomMask");
                RequireRange(operation.RandomEquals, 0, 255, $"{path}.randomEquals");
                RequireRange(operation.Percent, -1000, 1000, $"{path}.percent");
                RequireRange(operation.DurationTurns, 0, 99, $"{path}.durationTurns");
                RequireRange(operation.DurationMs, 0, 600000, $"{path}.durationMs");
                RequireRange(operation.Chance, 0, 1, $"{path}.chance");
                RequireOperationFields(operation, path);
                RequireOptionalRef(operation.EffectRef, effectIds, $"{path}.effectRef", "effect");
                RequireOptionalRef(operation.SpriteRef, spriteIds, $"{path}.spriteRef", "sprite");
                RequireOptionalRef(operation.SoundRef, soundIds, $"{path}.soundRef", "sound");
            }
        }

        foreach (var item in items)
        {
            RequireOptionalText(item.Name, $"items[{item.Id}].name", maxLength: 80);
            RequireOptionalEnum(item.Kind, ItemKinds, $"items[{item.Id}].kind");
            RequireRange(item.Price, 0, 999999, $"items[{item.Id}].price");
            RequireRange(item.SellPrice, 0, 999999, $"items[{item.Id}].sellPrice");
            RequireRange(item.MaxStack, 1, 9999, $"items[{item.Id}].maxStack");
            RequireOptionalRef(item.SpriteRef, spriteIds, $"items[{item.Id}].spriteRef", "sprite");
            RequireOptionalRef(item.SoundRef, soundIds, $"items[{item.Id}].soundRef", "sound");
            RequireRefs(item.EffectRefs, effectIds, $"items[{item.Id}].effectRefs", "effect");
            RequireOptionalEnum(item.EquipSlot, EquipSlots, $"items[{item.Id}].equipSlot");
            RequireStatBlock(item.StatModifiers, $"items[{item.Id}].statModifiers");
            RequireTags(item.Tags, $"items[{item.Id}].tags");
        }

        foreach (var shop in shops)
        {
            RequireOptionalText(shop.Name, $"shops[{shop.Id}].name", maxLength: 80);
            RequireOptionalText(shop.CurrencyName, $"shops[{shop.Id}].currencyName", maxLength: 40);
            RequireTags(shop.Tags, $"shops[{shop.Id}].tags");

            var entries = RequireList(shop.Entries, $"shops[{shop.Id}].entries");
            for (var index = 0; index < entries.Count; index++)
            {
                var entry = entries[index];
                var path = $"shops[{shop.Id}].entries[{index}]";
                RequireRef(entry.ItemRef, itemIds, $"{path}.itemRef", "item");
                RequireRange(entry.Price, 0, 999999, $"{path}.price");
                RequireRange(entry.Stock, 0, 999999, $"{path}.stock");
                RequireOptionalId(entry.RequirementFlag, $"{path}.requirementFlag");
                RequireTags(entry.Tags, $"{path}.tags");
            }
        }

        foreach (var levelCurve in levelCurves)
        {
            RequireOptionalRef(levelCurve.CharacterRef, characterIds, $"levelCurves[{levelCurve.Id}].characterRef", "character");
            RequireTags(levelCurve.Tags, $"levelCurves[{levelCurve.Id}].tags");

            var levels = RequireList(levelCurve.Levels, $"levelCurves[{levelCurve.Id}].levels");
            if (levels.Count == 0)
            {
                throw new InvalidDataException($"At least one level is required at levelCurves[{levelCurve.Id}].levels.");
            }

            var seenLevels = new HashSet<int>();
            for (var index = 0; index < levels.Count; index++)
            {
                var level = levels[index];
                var path = $"levelCurves[{levelCurve.Id}].levels[{index}]";
                RequireRange(level.Level, 1, 999, $"{path}.level");
                RequireRange(level.Experience, 0, 999999999, $"{path}.experience");
                RequireRange(level.BattlePower, 0, 999999999, $"{path}.battlePower");
                RequireRange(level.Rage, 0, 255, $"{path}.rage");
                if (!seenLevels.Add(level.Level))
                {
                    throw new InvalidDataException($"Duplicate level {level.Level} at levelCurves[{levelCurve.Id}].levels.");
                }

                RequireStatBlock(level.Stats, $"{path}.stats");
                RequireRefs(level.ActionRefs, actionIds, $"{path}.actionRefs", "action");
                RequireRefs(level.CardRefs, cardIds, $"{path}.cardRefs", "card");
            }
        }

        foreach (var encounterTable in encounterTables)
        {
            RequireOptionalText(encounterTable.Name, $"encounterTables[{encounterTable.Id}].name", maxLength: 80);
            RequireTags(encounterTable.Tags, $"encounterTables[{encounterTable.Id}].tags");

            var entries = RequireList(encounterTable.Entries, $"encounterTables[{encounterTable.Id}].entries");
            if (entries.Count == 0)
            {
                throw new InvalidDataException($"At least one entry is required at encounterTables[{encounterTable.Id}].entries.");
            }

            for (var index = 0; index < entries.Count; index++)
            {
                var entry = entries[index];
                var path = $"encounterTables[{encounterTable.Id}].entries[{index}]";
                RequireRef(entry.EncounterRef, encounterIds, $"{path}.encounterRef", "encounter");
                RequireRange(entry.Weight, 1, 999999, $"{path}.weight");
                RequireOptionalId(entry.RequirementFlag, $"{path}.requirementFlag");
                RequireRange(entry.MinLevel, 0, 999, $"{path}.minLevel");
                RequireRange(entry.MaxLevel, 0, 999, $"{path}.maxLevel");
                if (entry.MaxLevel > 0 && entry.MaxLevel < entry.MinLevel)
                {
                    throw new InvalidDataException($"Value at {path}.maxLevel must be greater than or equal to minLevel.");
                }

                RequireTags(entry.Tags, $"{path}.tags");
            }
        }

        foreach (var encounter in encounters)
        {
            RequireOptionalText(encounter.Name, $"encounters[{encounter.Id}].name", maxLength: 80);
            RequireNonEmptyRefs(encounter.PlayerRefs, characterIds, $"encounters[{encounter.Id}].playerRefs", "character");
            RequireNonEmptyRefs(encounter.OpponentRefs, characterIds, $"encounters[{encounter.Id}].opponentRefs", "character");
            RequireEncounterRewards(encounter.Rewards, characterIds, $"encounters[{encounter.Id}].rewards");
            RequireTags(encounter.Tags, $"encounters[{encounter.Id}].tags");
        }

        var mapNodeIdsByMapId = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var map in maps)
        {
            RequireOptionalText(map.Name, $"maps[{map.Id}].name", maxLength: 80);
            RequireTags(map.Tags, $"maps[{map.Id}].tags");
            RequireOptionalRef(map.BackgroundSpriteRef, spriteIds, $"maps[{map.Id}].backgroundSpriteRef", "sprite");
            RequireOptionalRef(map.MusicSoundRef, soundIds, $"maps[{map.Id}].musicSoundRef", "sound");

            var nodes = RequireList(map.Nodes, $"maps[{map.Id}].nodes");
            var routes = RequireList(map.Routes, $"maps[{map.Id}].routes");
            var nodeIds = RequireUniqueIds(nodes.Select(node => node.Id), $"maps[{map.Id}].nodes");
            mapNodeIdsByMapId[map.Id] = nodeIds;
            RequireOptionalRef(map.StartNodeRef, nodeIds, $"maps[{map.Id}].startNodeRef", "map node");

            foreach (var node in nodes)
            {
                RequireOptionalText(node.Name, $"maps[{map.Id}].nodes[{node.Id}].name", maxLength: 80);
                RequireOptionalEnum(node.Kind, MapNodeKinds, $"maps[{map.Id}].nodes[{node.Id}].kind");
                RequireRange(node.X, -999999, 999999, $"maps[{map.Id}].nodes[{node.Id}].x");
                RequireRange(node.Y, -999999, 999999, $"maps[{map.Id}].nodes[{node.Id}].y");
                RequireOptionalRef(node.EncounterRef, encounterIds, $"maps[{map.Id}].nodes[{node.Id}].encounterRef", "encounter");
                RequireOptionalId(node.SetFlagOnEncounterComplete, $"maps[{map.Id}].nodes[{node.Id}].setFlagOnEncounterComplete");
                RequireOptionalRef(node.SpriteRef, spriteIds, $"maps[{map.Id}].nodes[{node.Id}].spriteRef", "sprite");
                RequireTags(node.Tags, $"maps[{map.Id}].nodes[{node.Id}].tags");
            }

            for (var index = 0; index < routes.Count; index++)
            {
                var route = routes[index];
                var path = $"maps[{map.Id}].routes[{index}]";
                RequireRef(route.FromNodeRef, nodeIds, $"{path}.fromNodeRef", "map node");
                RequireRef(route.ToNodeRef, nodeIds, $"{path}.toNodeRef", "map node");
                RequireOptionalText(route.Label, $"{path}.label", maxLength: 80);
                RequireOptionalId(route.RequirementFlag, $"{path}.requirementFlag");
                RequireOptionalId(route.SetFlag, $"{path}.setFlag");
                RequireTags(route.Tags, $"{path}.tags");
            }
        }

        foreach (var behavior in behaviors)
        {
            RequireTags(behavior.Tags, $"behaviors[{behavior.Id}].tags");
            var rules = RequireList(behavior.Rules, $"behaviors[{behavior.Id}].rules");
            if (rules.Count == 0)
            {
                throw new InvalidDataException($"At least one rule is required at behaviors[{behavior.Id}].rules.");
            }

            for (var index = 0; index < rules.Count; index++)
            {
                var rule = rules[index];
                var path = $"behaviors[{behavior.Id}].rules[{index}]";
                RequireEnum(rule.Condition, BehaviorConditions, $"{path}.condition");
                RequireEnum(rule.Action, BehaviorActions, $"{path}.action");
                RequireOptionalEnum(rule.TargetSelector, BehaviorTargetSelectors, $"{path}.targetSelector");
                RequireRange(rule.Threshold, 0, 100, $"{path}.threshold");
                RequireRange(rule.Amount, 0, 999999, $"{path}.amount");

                var conditionLower = rule.Condition.ToLowerInvariant();
                if (conditionLower is "flagset" or "flagclear")
                {
                    RequireText(rule.FlagId, $"{path}.flagId");
                    RequireOptionalId(rule.FlagId, $"{path}.flagId");
                }

                var actionLower = rule.Action.ToLowerInvariant();
                if (actionLower == "useaction")
                {
                    RequireRef(rule.ActionRef, actionIds, $"{path}.actionRef", "action");
                }
                else if (actionLower == "prefertag")
                {
                    RequireText(rule.Tag, $"{path}.tag");
                    RequireOptionalId(rule.Tag, $"{path}.tag");
                }
            }
        }

        foreach (var campaign in campaigns)
        {
            RequireOptionalText(campaign.Name, $"campaigns[{campaign.Id}].name", maxLength: 80);
            RequireTags(campaign.Tags, $"campaigns[{campaign.Id}].tags");
            var scripts = RequireList(campaign.Scripts, $"campaigns[{campaign.Id}].scripts");
            var scriptIds = RequireUniqueIds(scripts.Select(script => script.Id), $"campaigns[{campaign.Id}].scripts");
            RequireRef(campaign.StartScriptRef, scriptIds, $"campaigns[{campaign.Id}].startScriptRef", "campaign script");

            foreach (var script in scripts)
            {
                var steps = RequireList(script.Steps, $"campaigns[{campaign.Id}].scripts[{script.Id}].steps");
                for (var index = 0; index < steps.Count; index++)
                {
                    var step = steps[index];
                    var path = $"campaigns[{campaign.Id}].scripts[{script.Id}].steps[{index}]";
                    RequireOptionalId(step.Id, $"{path}.id");
                    RequireEnum(step.Kind, CampaignStepKinds, $"{path}.kind");
                    RequireOptionalRef(step.SpeakerRef, characterIds, $"{path}.speakerRef", "character");
                    RequireOptionalText(step.Text, $"{path}.text", maxLength: 2000);
                    RequireOptionalId(step.RequirementFlag, $"{path}.requirementFlag");
                    RequireOptionalId(step.SetFlag, $"{path}.setFlag");
                    RequireOptionalId(step.ClearFlag, $"{path}.clearFlag");
                    RequireOptionalRef(step.ScriptRef, scriptIds, $"{path}.scriptRef", "campaign script");
                    RequireOptionalRef(step.EncounterRef, encounterIds, $"{path}.encounterRef", "encounter");
                    RequireOptionalRef(step.ShopRef, shopIds, $"{path}.shopRef", "shop");
                    RequireOptionalRef(step.MapRef, mapIds, $"{path}.mapRef", "map");
                    RequireCampaignNodeRef(step, mapNodeIdsByMapId, path);
                    RequireOptionalRef(step.ItemRef, itemIds, $"{path}.itemRef", "item");
                    RequireRange(step.Quantity, 0, 999999, $"{path}.quantity");
                    RequireRange(step.Currency, 0, 999999, $"{path}.currency");
                    RequireTags(step.Tags, $"{path}.tags");
                    var choices = RequireList(step.Choices, $"{path}.choices");
                    RequireCampaignStepFields(step, choices.Count, path);
                    ValidateCampaignChoices(choices, scriptIds, $"{path}.choices");
                }
            }
        }

        foreach (var story in stories)
        {
            RequireOptionalText(story.Name, $"stories[{story.Id}].name", maxLength: 80);
            RequireTags(story.Tags, $"stories[{story.Id}].tags");
            var scripts = RequireList(story.Scripts, $"stories[{story.Id}].scripts");
            var scriptIds = RequireUniqueIds(scripts.Select(script => script.Id), $"stories[{story.Id}].scripts");
            RequireRef(story.StartScriptRef, scriptIds, $"stories[{story.Id}].startScriptRef", "story script");

            foreach (var script in scripts)
            {
                var instructions = RequireList(script.Instructions, $"stories[{story.Id}].scripts[{script.Id}].instructions");
                var labels = new HashSet<string>(StringComparer.Ordinal);
                for (var index = 0; index < instructions.Count; index++)
                {
                    var instruction = instructions[index];
                    if (string.Equals(instruction.Op, "label", StringComparison.OrdinalIgnoreCase))
                    {
                        var labelPath = $"stories[{story.Id}].scripts[{script.Id}].instructions[{index}].label";
                        RequireText(instruction.Label, labelPath);
                        if (!labels.Add(instruction.Label))
                        {
                            throw new InvalidDataException($"Duplicate story label '{instruction.Label}' at {labelPath}.");
                        }
                    }
                }

                for (var index = 0; index < instructions.Count; index++)
                {
                    var instruction = instructions[index];
                    var path = $"stories[{story.Id}].scripts[{script.Id}].instructions[{index}]";
                    RequireEnum(instruction.Op, StoryInstructionOps, $"{path}.op");
                    RequireOptionalRef(instruction.SpeakerRef, characterIds, $"{path}.speakerRef", "character");
                    RequireOptionalText(instruction.Text, $"{path}.text", maxLength: 2000);
                    RequireOptionalId(instruction.FlagId, $"{path}.flagId");
                    RequireOptionalId(instruction.Label, $"{path}.label");
                    RequireOptionalRef(instruction.ScriptRef, scriptIds, $"{path}.scriptRef", "story script");
                    RequireRange(instruction.WaitMs, 0, 600000, $"{path}.waitMs");
                    RequireTags(instruction.Tags, $"{path}.tags");

                    switch (instruction.Op.ToLowerInvariant())
                    {
                        case "say":
                            RequireText(instruction.Text, $"{path}.text");
                            break;
                        case "setflag":
                        case "clearflag":
                        case "branchifflag":
                        case "branchifnotflag":
                            RequireText(instruction.FlagId, $"{path}.flagId");
                            break;
                        case "jumpscript":
                            RequireRef(instruction.ScriptRef, scriptIds, $"{path}.scriptRef", "story script");
                            break;
                    }

                    if (string.Equals(instruction.Op, "goto", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(instruction.Op, "branchIfFlag", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(instruction.Op, "branchIfNotFlag", StringComparison.OrdinalIgnoreCase))
                    {
                        RequireText(instruction.Label, $"{path}.label");
                        if (!labels.Contains(instruction.Label))
                        {
                            throw new InvalidDataException($"Story instruction at {path}.label references unknown label '{instruction.Label}'.");
                        }
                    }
                }
            }
        }
    }

    private static HashSet<string> CreateSet(params string[] values)
    {
        return new HashSet<string>(values, StringComparer.Ordinal);
    }

    private static List<T> RequireList<T>(List<T>? values, string path)
    {
        return values ?? throw new InvalidDataException($"Missing required array at {path}.");
    }

    private static void ValidateMetadata(ContentPackMetadata metadata)
    {
        if (metadata.SchemaVersion != "1.0.0")
        {
            throw new InvalidDataException("Value at metadata.schemaVersion must be '1.0.0'.");
        }

        RequireText(metadata.Name, "metadata.name");
        RequireText(metadata.Version, "metadata.version");
        RequireText(metadata.License, "metadata.license");
        if (!VersionPattern.IsMatch(metadata.Version))
        {
            throw new InvalidDataException($"Invalid semantic version '{metadata.Version}' at metadata.version.");
        }

        RequireMaxLength(metadata.Name, 80, "metadata.name");
        RequireMaxLength(metadata.Version, 80, "metadata.version");
        RequireMaxLength(metadata.License, 80, "metadata.license");
        RequireOptionalUri(metadata.Homepage, "metadata.homepage");
        RequireMaxLength(metadata.Description, 500, "metadata.description");
        RequireUniqueTextItems(metadata.Authors, "metadata.authors", maxLength: 80);
        RequireDependencies(metadata.Dependencies, metadata.PackId);
    }

    private static void RequireDependencies(
        IEnumerable<ContentPackDependencyDefinition>? dependencies,
        string owningPackId)
    {
        if (dependencies is null)
        {
            return;
        }

        var index = 0;
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var dependency in dependencies)
        {
            if (dependency is null)
            {
                throw new InvalidDataException($"Missing required object at metadata.dependencies[{index}].");
            }

            var path = $"metadata.dependencies[{index}]";
            RequireId(dependency.PackId, $"{path}.packId");
            RequireText(dependency.Version, $"{path}.version");
            RequireMaxLength(dependency.Version, 80, $"{path}.version");
            if (!DependencyVersionPattern.IsMatch(dependency.Version))
            {
                throw new InvalidDataException(
                    $"Invalid dependency version '{dependency.Version}' at {path}.version.");
            }

            if (string.Equals(dependency.PackId, owningPackId, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException($"Pack cannot depend on itself at {path}.packId.");
            }

            if (!seen.Add(dependency.PackId))
            {
                throw new InvalidDataException($"Duplicate dependency pack id '{dependency.PackId}' at metadata.dependencies.");
            }

            index++;
        }
    }

    private static void RequireId(string id, string path)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            throw new InvalidDataException($"Missing required id at {path}.");
        }

        if (!IsValidId(id))
        {
            throw new InvalidDataException($"Invalid id '{id}' at {path}. Ids must be 3-96 lowercase letters, digits, '.', '_' or '-', and start with a letter or digit.");
        }
    }

    private static HashSet<string> RequireUniqueIds(IEnumerable<string> ids, string path)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var index = 0;
        foreach (var id in ids)
        {
            RequireId(id, $"{path}[{index}].id");
            if (!seen.Add(id))
            {
                throw new InvalidDataException($"Duplicate id '{id}' in {path}.");
            }

            index++;
        }

        return seen;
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

    private static void RequireRefs(
        IEnumerable<string>? refs,
        HashSet<string> validIds,
        string path,
        string targetKind)
    {
        if (refs is null)
        {
            return;
        }

        var index = 0;
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var id in refs)
        {
            RequireRef(id, validIds, $"{path}[{index}]", targetKind);
            if (!seen.Add(id))
            {
                throw new InvalidDataException($"Duplicate {targetKind} id '{id}' at {path}.");
            }

            index++;
        }
    }

    private static void RequireNonEmptyRefs(
        IEnumerable<string>? refs,
        HashSet<string> validIds,
        string path,
        string targetKind)
    {
        if (refs is null || !refs.Any())
        {
            throw new InvalidDataException($"At least one {targetKind} id is required at {path}.");
        }

        RequireRefs(refs, validIds, path, targetKind);
    }

    private static void RequireMapRefs(
        Dictionary<string, string>? refs,
        HashSet<string> validIds,
        string path,
        string targetKind)
    {
        if (refs is null)
        {
            return;
        }

        foreach (var (slot, id) in refs)
        {
            RequireId(slot, $"{path}.{slot}");
            RequireRef(id, validIds, $"{path}[{slot}]", targetKind);
        }
    }

    private static void RequireOptionalId(string id, string path)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return;
        }

        RequireId(id, path);
    }

    private static void RequireOptionalRef(string id, HashSet<string> validIds, string path, string targetKind)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return;
        }

        RequireRef(id, validIds, path, targetKind);
    }

    private static void RequireRef(string id, HashSet<string> validIds, string path, string targetKind)
    {
        RequireId(id, path);
        if (!validIds.Contains(id))
        {
            throw new InvalidDataException($"Unknown {targetKind} id '{id}' at {path}.");
        }
    }

    private static void RequireTags(IEnumerable<string>? tags, string path)
    {
        if (tags is null)
        {
            return;
        }

        var index = 0;
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var tag in tags)
        {
            RequireId(tag, $"{path}[{index}]");
            if (!seen.Add(tag))
            {
                throw new InvalidDataException($"Duplicate tag id '{tag}' at {path}.");
            }

            index++;
        }
    }

    private static void RequireStatBlock(StatBlock? stats, string path)
    {
        if (stats is null)
        {
            throw new InvalidDataException($"Missing required object at {path}.");
        }

        RequireRange(stats.Hp, 0, 999999, $"{path}.hp");
        RequireRange(stats.Ki, 0, 999999, $"{path}.ki");
        RequireRange(stats.Attack, 0, 999999, $"{path}.attack");
        RequireRange(stats.Defense, 0, 999999, $"{path}.defense");
        RequireRange(stats.Speed, 0, 999999, $"{path}.speed");
    }

    private static void RequireSpriteFrames(List<SpriteFrameRect>? frames, string path)
    {
        var frameList = RequireList(frames, path);
        for (var index = 0; index < frameList.Count; index++)
        {
            var frame = frameList[index];
            var framePath = $"{path}[{index}]";
            RequireRange(frame.X, 0, 16384, $"{framePath}.x");
            RequireRange(frame.Y, 0, 16384, $"{framePath}.y");
            RequireRange(frame.Width, 1, 4096, $"{framePath}.width");
            RequireRange(frame.Height, 1, 4096, $"{framePath}.height");
            RequireRange(frame.PivotX, -4096, 4096, $"{framePath}.pivotX");
            RequireRange(frame.PivotY, -4096, 4096, $"{framePath}.pivotY");
        }
    }

    private static void RequireSpriteAnimations(
        List<SpriteAnimation>? animations,
        int frameCount,
        string path)
    {
        var animationList = RequireList(animations, path);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var index = 0; index < animationList.Count; index++)
        {
            var animation = animationList[index];
            var animationPath = $"{path}[{index}]";
            RequireId(animation.Id, $"{animationPath}.id");
            if (!seen.Add(animation.Id))
            {
                throw new InvalidDataException($"Duplicate animation id '{animation.Id}' at {path}.");
            }

            var frameIndexes = RequireList(animation.FrameIndexes, $"{animationPath}.frameIndexes");
            if (frameIndexes.Count == 0)
            {
                throw new InvalidDataException($"At least one frame index is required at {animationPath}.frameIndexes.");
            }

            for (var frameIndex = 0; frameIndex < frameIndexes.Count; frameIndex++)
            {
                var value = frameIndexes[frameIndex];
                if (value < 0 || value >= frameCount)
                {
                    throw new InvalidDataException(
                        $"Frame index {value} at {animationPath}.frameIndexes[{frameIndex}] is outside the sprite frame list.");
                }
            }

            if (animation.Fps <= 0 || double.IsNaN(animation.Fps) || double.IsInfinity(animation.Fps) || animation.Fps > 240)
            {
                throw new InvalidDataException($"Value at {animationPath}.fps must be greater than 0 and at most 240.");
            }
        }
    }

    private static void RequireOperationFields(EffectOperation operation, string path)
    {
        switch (operation.Op)
        {
            case "modifyStat":
            case "setStatHalfPlusQuarter":
                RequireEnum(operation.Stat, Stats, $"{path}.stat");
                break;
            case "applyStatus":
            case "clearStatus":
                RequireId(operation.StatusId, $"{path}.statusId");
                break;
            case "applyStatusCounter":
            case "applySharedStatusCounter":
                RequireId(operation.StatusId, $"{path}.statusId");
                RequireRange(operation.BitMask, 1, 255, $"{path}.bitMask");
                if (operation.Op == "applyStatusCounter")
                {
                    RequireRange(operation.Amount, 0, 127, $"{path}.amount");
                    if (operation.BonusAmount > 0 && operation.RandomMask == 0)
                    {
                        throw new InvalidDataException($"{path}.randomMask is required when bonusAmount is nonzero.");
                    }

                    if ((operation.RandomEquals & ~operation.RandomMask) != 0)
                    {
                        throw new InvalidDataException($"{path}.randomEquals must not contain bits outside randomMask.");
                    }
                }

                break;
            case "setFlag":
            case "clearFlag":
                RequireId(operation.FlagId, $"{path}.flagId");
                break;
            case "setGlobalFlagIfActiveCardEquals":
                RequireId(operation.FlagId, $"{path}.flagId");
                RequireRange(operation.CardId, 0, 255, $"{path}.cardId");
                break;
            case "setGlobalCounterIfActiveCardEquals":
                RequireId(operation.FlagId, $"{path}.flagId");
                RequireRange(operation.CardId, 0, 255, $"{path}.cardId");
                break;
            case "setGlobalFlag":
            case "clearGlobalFlag":
            case "setGlobalCounter":
            case "incrementGlobalCounter":
            case "clearGlobalCounter":
                RequireId(operation.FlagId, $"{path}.flagId");
                break;
            case "spawnSprite":
                RequireText(operation.SpriteRef, $"{path}.spriteRef");
                break;
            case "playSound":
                RequireText(operation.SoundRef, $"{path}.soundRef");
                break;
            case "runEffect":
                RequireText(operation.EffectRef, $"{path}.effectRef");
                break;
        }

        RequireOptionalId(operation.StatusId, $"{path}.statusId");
        RequireOptionalId(operation.FlagId, $"{path}.flagId");
    }

    private static void RequireCampaignNodeRef(
        CampaignStepDefinition step,
        IReadOnlyDictionary<string, HashSet<string>> mapNodeIdsByMapId,
        string path)
    {
        if (string.IsNullOrWhiteSpace(step.NodeRef))
        {
            return;
        }

        RequireId(step.NodeRef, $"{path}.nodeRef");
        if (string.IsNullOrWhiteSpace(step.MapRef))
        {
            return;
        }

        if (!mapNodeIdsByMapId.TryGetValue(step.MapRef, out var nodeIds) ||
            !nodeIds.Contains(step.NodeRef))
        {
            throw new InvalidDataException($"Unknown map node id '{step.NodeRef}' at {path}.nodeRef.");
        }
    }

    private static void RequireCampaignStepFields(CampaignStepDefinition step, int choiceCount, string path)
    {
        switch (step.Kind)
        {
            case "grantItem":
                RequireText(step.ItemRef, $"{path}.itemRef");
                if (step.Quantity <= 0)
                {
                    throw new InvalidDataException($"Value at {path}.quantity must be greater than 0 for grantItem.");
                }

                break;
            case "grantCurrency":
                if (step.Currency <= 0)
                {
                    throw new InvalidDataException($"Value at {path}.currency must be greater than 0 for grantCurrency.");
                }

                break;
            case "startEncounter":
                RequireText(step.EncounterRef, $"{path}.encounterRef");
                break;
            case "openShop":
                RequireText(step.ShopRef, $"{path}.shopRef");
                break;
            case "moveMap":
                RequireText(step.MapRef, $"{path}.mapRef");
                RequireText(step.NodeRef, $"{path}.nodeRef");
                break;
            case "choice":
                if (choiceCount == 0)
                {
                    throw new InvalidDataException($"At least one choice is required at {path}.choices.");
                }

                break;
            case "jump":
                RequireText(step.ScriptRef, $"{path}.scriptRef");
                break;
        }
    }

    private static void ValidateCampaignChoices(
        IEnumerable<CampaignChoiceDefinition>? choices,
        HashSet<string> scriptIds,
        string path)
    {
        var choiceList = choices?.ToArray() ?? throw new InvalidDataException($"Missing required array at {path}.");
        for (var index = 0; index < choiceList.Length; index++)
        {
            var choice = choiceList[index];
            var choicePath = $"{path}[{index}]";
            RequireText(choice.Label, $"{choicePath}.label");
            RequireMaxLength(choice.Label, 120, $"{choicePath}.label");
            RequireRef(choice.ScriptRef, scriptIds, $"{choicePath}.scriptRef", "campaign script");
            RequireOptionalId(choice.RequirementFlag, $"{choicePath}.requirementFlag");
            RequireOptionalId(choice.SetFlag, $"{choicePath}.setFlag");
            RequireTags(choice.Tags, $"{choicePath}.tags");
        }
    }

    private static void RequireEncounterRewards(
        EncounterRewardsDefinition? rewards,
        HashSet<string> characterIds,
        string path)
    {
        if (rewards is null)
        {
            throw new InvalidDataException($"Missing required object at {path}.");
        }

        RequireRange(rewards.Experience, 0, 999999, $"{path}.experience");
        RequireRange(rewards.Currency, 0, 999999, $"{path}.currency");
        RequireIdList(rewards.FlagRefs, $"{path}.flagRefs");

        var statBonuses = RequireList(rewards.StatBonuses, $"{path}.statBonuses");
        for (var index = 0; index < statBonuses.Count; index++)
        {
            var bonus = statBonuses[index];
            var bonusPath = $"{path}.statBonuses[{index}]";
            RequireRef(bonus.CharacterRef, characterIds, $"{bonusPath}.characterRef", "character");
            RequireStatBlock(bonus.Stats, $"{bonusPath}.stats");
        }

        var characterExperience = RequireList(rewards.CharacterExperience, $"{path}.characterExperience");
        for (var index = 0; index < characterExperience.Count; index++)
        {
            var grant = characterExperience[index];
            var grantPath = $"{path}.characterExperience[{index}]";
            RequireRef(grant.CharacterRef, characterIds, $"{grantPath}.characterRef", "character");
            RequireRange(grant.Amount, 0, 999999, $"{grantPath}.amount");
        }
    }

    private static void RequireIdList(IEnumerable<string>? ids, string path)
    {
        if (ids is null)
        {
            return;
        }

        var index = 0;
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var id in ids)
        {
            RequireId(id, $"{path}[{index}]");
            if (!seen.Add(id))
            {
                throw new InvalidDataException($"Duplicate id '{id}' at {path}.");
            }

            index++;
        }
    }

    private static void RequireEnum(string value, HashSet<string> allowed, string path)
    {
        RequireText(value, path);
        if (!allowed.Contains(value))
        {
            throw new InvalidDataException($"Invalid value '{value}' at {path}.");
        }
    }

    private static void RequireOptionalEnum(string value, HashSet<string> allowed, string path)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return;
        }

        if (!allowed.Contains(value))
        {
            throw new InvalidDataException($"Invalid value '{value}' at {path}.");
        }
    }

    private static void RequireText(string value, string path)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidDataException($"Missing required value at {path}.");
        }
    }

    private static void RequireOptionalText(string value, string path, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return;
        }

        RequireMaxLength(value, maxLength, path);
    }

    private static void RequireOptionalUri(string value, string path)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return;
        }

        RequireMaxLength(value, 200, path);
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            throw new InvalidDataException($"Value at {path} must be an absolute http or https URI.");
        }
    }

    private static void RequireMaxLength(string value, int maxLength, string path)
    {
        if (value.Length > maxLength)
        {
            throw new InvalidDataException($"Value at {path} must be at most {maxLength} characters.");
        }
    }

    private static void RequireUniqueTextItems(IEnumerable<string>? values, string path, int maxLength)
    {
        if (values is null)
        {
            return;
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        var index = 0;
        foreach (var value in values)
        {
            RequireText(value, $"{path}[{index}]");
            RequireMaxLength(value, maxLength, $"{path}[{index}]");
            if (!seen.Add(value))
            {
                throw new InvalidDataException($"Duplicate value '{value}' at {path}.");
            }

            index++;
        }
    }

    private static void RequireByteValue(int value, string path)
    {
        if (value is < 0 or > 255)
        {
            throw new InvalidDataException($"Value at {path} must be between 0 and 255.");
        }
    }

    private static void RequireRange(int value, int minValue, int maxValue, string path)
    {
        if (value < minValue || value > maxValue)
        {
            throw new InvalidDataException($"Value at {path} must be between {minValue} and {maxValue}.");
        }
    }

    private static void RequireRange(long value, long minValue, long maxValue, string path)
    {
        if (value < minValue || value > maxValue)
        {
            throw new InvalidDataException($"Value at {path} must be between {minValue} and {maxValue}.");
        }
    }

    private static void RequireOptionalRange(int value, int minValue, int maxValue, string path)
    {
        if (value == 0)
        {
            return;
        }

        RequireRange(value, minValue, maxValue, path);
    }

    private static void RequireRange(double value, double minValue, double maxValue, string path)
    {
        if (double.IsNaN(value) || double.IsInfinity(value) || value < minValue || value > maxValue)
        {
            throw new InvalidDataException($"Value at {path} must be between {minValue} and {maxValue}.");
        }
    }

    private static void RequireSafeRelativePath(string path, string field)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            throw new InvalidDataException($"Missing asset path at {field}.");
        }

        if (path.Length > 260)
        {
            throw new InvalidDataException($"Asset path at {field} must be at most 260 characters.");
        }

        if (Uri.TryCreate(path, UriKind.Absolute, out _) ||
            Path.IsPathRooted(path) ||
            path.Split(new[] { '/', '\\' }, StringSplitOptions.RemoveEmptyEntries).Any(part => part == ".."))
        {
            throw new InvalidDataException($"Unsafe asset path '{path}' at {field}.");
        }
    }
}
