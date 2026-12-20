using System.Text.Json.Serialization;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeRuntime;

public sealed partial class PcBattleState
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<int, PcNativeSelectedSkillRequest>? NativeSkills { get; set; }
}

public sealed partial class PcSession
{
    // Same finite ordinary-program preparation budget as the existing
    // source-reference converter. Unavailable paths retain their current owner.
    private const int NativeSelectedPreparationFrames = 1800;
    private PcNativeSelectedSkillMovie? nativeSelectedMovie;
    private PcNativeSelectedSkillRequest? nativeSelectedRequest;
    private PcNativeSelectedSkillPlayback? nativeSelectedCheckpoint;
    public string? NativeGraphicsUnavailableReason { get; private set; }
    public EffectTextRequest? NativeGraphicsRequiredText { get; private set; }
    public EffectCaptionGate? NativeGraphicsRequiredCaption { get; private set; }

    private PcNativeSelectedSkillRequest? CaptureNativeSelectedSkill(BattleRecord[] players,
        BattleRecord[] enemies, int index, bool enemy, int targetIndex, BattleResultState result,
        int effectiveModifier, byte latch, byte staged, byte repeated, bool grouped, bool continuation,
        DbzLotss.RemakeCore.Random.OriginalRandomState? random, int groupOrdinal = 0, int groupCount = 0)
    {
        if (Content.NativeBattleGraphics is null || random is null || continuation || staged != 0 ||
            InKingKaiTraining || InGravityTraining || InPiccoloTraining || Data.BattleArtwork is not { } art ||
            (uint)State.Map >= art.MapFlags.Length)
            return null;
        var actor = (enemy ? enemies : players)[index];
        var target = (enemy ? players : enemies)[targetIndex];
        if (actor.ActionId > 80 || !grouped && (actor.Control & 8) != 0 ||
            grouped && !DamageAction(actor.ActionId) && !ImmediateStatusAction(actor.ActionId) ||
            players[enemy ? targetIndex : index].CardId == 83 ||
            actor.CurrentHp == 0 || target.CurrentHp == 0)
            return null;
        PcNativeSelectedSkillGroup? group = null;
        byte flow;
        byte? physicalEffect = null;
        byte? spiritBombCharge = null;
        if (!enemy && actor.CardId == 58 && actor.ActionId is 53 or 54)
        {
            var charge = State.Battle!.SpiritBomb?.Charge ?? 0;
            var released = PcSpiritBombRules.Apply(ref charge, actor.ActionId);
            spiritBombCharge = charge;
            physicalEffect = released ? checked((byte)(actor.ActionId + 31)) : (byte)0x59;
        }
        if (grouped)
        {
            var battle = State.Battle!;
            var header = battle.Events.FindLastIndex(value => value.Kind == PcBattleEventKind.GroupAttack);
            if (header < 0 || battle.Events[header].Action != actor.ActionId ||
                battle.Events[header].Actor != index || battle.Events[header].EnemyActor != enemy ||
                battle.Events.Count != header + 1 + groupOrdinal)
                return null;
            // A different contact owner can appear between damage contacts.
            // Retain a native prefix only while every preceding contact belongs
            // to this same contiguous damage transaction, matching restoration.
            for (var previousOrdinal = 0; previousOrdinal < groupOrdinal; previousOrdinal++)
            {
                var previousIndex = header + 1 + previousOrdinal;
                if (!NativeGroupContact(battle.Events[previousIndex]) ||
                    battle.NativeSkills?.GetValueOrDefault(previousIndex) is not { Group: { } previousGroup } previous ||
                    previousGroup.HeaderEvent != header || previousGroup.Ordinal != previousOrdinal ||
                    previousGroup.Count != groupCount || previous.Action != actor.ActionId ||
                    previous.EnemyAttacks != enemy || (enemy ? previous.Enemy : previous.Player) != index)
                    return null;
            }
            group = new(header, groupOrdinal, groupCount);
            flow = group.SourceFlow(actor.ActionId, repeated);
            if (actor.ActionId != 0 && spiritBombCharge is null && !EffectOrdinarySkillInitializer.SupportsGroupedEntry(checked((byte)(actor.ActionId + 31)), flow, staged))
                return null;
        }
        else if (actor.ActionId == 0)
            flow = repeated > 1 ? (byte)0x80 : (byte)0;
        else
        {
            var scale = AttackScaleSetup.Evaluate(actor.ActionId, false, staged, latch, 0);
            flow = (byte)(0x40 | scale.FlowFlags | (repeated > 1 ? 0x80 : 0));
            if (spiritBombCharge is null && !EffectOrdinarySkillInitializer.SupportsEntry(checked((byte)(actor.ActionId + 31)), actor.Control, flow, staged) &&
                !EffectOrdinarySkillInitializer.SupportsImmediateEntry(checked((byte)(actor.ActionId + 31)), actor.Control, flow, staged))
                return null;
        }
        if (actor.ActionId == 0)
        {
            physicalEffect = SelectNativePhysicalEffect(actor, target, latch);
            if (physicalEffect is not { } effect ||
                !EffectOrdinarySkillInitializer.SupportsPhysicalEntry(effect, actor.Control, flow, staged))
                return null;
        }
        var terrain = BattleTerrain;
        var environment = new EffectOrdinarySkillEnvironment(checked((byte)State.Map),
            BattleVisualFlags, checked((byte)State.Battle!.Encounter),
            CombatBackgroundIndex(terrain), checked((byte)terrain),
            State.Flying, unchecked((ushort)State.Ticks), FrameCounter,
            State.Party.Any(fighter => fighter.Kaioken is { PreviousActive: true })) { BountyCourse = InBountyCourse };
        return PcNativeSelectedSkillRequest.Capture(players, enemies,
            State.Battle.Enemies.Select(fighter => fighter.FormationSlot).ToArray(), index, enemy,
            targetIndex, result, checked((byte)effectiveModifier), latch, staged,
            flow, repeated, environment, random.Attack, random.Defense, physicalEffect) with { CaptionSpeed = checked((byte)TextSpeed), Group = group, OwnsGraphicsEntry = true, SpiritBombCharge = spiritBombCharge };
    }

