namespace DbzLotss.RemakeCore.Content;

public static class ContentPackLinter
{
    public static IReadOnlyList<ContentPackLintWarning> Lint(ContentPack pack)
    {
        ArgumentNullException.ThrowIfNull(pack);
        ContentPackLoader.Validate(pack);

        var warnings = new List<ContentPackLintWarning>();
        var cardsById = pack.Cards.ToDictionary(card => card.Id, StringComparer.OrdinalIgnoreCase);
        var charactersInEncounters = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var usedActions = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var usedEffects = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var usedSprites = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var usedSounds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var usedItems = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var rewardFlagsByEncounter = pack.Encounters.ToDictionary(
            encounter => encounter.Id,
            encounter => (IReadOnlyList<string>)encounter.Rewards.FlagRefs,
            StringComparer.OrdinalIgnoreCase);

        if (pack.Encounters.Count == 0)
        {
            Add(warnings, "PACK001", "encounters", "Pack has no encounters; tools and host games need manual character selection.");
        }

        foreach (var character in pack.Characters)
        {
            AddRefs(usedActions, character.ActionRefs);
            AddRefs(usedSprites, character.SpriteRefs.Values);
            AddRefs(usedSounds, character.SoundRefs.Values);

            if (character.CardRefs.Count == 0 && pack.Cards.Count != 1)
            {
                Add(warnings, "CHAR001", $"characters[{character.Id}].cardRefs", "Character has no default card refs.");
            }

            if (!HasUsableCardAction(character, cardsById, pack.Cards.Count == 1 ? pack.Cards[0] : null))
            {
                Add(warnings, "CHAR002", $"characters[{character.Id}]", "Character has no card with selectable actions.");
            }
        }

        foreach (var card in pack.Cards)
        {
            AddRefs(usedActions, card.ActionRefs);
            AddOptional(usedSprites, card.SpriteRef);
            AddOptional(usedSounds, card.SoundRef);

            if (card.ActionRefs.Count == 0)
            {
                Add(warnings, "CARD001", $"cards[{card.Id}].actionRefs", "Card has no selectable actions.");
            }

            AddRefs(usedEffects, card.EffectRefs);
        }

        foreach (var action in pack.Actions)
        {
            AddRefs(usedEffects, action.EffectRefs);
            AddRefs(usedSprites, action.SpriteRefs.Values);
            AddRefs(usedSounds, action.SoundRefs.Values);

            if (action.EffectRefs.Count == 0)
            {
                Add(warnings, "ACTION001", $"actions[{action.Id}].effectRefs", "Action has no effects.");
            }
        }

        foreach (var effect in pack.Effects)
        {
            if (effect.Operations.Count == 0)
            {
                Add(warnings, "EFFECT001", $"effects[{effect.Id}].operations", "Effect has no operations.");
            }

            foreach (var operation in effect.Operations)
            {
                AddOptional(usedEffects, operation.EffectRef);
                AddOptional(usedSprites, operation.SpriteRef);
                AddOptional(usedSounds, operation.SoundRef);
            }
        }

        foreach (var item in pack.Items)
        {
            AddRefs(usedEffects, item.EffectRefs);
            AddOptional(usedSprites, item.SpriteRef);
            AddOptional(usedSounds, item.SoundRef);
        }

        foreach (var shop in pack.Shops)
        {
            foreach (var entry in shop.Entries)
            {
                AddOptional(usedItems, entry.ItemRef);
            }
        }

        foreach (var campaign in pack.Campaigns)
        {
            foreach (var script in campaign.Scripts)
            {
                foreach (var step in script.Steps)
                {
                    AddOptional(usedItems, step.ItemRef);
                }
            }
        }

        foreach (var encounter in pack.Encounters)
        {
            AddRefs(charactersInEncounters, encounter.PlayerRefs);
            AddRefs(charactersInEncounters, encounter.OpponentRefs);
            WarnEncounterRewards(encounter, warnings);
        }

        foreach (var map in pack.Maps)
        {
            AddOptional(usedSprites, map.BackgroundSpriteRef);
            AddOptional(usedSounds, map.MusicSoundRef);

            if (map.Nodes.Count > 0 && string.IsNullOrWhiteSpace(map.StartNodeRef))
            {
                Add(warnings, "MAP001", $"maps[{map.Id}].startNodeRef", "Map has nodes but no start node.");
            }

            if (map.Nodes.Count == 0)
            {
                Add(warnings, "MAP002", $"maps[{map.Id}].nodes", "Map has no nodes.");
            }

            foreach (var node in map.Nodes)
            {
                AddOptional(usedSprites, node.SpriteRef);
            }

            WarnMapProgression(map, rewardFlagsByEncounter, warnings);
        }

        WarnUnused(pack.Characters.Select(character => character.Id), charactersInEncounters, warnings, "CHAR003", "characters", "Character is not used by any encounter.");
        WarnUnused(pack.Actions.Select(action => action.Id), usedActions, warnings, "ACTION002", "actions", "Action is not referenced by any character or card.");
        WarnUnused(pack.Effects.Select(effect => effect.Id), usedEffects, warnings, "EFFECT002", "effects", "Effect is not referenced by any action, card, or operation.");
        WarnUnused(pack.Sprites.Select(sprite => sprite.Id), usedSprites, warnings, "SPRITE001", "sprites", "Sprite asset is not referenced.");
        WarnUnused(pack.Sounds.Select(sound => sound.Id), usedSounds, warnings, "SOUND001", "sounds", "Sound asset is not referenced.");
        WarnUnused(pack.Items.Select(item => item.Id), usedItems, warnings, "ITEM001", "items", "Item is not sold by any shop or granted by any campaign script.");

        return warnings;
    }

