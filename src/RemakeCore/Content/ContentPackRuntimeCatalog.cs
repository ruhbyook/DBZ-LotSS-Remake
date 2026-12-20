using DbzLotss.RemakeCore.Battle.Actions;

namespace DbzLotss.RemakeCore.Content;

public sealed class ContentPackRuntimeCatalog
{
    public ContentPackRuntimeCatalog(
        ActionSelectionCatalog actionSelectionCatalog,
        IReadOnlyDictionary<string, byte> cardIds,
        IReadOnlyDictionary<string, byte> actionIds,
        IReadOnlyDictionary<byte, string> cardRefs,
        IReadOnlyDictionary<byte, string> actionRefs,
        IReadOnlyDictionary<string, CharacterDefinition> charactersById,
        IReadOnlyDictionary<string, CardDefinition> cardsById,
        IReadOnlyDictionary<byte, ActionDefinition> actionsByRuntimeId,
        IReadOnlyDictionary<string, EffectDefinition> effectsById,
        IReadOnlyDictionary<string, SpriteAsset> spritesById,
        IReadOnlyDictionary<string, SoundAsset> soundsById,
        IReadOnlyDictionary<string, EncounterDefinition> encountersById,
        IReadOnlyDictionary<string, MapDefinition> mapsById)
    {
        ActionSelectionCatalog = actionSelectionCatalog;
        CardIds = cardIds;
        ActionIds = actionIds;
        CardRefs = cardRefs;
        ActionRefs = actionRefs;
        this.charactersById = charactersById;
        this.cardsById = cardsById;
        this.actionsByRuntimeId = actionsByRuntimeId;
        this.effectsById = effectsById;
        this.spritesById = spritesById;
        this.soundsById = soundsById;
        this.encountersById = encountersById;
        this.mapsById = mapsById;
    }

    private readonly IReadOnlyDictionary<string, CharacterDefinition> charactersById;

    private readonly IReadOnlyDictionary<string, CardDefinition> cardsById;

    private readonly IReadOnlyDictionary<byte, ActionDefinition> actionsByRuntimeId;

    private readonly IReadOnlyDictionary<string, EffectDefinition> effectsById;

    private readonly IReadOnlyDictionary<string, SpriteAsset> spritesById;

    private readonly IReadOnlyDictionary<string, SoundAsset> soundsById;

    private readonly IReadOnlyDictionary<string, EncounterDefinition> encountersById;

    private readonly IReadOnlyDictionary<string, MapDefinition> mapsById;

    public ActionSelectionCatalog ActionSelectionCatalog { get; }

    public IReadOnlyDictionary<string, byte> CardIds { get; }

    public IReadOnlyDictionary<string, byte> ActionIds { get; }

    public IReadOnlyDictionary<byte, string> CardRefs { get; }

    public IReadOnlyDictionary<byte, string> ActionRefs { get; }

    public byte GetCardId(string cardRef)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(cardRef);
        return CardIds.TryGetValue(cardRef, out var id)
            ? id
            : throw new KeyNotFoundException($"Unknown card id '{cardRef}'.");
    }

    public byte GetActionId(string actionRef)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(actionRef);
        return ActionIds.TryGetValue(actionRef, out var id)
            ? id
            : throw new KeyNotFoundException($"Unknown action id '{actionRef}'.");
    }

    public CharacterDefinition GetCharacter(string characterRef)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(characterRef);
        return charactersById.TryGetValue(characterRef, out var character)
            ? character
            : throw new KeyNotFoundException($"Unknown character id '{characterRef}'.");
    }

    public CardDefinition GetCard(string cardRef)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(cardRef);
        return cardsById.TryGetValue(cardRef, out var card)
            ? card
            : throw new KeyNotFoundException($"Unknown card id '{cardRef}'.");
    }

    public bool TryGetCard(byte cardId, out CardDefinition? card)
    {
        if (CardRefs.TryGetValue(cardId, out var cardRef) &&
            cardsById.TryGetValue(cardRef, out var resolvedCard))
        {
            card = resolvedCard;
            return true;
        }

        card = null;
        return false;
    }

    public ActionDefinition GetAction(byte actionId)
    {
        return actionsByRuntimeId.TryGetValue(actionId, out var action)
            ? action
            : throw new KeyNotFoundException($"Unknown runtime action id ${actionId:X2}.");
    }

    public EffectDefinition GetEffect(string effectRef)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(effectRef);
        return effectsById.TryGetValue(effectRef, out var effect)
            ? effect
            : throw new KeyNotFoundException($"Unknown effect id '{effectRef}'.");
    }

    public SpriteAsset GetSprite(string spriteRef)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(spriteRef);
        return spritesById.TryGetValue(spriteRef, out var sprite)
            ? sprite
            : throw new KeyNotFoundException($"Unknown sprite id '{spriteRef}'.");
    }

    public SoundAsset GetSound(string soundRef)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(soundRef);
        return soundsById.TryGetValue(soundRef, out var sound)
            ? sound
            : throw new KeyNotFoundException($"Unknown sound id '{soundRef}'.");
    }

    public EncounterDefinition GetEncounter(string encounterRef)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(encounterRef);
        return encountersById.TryGetValue(encounterRef, out var encounter)
            ? encounter
            : throw new KeyNotFoundException($"Unknown encounter id '{encounterRef}'.");
    }

    public MapDefinition GetMap(string mapRef)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(mapRef);
        return mapsById.TryGetValue(mapRef, out var map)
            ? map
            : throw new KeyNotFoundException($"Unknown map id '{mapRef}'.");
    }

    public int GetActionKiCost(byte actionId)
    {
        return actionsByRuntimeId.TryGetValue(actionId, out var action) ? action.KiCost : 0;
    }
}