    private static bool NativeSelectedEvent(PcBattleEvent value) => value.Kind is
        PcBattleEventKind.Damage or PcBattleEventKind.SolarFlare or PcBattleEventKind.Paralysis or
        PcBattleEventKind.DefenseBoost or PcBattleEventKind.PowerBoost or PcBattleEventKind.HpDrain or
        PcBattleEventKind.KiDrain or PcBattleEventKind.TimeFreeze or PcBattleEventKind.PsychoBeam or
        PcBattleEventKind.FollowUp or PcBattleEventKind.Counterattack or PcBattleEventKind.SuperSaiyan or PcBattleEventKind.Copy or PcBattleEventKind.BodySwitch or PcBattleEventKind.Frog or PcBattleEventKind.Transformation or PcBattleEventKind.SpiritCharge or PcBattleEventKind.SpiritThrow or PcBattleEventKind.GohanSupport or PcBattleEventKind.YajirobeSupport or PcBattleEventKind.EscapeAttempt or PcBattleEventKind.Pursuit or PcBattleEventKind.StatusSkipped or PcBattleEventKind.GohanFear or PcBattleEventKind.NappaSacrifice;

    private bool TryBeginNativeSelectedSkill(PcBattleState battle, PcBattlePresentation presentation,
        PcBattleGraphicsResidency? initializedEntry = null)
    {
        NativeGraphicsUnavailableReason = null;
        NativeGraphicsRequiredText = null;
        NativeGraphicsRequiredCaption = null;
        if (presentation.SuperSaiyanTrack is not null ||
            battle.NativeSkills?.GetValueOrDefault(presentation.Event) is not { } request ||
            Content.NativeBattleGraphics is not { } module || Data.NativeBattleGraphics is not { } asset)
            return false;
        // A real source header and retained graphics entry own this new
        // presentation's camera, transfers and completion. Legacy clips were
        // built from isolated entries and can have another camera or duration.
        // Already active saved clip owners keep their existing playback path.
        var ownsSourceEntry = initializedEntry is not null && (request.OwnsGraphicsEntry || request.PhysicalEntry is not null);
        if (!ownsSourceEntry && (presentation.SkillClip is not null ||
            presentation.MotionClip is not null || presentation.PoseTimeline))
            return false;
        var clock4F = unchecked((ushort)State.Ticks);
        var clock51 = FrameCounter;
        if (request.OwnsGraphicsEntry && initializedEntry is null) return false;
        var result = initializedEntry is null
            ? PcNativeSelectedSkillMovie.Prepare(module, request, clock4F, clock51, NativeSelectedPreparationFrames)
            : PcNativeSelectedSkillMovie.PrepareInitialized(module, request, initializedEntry.Graphics(), NativeSelectedPreparationFrames, sourceFrameCommit: true);
        if (result.Movie is not { } movie)
        {
            NativeGraphicsUnavailableReason = result.UnavailableReason;
            NativeGraphicsRequiredText = result.RequiredText;
            NativeGraphicsRequiredCaption = result.RequiredCaption;
            return false;
        }
        if (NativeMovieRequestsSceneChange(movie))
        {
            NativeGraphicsUnavailableReason = NativeSceneChangeReason;
            return false;
        }
        var playback = movie.Checkpoint(asset.Sha256);
        // The story move owns its sound cues. Do not also queue the
        // physical template's shared impacts behind the custom animation.
        if (battle.ModMoves?.ContainsKey(presentation.Event) == true ||
            OpponentAt(request.Enemy) is {} mod && request.EnemyAttacks && battle.Events[presentation.Event] is
            { Kind: PcBattleEventKind.Damage, Action: 0 } &&
            request.Enemies.Single(row => row.Index == request.Enemy).Record.CardId == mod.Actor.Id)
            playback = playback with { ReleaseClip = null };
        else if (ownsSourceEntry && BeginNativeEffectAudio(movie) is { } sharedRun)
        {
            // A new source-owned attack shares the encounter's voice routing,
            // interruptions and music channels. An isolated phrase must not
            // bypass that history just because its cue sequence is registered.
            playback = playback with { ComponentAudioRun = sharedRun };
        }
        else
        {
            // Earlier isolated entries and unsupported request streams retain
            // their existing finite recording and its complete release tail.
            playback = playback with { ReleaseClip = NativeReleaseClip(Data, movie) };
            if (playback.ReleaseClip is null)
                playback = playback with { Audio = NativeFiniteAudio(Data, movie) };
            if (playback.ReleaseClip is null && playback.Audio is null)
                playback = playback with { ComponentAudioRun = BeginNativeEffectAudio(movie) };
        }
        presentation.SkillClip = null;
        presentation.MotionClip = null;
        presentation.PoseTimeline = false;
        presentation.PalettePhase = null;
        presentation.EffectPalettePhase = null;
        presentation.NativeSkill = playback;
        if (initializedEntry is not null)
            presentation.NativeGraphics = new(initializedEntry.OwnedCopy(), null, movie.Frames, null);
        presentation.Frames = movie.Frames;
        presentation.PlayerIdentity = NativeSelectedPlayerIdentity(request);
        presentation.EnemyIdentity = request.Enemies.Single(row => row.Index == request.Enemy).Record.CardId;
        presentation.EnemyAttacks = request.EnemyAttacks;
        nativeSelectedMovie = movie;
        nativeSelectedRequest = request;
        nativeSelectedCheckpoint = presentation.NativeSkill;
        return true;
    }

