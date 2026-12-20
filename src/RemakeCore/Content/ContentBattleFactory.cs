using DbzLotss.RemakeCore.Battle;

namespace DbzLotss.RemakeCore.Content;

public static class ContentBattleFactory
{
    public static BattleRecord CreateRecord(
        ContentPackRuntimeCatalog runtime,
        string characterRef,
        BattleSide side,
        string? cardRef = null)
    {
        return CreateRecord(runtime, characterRef, side, cardRef, pack: null, progression: null, inventory: null);
    }

    /// <summary>
    /// Creates a battle record. When <paramref name="pack"/> and <paramref name="progression"/> are
    /// both provided and the pack has a level curve targeting the character, the record is seeded
    /// from the level-curve-resolved stats plus accumulated stat bonuses (via
    /// <see cref="ContentCharacterProgression"/>) instead of the bare <c>CharacterDefinition.Stats</c>.
    /// Otherwise the bare definition stats are used (legacy behavior).
    /// </summary>
    public static BattleRecord CreateRecord(
        ContentPackRuntimeCatalog runtime,
        string characterRef,
        BattleSide side,
        string? cardRef,
        ContentPack? pack,
        ContentProgressionState? progression)
    {
        return CreateRecord(runtime, characterRef, side, cardRef, pack, progression, inventory: null);
    }

    /// <summary>
    /// Creates a battle record, optionally overlaying equipment stat modifiers from the supplied
    /// inventory state on top of the progression-resolved (or bare) base stats.
    /// </summary>
    public static BattleRecord CreateRecord(
        ContentPackRuntimeCatalog runtime,
        string characterRef,
        BattleSide side,
        string? cardRef,
        ContentPack? pack,
        ContentProgressionState? progression,
        ContentInventoryState? inventory)
    {
        ArgumentNullException.ThrowIfNull(runtime);
        ArgumentException.ThrowIfNullOrWhiteSpace(characterRef);

        var character = runtime.GetCharacter(characterRef);
        var selectedCardRef = ResolveCardRef(runtime, character, cardRef);
        var card = runtime.GetCard(selectedCardRef);
        var seed = ResolveStats(pack, progression, inventory, character);
        var stats = seed.Stats;
        var slotFlags = side == BattleSide.Player ? (byte)0xC0 : (byte)0x40;
        var control = side == BattleSide.Player ? (byte)0x80 : (byte)0x00;

        return new BattleRecord
        {
            SlotFlags = slotFlags,
            CardId = runtime.GetCardId(selectedCardRef),
            Level = ClampByte(seed.Level),
            CurrentHp = stats.Hp,
            MaxHp = stats.Hp,
            CurrentKi = stats.Ki,
            MaxKi = stats.Ki,
            Attack = stats.Attack,
            Defense = stats.Defense,
            Speed = stats.Speed,
            BaseBattlePower = Math.Max(0, card.BattlePower),
            EffectiveBattlePower = Math.Max(0, card.BattlePower),
            CardAttack = ClampByte(card.Rank),
            CardDefense = ClampByte(stats.Defense),
            PriorityValue = ClampByte(stats.Speed),
            DefenseScale = Math.Max(1, stats.Defense),
            Control = control
        };
    }

    public static BattleState CreateBattleState(
        ContentPackRuntimeCatalog runtime,
        IEnumerable<string> playerCharacterRefs,
        IEnumerable<string> opponentCharacterRefs)
    {
        return CreateBattleState(runtime, playerCharacterRefs, opponentCharacterRefs, pack: null, progression: null, inventory: null);
    }

    public static BattleState CreateBattleState(
        ContentPackRuntimeCatalog runtime,
        IEnumerable<string> playerCharacterRefs,
        IEnumerable<string> opponentCharacterRefs,
        ContentPack? pack,
        ContentProgressionState? progression)
    {
        return CreateBattleState(runtime, playerCharacterRefs, opponentCharacterRefs, pack, progression, inventory: null);
    }

    public static BattleState CreateBattleState(
        ContentPackRuntimeCatalog runtime,
        IEnumerable<string> playerCharacterRefs,
        IEnumerable<string> opponentCharacterRefs,
        ContentPack? pack,
        ContentProgressionState? progression,
        ContentInventoryState? inventory)
    {
        ArgumentNullException.ThrowIfNull(runtime);
        ArgumentNullException.ThrowIfNull(playerCharacterRefs);
        ArgumentNullException.ThrowIfNull(opponentCharacterRefs);

        var state = new BattleState { ActiveSide = BattleSide.Player };
        foreach (var characterRef in playerCharacterRefs)
        {
            state.PlayerRecords.Add(CreateRecord(runtime, characterRef, BattleSide.Player, cardRef: null, pack, progression, inventory));
        }

        foreach (var characterRef in opponentCharacterRefs)
        {
            state.OpponentRecords.Add(CreateRecord(runtime, characterRef, BattleSide.Opponent, cardRef: null, pack, progression, inventory));
        }

        return state;
    }

    private static BattleSeedStats ResolveStats(
        ContentPack? pack,
        ContentProgressionState? progression,
        ContentInventoryState? inventory,
        CharacterDefinition character)
    {
        StatBlock baseStats;
        var level = 1;
        if (pack is null || progression is null)
        {
            baseStats = character.Stats;
        }
        else
        {
            var snapshot = ContentCharacterProgression.TryResolve(pack, progression, character.Id);
            baseStats = snapshot?.TotalStats ?? character.Stats;
            level = snapshot?.Level ?? 1;
        }

        if (pack is null || inventory is null)
        {
            return new BattleSeedStats(baseStats, level);
        }

        var bonus = ContentEquipmentService.GetEquipmentBonus(pack, inventory, character.Id);
        if (bonus.Hp == 0 && bonus.Ki == 0 && bonus.Attack == 0 && bonus.Defense == 0 && bonus.Speed == 0)
        {
            return new BattleSeedStats(baseStats, level);
        }

        return new BattleSeedStats(new StatBlock
        {
            Hp = baseStats.Hp + bonus.Hp,
            Ki = baseStats.Ki + bonus.Ki,
            Attack = baseStats.Attack + bonus.Attack,
            Defense = baseStats.Defense + bonus.Defense,
            Speed = baseStats.Speed + bonus.Speed
        }, level);
    }

    private static string ResolveCardRef(
        ContentPackRuntimeCatalog runtime,
        CharacterDefinition character,
        string? cardRef)
    {
        if (!string.IsNullOrWhiteSpace(cardRef))
        {
            _ = runtime.GetCard(cardRef);
            return cardRef;
        }

        if (character.CardRefs.Count > 0)
        {
            return character.CardRefs[0];
        }

        if (runtime.CardRefs.Count == 1)
        {
            return runtime.CardRefs.Values.First();
        }

        throw new InvalidDataException($"Character '{character.Id}' does not declare a default card.");
    }

    private static byte ClampByte(int value)
    {
        return checked((byte)Math.Clamp(value, 0, byte.MaxValue));
    }

    private sealed record BattleSeedStats(StatBlock Stats, int Level);
}
