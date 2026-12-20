using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Events;

namespace DbzLotss.RemakeCore.Content;

public sealed class ContentBattleSession
{
    private readonly List<string> playerCharacterRefs;
    private readonly List<string> opponentCharacterRefs;
    private readonly ContentBattleSessionOptions options;

    private ContentBattleSession(
        ContentPack pack,
        ContentPackRuntimeCatalog runtime,
        BattleState state,
        IEnumerable<string> playerCharacterRefs,
        IEnumerable<string> opponentCharacterRefs,
        string encounterRef,
        ContentBattleSessionOptions? options)
    {
        Pack = pack;
        Runtime = runtime;
        State = state;
        this.playerCharacterRefs = playerCharacterRefs.ToList();
        this.opponentCharacterRefs = opponentCharacterRefs.ToList();
        EncounterRef = encounterRef;
        this.options = options ?? new ContentBattleSessionOptions();
    }

    public ContentPack Pack { get; }

    public ContentPackRuntimeCatalog Runtime { get; }

    public BattleState State { get; }

    public IReadOnlyList<string> PlayerCharacterRefs => playerCharacterRefs;

    public IReadOnlyList<string> OpponentCharacterRefs => opponentCharacterRefs;

    public string EncounterRef { get; }

    public bool IsComplete => IsSideDefeated(State.PlayerRecords) || IsSideDefeated(State.OpponentRecords);

    public BattleSide? Winner
    {
        get
        {
            var playersDefeated = IsSideDefeated(State.PlayerRecords);
            var opponentsDefeated = IsSideDefeated(State.OpponentRecords);
            if (playersDefeated == opponentsDefeated)
            {
                return null;
            }

            return opponentsDefeated ? BattleSide.Player : BattleSide.Opponent;
        }
    }

    public static ContentBattleSession LoadFromFile(
        string path,
        IEnumerable<string> playerCharacterRefs,
        IEnumerable<string> opponentCharacterRefs,
        ContentBattleSessionOptions? options = null)
    {
        var pack = ContentPackLoader.LoadFromFile(path);
        return FromPack(pack, playerCharacterRefs, opponentCharacterRefs, options);
    }

    public static ContentBattleSession LoadEncounterFromFile(
        string path,
        string encounterRef,
        ContentBattleSessionOptions? options = null)
    {
        var pack = ContentPackLoader.LoadFromFile(path);
        return FromEncounter(pack, encounterRef, options);
    }

    public static ContentBattleSession FromPack(
        ContentPack pack,
        IEnumerable<string> playerCharacterRefs,
        IEnumerable<string> opponentCharacterRefs,
        ContentBattleSessionOptions? options = null)
    {
        return FromPack(pack, playerCharacterRefs, opponentCharacterRefs, progression: null, options);
    }

    /// <summary>
    /// Creates a battle session and (when <paramref name="progression"/> is supplied) seeds player
    /// and opponent records from each character's level-curve-resolved stats and accumulated stat
    /// bonuses, so authored XP rewards from prior encounters actually drive battle math.
    /// </summary>
    public static ContentBattleSession FromPack(
        ContentPack pack,
        IEnumerable<string> playerCharacterRefs,
        IEnumerable<string> opponentCharacterRefs,
        ContentProgressionState? progression,
        ContentBattleSessionOptions? options = null)
    {
        return FromPack(pack, playerCharacterRefs, opponentCharacterRefs, progression, inventory: null, options);
    }

    /// <summary>
    /// Creates a battle session and (when supplied) overlays equipment stat modifiers from the
    /// inventory state on top of the progression-resolved stats.
    /// </summary>
    public static ContentBattleSession FromPack(
        ContentPack pack,
        IEnumerable<string> playerCharacterRefs,
        IEnumerable<string> opponentCharacterRefs,
        ContentProgressionState? progression,
        ContentInventoryState? inventory,
        ContentBattleSessionOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(pack);
        ArgumentNullException.ThrowIfNull(playerCharacterRefs);
        ArgumentNullException.ThrowIfNull(opponentCharacterRefs);

        var players = playerCharacterRefs.ToList();
        var opponents = opponentCharacterRefs.ToList();
        if (players.Count == 0)
        {
            throw new ArgumentException("At least one player character is required.", nameof(playerCharacterRefs));
        }

        if (opponents.Count == 0)
        {
            throw new ArgumentException("At least one opponent character is required.", nameof(opponentCharacterRefs));
        }

        return FromRuntime(pack, ContentPackRuntimeBuilder.Build(pack), players, opponents, encounterRef: "", progression, inventory, options);
    }