    internal PcNativeSelectedSkillMovie? ActiveNativeSelectedSkill()
    {
        if (State.Battle is not { Presentation.NativeSkill: { } saved } battle) return null;
        var request = battle.NativeSkills?.GetValueOrDefault(battle.Presentation.Event)
            ?? throw new InvalidDataException("Native skill playback lost its captured input.");
        if (ReferenceEquals(request, nativeSelectedRequest) && saved == nativeSelectedCheckpoint)
            return nativeSelectedMovie;
        var module = Content.ResolveNativeBattleGraphics(saved.ModuleSha256);
        var build = PrepareSavedNativeMovie(module, request, saved, battle.Presentation.NativeGraphics);
        var movie = build.Movie ?? throw new InvalidDataException("Saved native graphics became unavailable: " + build.UnavailableReason);
        movie.ValidateCheckpoint(saved, saved.ModuleSha256);
        ValidateNativeReleaseAssociation(Data, movie, saved.ReleaseClip);
        ValidateNativeFiniteAudio(Data, movie, saved);
        ValidateNativeEffectAudioAssociation(State, movie, saved);
        nativeSelectedMovie = movie;
        nativeSelectedRequest = request;
        nativeSelectedCheckpoint = saved;
        return movie;
    }

    private static void ValidateNativeSelectedSkills(PcContent content, PcSave state)
    {
        var battle = state.Battle;
        ValidateNativeGraphicsState(content, state);
        if (battle?.NativeSkills is not { } requests)
        {
            if (battle?.Presentation?.NativeSkill is not null)
                throw new InvalidDataException("Orphaned native selected-skill playback.");
            return;
        }
        foreach (var (index, request) in requests)
        {
            if (request is null || (uint)index >= battle.Events.Count)
                throw new InvalidDataException("Invalid native selected-skill event index.");
            if (request.Environment is null) throw new InvalidDataException("Missing native selected-skill environment.");
            if (request.Environment.BountyCourse && state.Story?.OptionalTraining?.Phase != PcOptionalTrainingPhase.Battle)
                throw new InvalidDataException("Saved course graphics lost their paid training owner.");
            var input = request.Input(request.Environment.Clock4F, request.Environment.Clock51);
            if (!(request.Header is { SuperSaiyan: true } || SupportsCapturedNativeEntry(request, input)) || content.Data.BattleArtwork is not { } art ||
                (uint)request.Environment.Map >= art.MapFlags.Length ||
                !MatchesBattleVisualFlags(content.Data,state,request.Environment.Flags) ||
                (uint)request.Environment.ArenaIndex >= art.Backgrounds.Length ||
                request.HelperSupport is null && request.Result.Staged != 0 ||
                request.Result.BranchSelector != 0)
                throw new InvalidDataException("Invalid ordinary native skill entry context.");
            var value = battle.Events[index];
            var player = request.Party.Single(row => row.Index == request.Player).Record;
            var enemy = request.Enemies.Single(row => row.Index == request.Enemy).Record;
            if (!NativeSelectedEvent(value) || (value.Kind==PcBattleEventKind.StatusSkipped)!=request.StatusSkipped ||
                (value.Kind==PcBattleEventKind.GohanFear)!=(request.GohanReaction is {Rage:false}) || value.Action != request.Action || value.EnemyActor != request.EnemyAttacks ||
                value.Actor != (request.HelperSupport is null ? request.EnemyAttacks ? request.Enemy : request.Player : -1) ||
                value.Target != NativeSelectedEventTarget(request) ||
                (request.Header is not { SuperSaiyan: true } &&
                 request.PhysicalEntry?.Kind != EffectPhysicalContinuationKind.Counter && request.MoonSupport is null && request.HelperSupport is null && request.EscapeAttempt is null &&
                 (request.EnemyAttacks ? enemy : player).ActionId != request.Action) ||
                player.CurrentHp == 0 || enemy.CurrentHp == 0 && request.MoonSupport is null && !NappaFinaleRequest(request) || player.CardId == 83 ||
                request.Header is null && request.PhysicalEntry?.Kind is not (EffectPhysicalContinuationKind.FollowUp or EffectPhysicalContinuationKind.Pursuit) &&
                request.ProjectileReturn is null && request.HelperSupport is null && !(request.Group is not null && request.OwnsGraphicsEntry) &&
                    ((CardBattlePowerAttribute(player.CardId) & 128) != 0 ||
                     (CardBattlePowerAttribute(enemy.CardId) & 128) != 0) ||
                request.Environment.Map != state.Map ||
                request.Environment.Encounter != battle.Encounter || request.Environment.Air != state.Flying ||
                request.Party.Concat(request.Enemies).Any(row => !content.Data.Actors.Any(actor => actor.Id == row.Record.CardId)))
                throw new InvalidDataException("Captured native skill differs from its historical event.");
            if (request.Header is { SuperSaiyan: true } transform &&
                (value.Kind != PcBattleEventKind.SuperSaiyan || request.Action != 0 || request.Effect != 0x68 ||
                 request.EnemyAttacks || transform.KnockoutMask is < 1 or > 127 ||
                 battle.SuperSaiyanVisuals?.GetValueOrDefault(index) is not { } transformVisual ||
                 transformVisual.Player != player.CardId || transformVisual.KnockoutMask != transform.KnockoutMask))
                throw new InvalidDataException("Captured transformation differs from its historical request.");
            ValidateNativeSkippedTurn(battle,index,request);
            ValidateNativeGohanReaction(battle,index,request);
            if (!request.StatusSkipped && request.GohanReaction is not {Rage:false})
            {
                ValidateNativeKaioken(battle,index,request);
                ValidateNativeCopy(battle,index,request);
                ValidateNativeBodySwitch(battle,index,request);
                ValidateNativeDefenseBoost(battle,index,request);
                ValidateNativePowerBoost(battle,index,request);
                ValidateNativeMoonSupport(battle,index,request);
                ValidateNativeSpiritBomb(battle,index,request);
                ValidateNativeEscape(battle,index,request);
                ValidateNativeHelper(content,battle,index,request);
                ValidateNativeSelectedGroup(battle, index, request);
                ValidateNativePhysicalSelection(battle, index, request);
                ValidateNativePhysicalContinuation(battle, index, request);
                ValidateNativeProjectileReturn(battle, index, request);
            }
            if (battle.Hud is { } hud)
            {
                if ((uint)index >= hud.Frames.Count ||
                    request.Party.Length != hud.Frames[index].Party.Length || request.Enemies.Length != hud.Frames[index].Enemies.Length ||
                    request.Party.Any(row => (uint)row.Index >= hud.Frames[index].Party.Length ||
                        row.Record.CardId != hud.Frames[index].Party[row.Index].Id) ||
                    request.Enemies.Any(row => (uint)row.Index >= hud.Frames[index].Enemies.Length ||
                        row.Record.CardId != hud.Frames[index].Enemies[row.Index].Id))
                    throw new InvalidDataException("Captured native skill differs from its historical HUD.");
            }
            else if (index >= battle.EventCursor || battle.Presentation?.Event == index)
                throw new InvalidDataException("Pending native skill lost its historical HUD.");
        }
        if (battle.Presentation?.NativeSkill is not { } saved) return;
        var presentation = battle.Presentation;
        var active = requests.GetValueOrDefault(presentation.Event)
            ?? throw new InvalidDataException("Active native skill lost its captured input.");
        var savedModule = content.ResolveNativeBattleGraphics(saved.ModuleSha256);
        var build = PrepareSavedNativeMovie(savedModule, active, saved, presentation.NativeGraphics);
        var movie = build.Movie ?? throw new InvalidDataException("Saved native skill cannot be replayed: " + build.UnavailableReason);
        movie.ValidateCheckpoint(saved, saved.ModuleSha256);
        ValidateNativeReleaseAssociation(content.Data, movie, saved.ReleaseClip);
        ValidateNativeFiniteAudio(content.Data, movie, saved);
        ValidateNativeEffectAudioAssociation(state, movie, saved);
    }