    private static bool HasUsableCardAction(
        CharacterDefinition character,
        IReadOnlyDictionary<string, CardDefinition> cardsById,
        CardDefinition? fallbackCard)
    {
        if (character.CardRefs.Count == 0)
        {
            return fallbackCard is not null && fallbackCard.ActionRefs.Count > 0;
        }

        return character.CardRefs.Any(cardRef =>
            cardsById.TryGetValue(cardRef, out var card) && card.ActionRefs.Count > 0);
    }

    private static void WarnEncounterRewards(EncounterDefinition encounter, List<ContentPackLintWarning> warnings)
    {
        for (var index = 0; index < encounter.Rewards.StatBonuses.Count; index++)
        {
            var bonus = encounter.Rewards.StatBonuses[index];
            if (bonus.Stats.Hp == 0 &&
                bonus.Stats.Ki == 0 &&
                bonus.Stats.Attack == 0 &&
                bonus.Stats.Defense == 0 &&
                bonus.Stats.Speed == 0)
            {
                Add(
                    warnings,
                    "REWARD001",
                    $"encounters[{encounter.Id}].rewards.statBonuses[{index}].stats",
                    "Reward stat bonus does not change any stat.");
            }
        }
    }

    private static void WarnUnused(
        IEnumerable<string> ids,
        HashSet<string> usedIds,
        List<ContentPackLintWarning> warnings,
        string code,
        string collection,
        string message)
    {
        foreach (var id in ids)
        {
            if (!usedIds.Contains(id))
            {
                Add(warnings, code, $"{collection}[{id}]", message);
            }
        }
    }

    private static void WarnMapProgression(
        MapDefinition map,
        IReadOnlyDictionary<string, IReadOnlyList<string>> rewardFlagsByEncounter,
        List<ContentPackLintWarning> warnings)
    {
        if (map.Nodes.Count == 0)
        {
            return;
        }

        var reachableNodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var reachableFlags = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        reachableNodes.Add(ResolveLinterStartNode(map));

        var changed = true;
        while (changed)
        {
            changed = false;

            foreach (var node in map.Nodes)
            {
                if (!reachableNodes.Contains(node.Id))
                {
                    continue;
                }

                if (AddOptionalWithChange(reachableFlags, node.SetFlagOnEncounterComplete))
                {
                    changed = true;
                }

                if (!string.IsNullOrWhiteSpace(node.EncounterRef) &&
                    rewardFlagsByEncounter.TryGetValue(node.EncounterRef, out var rewardFlags))
                {
                    foreach (var flag in rewardFlags)
                    {
                        if (AddOptionalWithChange(reachableFlags, flag))
                        {
                            changed = true;
                        }
                    }
                }
            }

            foreach (var route in map.Routes)
            {
                if (!IsRouteRequirementMet(route, reachableFlags))
                {
                    continue;
                }

                if (reachableNodes.Contains(route.FromNodeRef))
                {
                    if (reachableNodes.Add(route.ToNodeRef))
                    {
                        changed = true;
                    }

                    if (AddOptionalWithChange(reachableFlags, route.SetFlag))
                    {
                        changed = true;
                    }
                }

                if (!route.OneWay && reachableNodes.Contains(route.ToNodeRef))
                {
                    if (reachableNodes.Add(route.FromNodeRef))
                    {
                        changed = true;
                    }

                    if (AddOptionalWithChange(reachableFlags, route.SetFlag))
                    {
                        changed = true;
                    }
                }
            }
        }

        foreach (var node in map.Nodes)
        {
            if (!reachableNodes.Contains(node.Id))
            {
                Add(warnings, "MAP003", $"maps[{map.Id}].nodes[{node.Id}]", "Map node is not reachable from the start node.");
            }
        }

        for (var index = 0; index < map.Routes.Count; index++)
        {
            var route = map.Routes[index];
            if (!string.IsNullOrWhiteSpace(route.RequirementFlag) &&
                !reachableFlags.Contains(route.RequirementFlag))
            {
                Add(
                    warnings,
                    "MAP004",
                    $"maps[{map.Id}].routes[{index}].requirementFlag",
                    "Route requirement flag cannot be produced from the start node.");
            }
        }
    }

    private static string ResolveLinterStartNode(MapDefinition map)
    {
        return !string.IsNullOrWhiteSpace(map.StartNodeRef)
            ? map.StartNodeRef
            : map.Nodes[0].Id;
    }

    private static bool IsRouteRequirementMet(MapRouteDefinition route, HashSet<string> reachableFlags)
    {
        return string.IsNullOrWhiteSpace(route.RequirementFlag) || reachableFlags.Contains(route.RequirementFlag);
    }

    private static bool AddOptionalWithChange(HashSet<string> usedIds, string id)
    {
        return !string.IsNullOrWhiteSpace(id) && usedIds.Add(id);
    }

    private static void AddRefs(HashSet<string> usedIds, IEnumerable<string> refs)
    {
        foreach (var id in refs)
        {
            AddOptional(usedIds, id);
        }
    }

    private static void AddOptional(HashSet<string> usedIds, string id)
    {
        if (!string.IsNullOrWhiteSpace(id))
        {
            usedIds.Add(id);
        }
    }

    private static void Add(List<ContentPackLintWarning> warnings, string code, string path, string message)
    {
        warnings.Add(new ContentPackLintWarning(code, path, message));
    }
}