    public static ContentBattleSession FromEncounter(
        ContentPack pack,
        string encounterRef,
        ContentBattleSessionOptions? options = null)
    {
        return FromEncounter(pack, encounterRef, progression: null, options);
    }

    public static ContentBattleSession FromEncounter(
        ContentPack pack,
        string encounterRef,
        ContentProgressionState? progression,
        ContentBattleSessionOptions? options = null)
    {
        return FromEncounter(pack, encounterRef, progression, inventory: null, options);
    }

    public static ContentBattleSession FromEncounter(
        ContentPack pack,
        string encounterRef,
        ContentProgressionState? progression,
        ContentInventoryState? inventory,
        ContentBattleSessionOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(pack);
        ArgumentException.ThrowIfNullOrWhiteSpace(encounterRef);

        var runtime = ContentPackRuntimeBuilder.Build(pack);
        var encounter = runtime.GetEncounter(encounterRef);
        return FromRuntime(pack, runtime, encounter.PlayerRefs, encounter.OpponentRefs, encounterRef, progression, inventory, options);
    }

    public static ContentBattleSession FromSaveState(
        ContentPack pack,
        ContentBattleSaveState saveState,
        ContentBattleSessionOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(pack);
        ArgumentNullException.ThrowIfNull(saveState);
        if (!string.Equals(saveState.FormatVersion, ContentBattleSaveStore.CurrentFormatVersion, StringComparison.Ordinal))
        {
            throw new InvalidDataException(
                $"Unsupported battle save format version '{saveState.FormatVersion}'. Expected '{ContentBattleSaveStore.CurrentFormatVersion}'.");
        }

        if (!string.IsNullOrWhiteSpace(saveState.PackId) &&
            !string.Equals(saveState.PackId, pack.Metadata.PackId, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"Battle save state is for pack '{saveState.PackId}', not '{pack.Metadata.PackId}'.");
        }

        var runtime = ContentPackRuntimeBuilder.Build(pack);
        if (!string.IsNullOrWhiteSpace(saveState.EncounterRef))
        {
            _ = runtime.GetEncounter(saveState.EncounterRef);
        }

        var playerCharacterRefs = saveState.PlayerCharacterRefs ??
            throw new ArgumentException("Battle save state playerCharacterRefs is required.");
        var opponentCharacterRefs = saveState.OpponentCharacterRefs ??
            throw new ArgumentException("Battle save state opponentCharacterRefs is required.");
        var playerRecords = saveState.PlayerRecords ??
            throw new ArgumentException("Battle save state playerRecords is required.");
        var opponentRecords = saveState.OpponentRecords ??
            throw new ArgumentException("Battle save state opponentRecords is required.");

        ValidateCharacterRefs(runtime, playerCharacterRefs, nameof(saveState.PlayerCharacterRefs));
        ValidateCharacterRefs(runtime, opponentCharacterRefs, nameof(saveState.OpponentCharacterRefs));
        if (playerCharacterRefs.Count == 0)
        {
            throw new ArgumentException("Battle save state requires at least one player character.");
        }

        if (opponentCharacterRefs.Count == 0)
        {
            throw new ArgumentException("Battle save state requires at least one opponent character.");
        }

        if (playerRecords.Count != playerCharacterRefs.Count)
        {
            throw new ArgumentException("Battle save state player record count does not match player character count.");
        }

        if (opponentRecords.Count != opponentCharacterRefs.Count)
        {
            throw new ArgumentException("Battle save state opponent record count does not match opponent character count.");
        }

        var state = new BattleState
        {
            ActiveSide = ParseActiveSide(saveState.ActiveSide),
            ScenarioId = saveState.ScenarioId,
            BattleFlowFlags = saveState.BattleFlowFlags,
            BattleModeFlags = saveState.BattleModeFlags,
            AttackScaleModifier = saveState.AttackScaleModifier,
            Card9AttackScaleState = saveState.Card9AttackScaleState,
            BodySwitchState = saveState.BodySwitchState,
            FirstSideKoMarker = (byte)saveState.FirstSideKoMarker,
            SecondSideKoMarker = (byte)saveState.SecondSideKoMarker,
            DefeatedPartyBits = saveState.DefeatedPartyBits,
            BodySwitchSourceSide = ParseOptionalSide(saveState.BodySwitchSourceSide),
            BodySwitchSourceIndex = saveState.BodySwitchSourceIndex,
            BodySwitchTargetSide = ParseOptionalSide(saveState.BodySwitchTargetSide),
            BodySwitchTargetIndex = saveState.BodySwitchTargetIndex
        };
        state.SelectorState.PowerUpOnceMask = (byte)saveState.PowerUpOnceMask;
        state.SelectorState.GalickGunOnceMask = (byte)saveState.GalickGunOnceMask;
        state.SelectorState.StagedGalickGunMask = (byte)saveState.StagedGalickGunMask;
        state.SelectorState.KaiokenState = (byte)saveState.KaiokenState;
        state.SelectorState.SpiritBombState = (byte)saveState.SpiritBombState;

        if (saveState.BodySwitchSourceSnapshot is not null)
        {
            state.BodySwitchSourceSnapshot = BattleRecordSnapshot.FromRecord(
                saveState.BodySwitchSourceSnapshot.ToRecord(runtime));
        }

        if (saveState.BodySwitchTargetSnapshot is not null)
        {
            state.BodySwitchTargetSnapshot = BattleRecordSnapshot.FromRecord(
                saveState.BodySwitchTargetSnapshot.ToRecord(runtime));
        }

        foreach (var token in saveState.EventTokens ?? new List<string>())
        {
            state.EventTokens.Add(token);
        }

        foreach (var flag in saveState.GlobalFlags ?? new List<string>())
        {
            state.GlobalFlags.Add(flag);
        }

        foreach (var (counterId, value) in saveState.GlobalCounters ?? new Dictionary<string, int>())
        {
            state.GlobalCounters[counterId] = value;
        }

        foreach (var record in playerRecords)
        {
            if (record is null)
            {
                throw new ArgumentException("Battle save state playerRecords cannot contain null records.");
            }

            state.PlayerRecords.Add(record.ToRecord(runtime));
        }

        foreach (var record in opponentRecords)
        {
            if (record is null)
            {
                throw new ArgumentException("Battle save state opponentRecords cannot contain null records.");
            }

            state.OpponentRecords.Add(record.ToRecord(runtime));
        }

        return new ContentBattleSession(
            pack,
            runtime,
            state,
            playerCharacterRefs,
            opponentCharacterRefs,
            saveState.EncounterRef,
            options);
    }