    private static void ValidateNativeReleaseAssociation(PcGameData data,
        PcNativeSelectedSkillMovie movie, int? savedClip)
    {
        // A later asset pack can add a preferred association. Existing active
        // saves retain their exact earlier association, including null.
        if (savedClip is not { } clip) return;
        if (data.BattleArtwork?.Skills is not { } bank || (uint)clip >= bank.Clips.Length ||
            !bank.Tracks.Any(track => track.Clip == clip && track.Scene is PcNormalMenuSkillContext.Scene or
                PcGroupedKiContext.Scene or PcOrdinaryBarrageContext.Scene or PcSyougekihaContext.Scene or
                PcGroupedExplosionContext.Scene))
            throw new InvalidDataException("Saved native sound release clip is unavailable.");
        var motion = bank.Clips[clip].Motion;
        if (motion.Frames.Length != movie.Frames || PcBattleAudioPlayback.Key(motion) != movie.CueKey)
            throw new InvalidDataException("Saved native sound release timeline differs.");
        PcMotionAudioReleaseData.ValidateReleaseBound(motion);
    }

    private static int? NativeReleaseClip(PcGameData data, PcNativeSelectedSkillMovie movie)
    {
        if (movie.CueKey is null || data.BattleArtwork?.Skills is not { } bank) return null;
        foreach (var clip in bank.Tracks.Where(track => track.Scene is PcNormalMenuSkillContext.Scene or
            PcGroupedKiContext.Scene or PcOrdinaryBarrageContext.Scene or PcSyougekihaContext.Scene or
            PcGroupedExplosionContext.Scene).Select(track => track.Clip).Distinct())
        {
            var motion = bank.Clips[clip].Motion;
            if (motion.Frames.Length != movie.Frames || PcBattleAudioPlayback.Key(motion) != movie.CueKey) continue;
            PcMotionAudioReleaseData.ValidateReleaseBound(motion);
            return clip;
        }
        return null;
    }

    private static void ValidateNativeSelectedPresentation(PcGameData data, PcSave state)
    {
        var battle = state.Battle!;
        var presentation = battle.Presentation!;
        var saved = presentation.NativeSkill!;
        if (presentation.Event != battle.EventCursor ||
            (uint)presentation.Event >= battle.Events.Count || presentation.MotionClip is not null ||
            presentation.SkillClip is not null || presentation.PoseTimeline || presentation.SuperSaiyanTrack is not null ||
            presentation.PalettePhase is not null || presentation.EffectPalettePhase is not null ||
            presentation.Frames != saved.Frames || saved.Frames < 1 || presentation.Frame < 0 ||
            presentation.Frame >= saved.Frames || battle.NativeSkills?.GetValueOrDefault(presentation.Event) is not { } request ||
            presentation.PlayerIdentity != NativeSelectedPlayerIdentity(request) ||
            presentation.EnemyIdentity != request.Enemies.Single(row => row.Index == request.Enemy).Record.CardId ||
            presentation.EnemyAttacks != request.EnemyAttacks || state.Dialogue is not null ||
            battle.RewardReceipt is not null || battle.ScouterScan is not null)
            throw new InvalidDataException("Invalid saved native selected-skill playback.");
    }
}
