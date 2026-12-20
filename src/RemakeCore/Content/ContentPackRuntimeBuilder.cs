using DbzLotss.RemakeCore.Battle.Actions;

namespace DbzLotss.RemakeCore.Content;

public static class ContentPackRuntimeBuilder
{
    public static ContentPackRuntimeCatalog Build(ContentPack pack)
    {
        ArgumentNullException.ThrowIfNull(pack);
        ContentPackLoader.Validate(pack);

        if (pack.Cards.Count > 256)
        {
            throw new InvalidDataException("Content packs can expose at most 256 runtime cards.");
        }

        if (pack.Actions.Count > 255)
        {
            throw new InvalidDataException("Content packs can expose at most 255 runtime actions because action id 0 is reserved.");
        }

        var cardIds = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase);
        var actionIds = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase);
        var cardRefs = new Dictionary<byte, string>();
        var actionRefs = new Dictionary<byte, string>();
        var charactersByRef = pack.Characters.ToDictionary(character => character.Id, StringComparer.OrdinalIgnoreCase);
        var cardsByRef = pack.Cards.ToDictionary(card => card.Id, StringComparer.OrdinalIgnoreCase);
        var actionsByRuntimeId = new Dictionary<byte, ActionDefinition>();
        var actionsByRef = pack.Actions.ToDictionary(action => action.Id, StringComparer.OrdinalIgnoreCase);
        var effectsByRef = pack.Effects.ToDictionary(effect => effect.Id, StringComparer.OrdinalIgnoreCase);
        var spritesByRef = pack.Sprites.ToDictionary(sprite => sprite.Id, StringComparer.OrdinalIgnoreCase);
        var soundsByRef = pack.Sounds.ToDictionary(sound => sound.Id, StringComparer.OrdinalIgnoreCase);
        var encountersByRef = pack.Encounters.ToDictionary(encounter => encounter.Id, StringComparer.OrdinalIgnoreCase);
        var mapsByRef = pack.Maps.ToDictionary(map => map.Id, StringComparer.OrdinalIgnoreCase);

        for (var index = 0; index < pack.Cards.Count; index++)
        {
            var runtimeId = checked((byte)index);
            cardIds.Add(pack.Cards[index].Id, runtimeId);
            cardRefs.Add(runtimeId, pack.Cards[index].Id);
        }

        for (var index = 0; index < pack.Actions.Count; index++)
        {
            var runtimeId = checked((byte)(index + 1));
            var action = pack.Actions[index];
            actionIds.Add(action.Id, runtimeId);
            actionRefs.Add(runtimeId, action.Id);
            actionsByRuntimeId.Add(runtimeId, action);
        }

        var optionLists = new List<ActionOptionList>();
        foreach (var card in pack.Cards)
        {
            var entries = new List<ActionListEntry>();
            foreach (var actionRef in card.ActionRefs)
            {
                var action = actionsByRef[actionRef];
                var actionId = actionIds[actionRef];
                entries.Add(new ActionListEntry(
                    selectorKey: actionId,
                    actionId: actionId,
                    kiCost: action.KiCost,
                    metadata: checked((byte)action.SelectorMetadata),
                    scale: checked((byte)action.DamageScale)));
            }

            if (entries.Count == 0)
            {
                entries.Add(new ActionListEntry(selectorKey: 0xFF, actionId: 0, isValid: false));
            }

            optionLists.Add(new ActionOptionList(cardIds[card.Id], entries));
        }

        return new ContentPackRuntimeCatalog(
            new ActionSelectionCatalog(optionLists),
            cardIds,
            actionIds,
            cardRefs,
            actionRefs,
            charactersByRef,
            cardsByRef,
            actionsByRuntimeId,
            effectsByRef,
            spritesByRef,
            soundsByRef,
            encountersByRef,
            mapsByRef);
    }
}