    private static ContentBattleSession FromRuntime(
        ContentPack pack,
        ContentPackRuntimeCatalog runtime,
        IEnumerable<string> playerCharacterRefs,
        IEnumerable<string> opponentCharacterRefs,
        string encounterRef,
        ContentProgressionState? progression,
        ContentInventoryState? inventory,
        ContentBattleSessionOptions? options)
    {
        var players = playerCharacterRefs.ToList();
        var opponents = opponentCharacterRefs.ToList();
        if (players.Count == 0)
        {
            throw new ArgumentException("At least one player character is required.", nameof(playerCharacterRefs));
        }

        if (opponents.Count == 0)
        {
            throw new ArgumentException("At least one opponent character is required.", nameof(opponentCharacterRefs));
        }

        var state = ContentBattleFactory.CreateBattleState(runtime, players, opponents, pack, progression, inventory);
        return new ContentBattleSession(pack, runtime, state, players, opponents, encounterRef, options);
    }

    public ContentActionExecutionResult SubmitAction(
        BattleActorRef source,
        BattleActorRef? target = null)
    {
        if (IsComplete)
        {
            throw new InvalidOperationException("Cannot submit an action after the battle is complete.");
        }

        var sourceRecord = ResolveActor(source);
        if (sourceRecord.CurrentHp <= 0)
        {
            throw new InvalidOperationException($"Cannot submit an action for defeated actor {source.Side}[{source.Index}].");
        }

        if (target is not null)
        {
            _ = ResolveActor(target.Value);
        }

        if (target is null)
        {
            var decision = ContentBattleAI.Decide(this, source, options.Random);
            if (decision is not null)
            {
                return SubmitActionChoice(source, decision.ActionRef, decision.Target);
            }
        }

        var attackCount = ResolveAttackCount(source);
        return ContentActionExecutor.SelectAndExecute(
            Runtime,
            State,
            source,
            new ContentActionExecutionOptions
            {
                Target = target,
                ActionResolver = options.ActionResolver,
                Random = options.Random,
                AttackCount = attackCount
            });
    }

    public IReadOnlyList<ContentActionChoice> GetActionChoices(BattleActorRef source)
    {
        _ = ResolveLivingActor(source);
        return ContentActionExecutor.GetActionChoices(Runtime, State, source);
    }

    public IReadOnlyList<ContentTargetChoice> GetTargetChoices(BattleActorRef source, string actionRef)
    {
        _ = ResolveLivingActor(source);
        return ContentActionExecutor.GetTargetChoices(Runtime, State, source, actionRef);
    }

    public ContentActionExecutionResult SubmitActionChoice(
        BattleActorRef source,
        string actionRef,
        BattleActorRef? target = null)
    {
        if (IsComplete)
        {
            throw new InvalidOperationException("Cannot submit an action after the battle is complete.");
        }

        _ = ResolveLivingActor(source);
        if (target is not null)
        {
            _ = ResolveActor(target.Value);
        }

        return ContentActionExecutor.SelectAndExecuteChoice(
            Runtime,
            State,
            source,
            actionRef,
            new ContentActionExecutionOptions
            {
                Target = target,
                Random = options.Random,
                AttackCount = ResolveAttackCount(source)
            });
    }

    private int ResolveAttackCount(BattleActorRef source)
    {
        if (options.AttackCountResolver is not null)
        {
            return Math.Max(1, options.AttackCountResolver(source));
        }

        var characterRefs = source.Side == BattleSide.Player ? playerCharacterRefs : opponentCharacterRefs;
        if (source.Index < 0 || source.Index >= characterRefs.Count)
        {
            throw new ArgumentOutOfRangeException(
                nameof(source),
                $"Actor {source.Side}[{source.Index}] is outside the battle character list.");
        }

        var characterRef = characterRefs[source.Index];
        var character = Runtime.GetCharacter(characterRef);
        return Math.Max(1, character.AttackCount);
    }

    public IReadOnlyList<BattleActorRef> GetActorRefs(BattleSide? side = null)
    {
        var actors = new List<BattleActorRef>();
        if (side is null || side == BattleSide.Player)
        {
            AddActorRefs(actors, BattleSide.Player, State.PlayerRecords.Count);
        }

        if (side is null || side == BattleSide.Opponent)
        {
            AddActorRefs(actors, BattleSide.Opponent, State.OpponentRecords.Count);
        }

        return actors;
    }

    public IReadOnlyList<BattleActorRef> GetLivingActorRefs(BattleSide? side = null)
    {
        return GetActorRefs(side)
            .Where(IsActorLiving)
            .ToList();
    }

    public bool IsActorLiving(BattleActorRef actor)
    {
        return ResolveActor(actor).CurrentHp > 0;
    }

    public ContentBattleSnapshot CreateSnapshot()
    {
        return new ContentBattleSnapshot(
            CreateActorSnapshots(BattleSide.Player, State.PlayerRecords, playerCharacterRefs),
            CreateActorSnapshots(BattleSide.Opponent, State.OpponentRecords, opponentCharacterRefs),
            IsComplete,
            Winner);
    }

    public ContentBattleSaveState CreateSaveState()
    {
        return new ContentBattleSaveState
        {
            PackId = Pack.Metadata.PackId,
            EncounterRef = EncounterRef,
            ActiveSide = FormatActiveSide(State.ActiveSide),
            ScenarioId = State.ScenarioId,
            BattleFlowFlags = State.BattleFlowFlags,
            BattleModeFlags = State.BattleModeFlags,
            AttackScaleModifier = State.AttackScaleModifier,
            Card9AttackScaleState = State.Card9AttackScaleState,
            BodySwitchState = State.BodySwitchState,
            FirstSideKoMarker = State.FirstSideKoMarker,
            SecondSideKoMarker = State.SecondSideKoMarker,
            DefeatedPartyBits = State.DefeatedPartyBits,
            PowerUpOnceMask = State.SelectorState.PowerUpOnceMask,
            GalickGunOnceMask = State.SelectorState.GalickGunOnceMask,
            StagedGalickGunMask = State.SelectorState.StagedGalickGunMask,
            KaiokenState = State.SelectorState.KaiokenState,
            SpiritBombState = State.SelectorState.SpiritBombState,
            BodySwitchSourceSide = State.BodySwitchSourceSide is BattleSide sourceSide
                ? FormatActiveSide(sourceSide)
                : "",
            BodySwitchSourceIndex = State.BodySwitchSourceIndex,
            BodySwitchTargetSide = State.BodySwitchTargetSide is BattleSide targetSide
                ? FormatActiveSide(targetSide)
                : "",
            BodySwitchTargetIndex = State.BodySwitchTargetIndex,
            BodySwitchSourceSnapshot = State.BodySwitchSourceSnapshot is null
                ? null
                : ContentBattleRecordSaveState.FromRecord(Runtime, State.BodySwitchSourceSnapshot.ToRecord()),
            BodySwitchTargetSnapshot = State.BodySwitchTargetSnapshot is null
                ? null
                : ContentBattleRecordSaveState.FromRecord(Runtime, State.BodySwitchTargetSnapshot.ToRecord()),
            EventTokens = State.EventTokens
                .OrderBy(token => token, StringComparer.Ordinal)
                .ToList(),
            GlobalFlags = State.GlobalFlags
                .OrderBy(flag => flag, StringComparer.Ordinal)
                .ToList(),
            GlobalCounters = State.GlobalCounters
                .OrderBy(counter => counter.Key, StringComparer.Ordinal)
                .ToDictionary(counter => counter.Key, counter => counter.Value, StringComparer.Ordinal),
            PlayerCharacterRefs = playerCharacterRefs.ToList(),
            OpponentCharacterRefs = opponentCharacterRefs.ToList(),
            PlayerRecords = State.PlayerRecords
                .Select(record => ContentBattleRecordSaveState.FromRecord(Runtime, record))
                .ToList(),
            OpponentRecords = State.OpponentRecords
                .Select(record => ContentBattleRecordSaveState.FromRecord(Runtime, record))
                .ToList()
        };
    }

    public ContentEncounterRewardGrant ResolveRewards()
    {
        if (string.IsNullOrWhiteSpace(EncounterRef))
        {
            throw new InvalidOperationException("This battle session was not started from an encounter.");
        }

        return ContentEncounterRewardResolver.Resolve(Pack, EncounterRef);
    }

    public string? GetSelectedActionId(ContentActionExecutionResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        return result.ActionSelection.ActionId == 0
            ? null
            : Runtime.ActionRefs[result.ActionSelection.ActionId];
    }

    private BattleRecord ResolveActor(BattleActorRef actor)
    {
        var records = actor.Side == BattleSide.Player ? State.PlayerRecords : State.OpponentRecords;
        if (actor.Index < 0 || actor.Index >= records.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(actor), $"Actor {actor.Side}[{actor.Index}] is outside the battle state.");
        }

        return records[actor.Index];
    }

    private BattleRecord ResolveLivingActor(BattleActorRef actor)
    {
        var record = ResolveActor(actor);
        if (record.CurrentHp <= 0)
        {
            throw new InvalidOperationException($"Cannot submit an action for defeated actor {actor.Side}[{actor.Index}].");
        }

        return record;
    }

    private static void AddActorRefs(List<BattleActorRef> actors, BattleSide side, int count)
    {
        for (var index = 0; index < count; index++)
        {
            actors.Add(new BattleActorRef(side, index));
        }
    }

    private IReadOnlyList<ContentBattleActorSnapshot> CreateActorSnapshots(
        BattleSide side,
        IReadOnlyList<BattleRecord> records,
        IReadOnlyList<string> characterRefs)
    {
        var snapshots = new List<ContentBattleActorSnapshot>(records.Count);
        for (var index = 0; index < records.Count; index++)
        {
            var actor = new BattleActorRef(side, index);
            var presentationCardId = BodySwitchPresentationIdentity.ResolveCardId(
                State,
                actor,
                records[index].CardId);
            snapshots.Add(new ContentBattleActorSnapshot(
                actor,
                characterRefs[index],
                Runtime.CardRefs[presentationCardId],
                records[index]));
        }

        return snapshots;
    }

    private static bool IsSideDefeated(IReadOnlyCollection<BattleRecord> records)
    {
        return records.Count > 0 && records.All(record => record.CurrentHp <= 0);
    }

    private static void ValidateCharacterRefs(
        ContentPackRuntimeCatalog runtime,
        IEnumerable<string>? characterRefs,
        string field)
    {
        if (characterRefs is null)
        {
            throw new ArgumentException($"{field} is required.");
        }

        foreach (var characterRef in characterRefs)
        {
            _ = runtime.GetCharacter(characterRef);
        }
    }

    private static BattleSide ParseActiveSide(string activeSide)
    {
        if (string.IsNullOrWhiteSpace(activeSide) ||
            string.Equals(activeSide, "player", StringComparison.OrdinalIgnoreCase))
        {
            return BattleSide.Player;
        }

        if (string.Equals(activeSide, "opponent", StringComparison.OrdinalIgnoreCase))
        {
            return BattleSide.Opponent;
        }

        throw new InvalidDataException("Battle save activeSide must be 'player' or 'opponent'.");
    }

    private static BattleSide? ParseOptionalSide(string side)
    {
        if (string.IsNullOrWhiteSpace(side))
        {
            return null;
        }

        return ParseActiveSide(side);
    }

    private static string FormatActiveSide(BattleSide side)
    {
        return side == BattleSide.Player ? "player" : "opponent";
    }
}
