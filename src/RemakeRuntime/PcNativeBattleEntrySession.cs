using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSession
{
    private PcNativeHeaderPlayback? nativeHeaderPictureState;
    private byte[]? nativeHeaderPicture;
    private byte[]? nativeHeaderCaption;
    private EffectBattleRaster? nativeHeaderFullRaster;

    public EffectCaptionGate? NativeSelectionGate
    {
        get
        {
            if(NappaFinaleActive)return NappaFinalePlayer(State.Battle!.Presentation!.NativeGraphics!.Interactive!).Messages.PendingGate;
            if(State.Battle?.Presentation?.TrainingCaption is{} training)
                return new EffectBattleMessages(BattleResultMessageData(),new EffectVmMemory(training.Memory)).PendingGate;
            if(State.Battle?.Presentation?.SyougekihaResultCaption is{Memory:{} finiteMemory})
                return new EffectBattleMessages(BattleResultMessageData(),new EffectVmMemory(finiteMemory)).PendingGate;
            if (State.Battle?.Presentation?.NativeResult is { } result) return NativeResultGate(result);
            if (State.Battle?.Presentation?.NativeHeader is not { } saved || saved.SharedZoom is not null) return null;
            var module = Content.ResolveNativeBattleGraphics(saved.ModuleSha256);
            return new EffectBattleMessages(module.Data, saved.Current.Graphics().CreateMemory()).PendingGate;
        }
    }

    public void ConfirmNativeSelection(byte confirm = 128, byte cancel = 0)
    {
        var presentation = State.Battle?.Presentation
            ?? throw new InvalidOperationException("No native selection is active.");
        if(NappaFinaleActive){if(NativeSelectionGate is{} gate)ConfirmNativeInteractiveMessage(gate.VisualId,confirm,cancel);return;}
        if(presentation.TrainingCaption is{} training)
        { presentation.TrainingCaption=training with{Confirm=confirm,Cancel=cancel};return; }
        if(presentation.SyougekihaResultCaption is{Memory:not null} finite)
        {presentation.SyougekihaResultCaption=finite with{Confirm=confirm,Cancel=cancel};return;}
        if (presentation.NativeResult is { } result)
        {
            presentation.NativeResult = result with { Confirm = confirm, Cancel = cancel };
            return;
        }
        var saved = presentation.NativeHeader
            ?? throw new InvalidOperationException("No native selection is active.");
        presentation.NativeHeader = saved with { Confirm = confirm, Cancel = cancel };
        nativeHeaderPictureState = null;
    }

    private const string NativeSceneChangeReason = "The effect requires its retained scene-change movie.";

    private static bool NativeMovieRequestsSceneChange(PcNativeSelectedSkillMovie movie)
        => movie.FinalGraphicsResidency.CreateMemory().ReadByte(0x24) >= 128;

    private bool ResumeRetainedSceneChange(PcBattleState battle)
    {
        if (battle.Presentation?.NativeHeader is not { SharedZoom: null } saved ||
            saved.Current.Memory[0x24] < 128) return false;
        LoseNativeGraphicsResidency(NativeSceneChangeReason);
        battle.Presentation = null;
        BeginBattlePresentationEffect(null);
        return true;
    }

    private bool TryBeginNativeSelection(PcBattleState battle)
    {
        if (battle.NativeGraphicsResidency is { } previousGraphics && previousGraphics.Memory[0x24] >= 128)
        {
            LoseNativeGraphicsResidency(NativeSceneChangeReason);
            return false;
        }
        if (battle.NativeSkills?.GetValueOrDefault(battle.EventCursor)?.ProjectileReturn is not null)
            return TryBeginNativeProjectileReturn(battle);
        if (battle.NativeSkills?.GetValueOrDefault(battle.EventCursor)?.PhysicalEntry is not null)
            return TryBeginNativePhysicalEntry(battle);
        if (battle.NativeSkills?.GetValueOrDefault(battle.EventCursor) is not { Header: { } header } request ||
            Content.NativeBattleGraphics is not { } module || Data.NativeBattleGraphics is not { } asset)
            return false;
        var current = battle.NativeGraphicsResidency;
        var retained = current?.Graphics().CreateMemory();
        var clock4F = retained is null ? unchecked((ushort)State.Ticks) : (ushort)retained.ReadWord(0x4F);
        var clock51 = retained is null ? FrameCounter : (ushort)retained.ReadWord(0x51);
        var input = request.SelectionInput(clock4F, clock51);
        if (current is null && battle.NativeGraphicsResidencyUnavailable is not null)
        {
            NativeGraphicsUnavailableReason = battle.NativeGraphicsResidencyUnavailable;
            return false;
        }
        // The first selection owns the deterministic source battle bootstrap.
        // Later selections consume the previous naturally completed action.
        var resident = current is null
            ? EffectBattleEntryInitializer.Initialize(module.Data, input)
            : current.Graphics();
        var selectionMemory = resident.CreateMemory();
        selectionMemory.WriteByte(0x1D0, request.CaptionSpeed);
        resident = new(selectionMemory.Bytes.Span, resident.CreateVideo(), resident.CopyScreens(), resident.CopyTiles());
        try
        {
            var sounds = new List<byte>();
            var lifecycle = module.CreateSelection(input, resident,
                header.Input(clock4F, clock51), NativeSelectionCallbacks(module, sounds.Add, request.Copy), sounds.Add);
            battle.Presentation = new()
            {
                Event = battle.EventCursor, Frame = 0, Frames = 1,
                PlayerIdentity = NativeSelectedPlayerIdentity(request),
                EnemyIdentity = input.Enemies.Single(row => row.Index == request.Enemy).Snapshot.CardId,
                EnemyAttacks = request.EnemyAttacks,
                NativeHeader = new(asset.Sha256, request.Identity(),
                    PcBattleGraphicsResidency.Capture(asset.Sha256, lifecycle.Capture()), clock4F, clock51)
            };
            RegisterNativeSelectionSounds(sounds);
            return true;
        }
        catch (NotSupportedException exception)
        {
            LoseNativeGraphicsResidency(exception.Message);
            return false;
        }
    }

    private static EffectActorPresentationServices NativeSelectionCallbacks(PcNativeBattleGraphics module,
        Action<byte>? sound = null, PcNativeCopyTransition? copy = null)
        => new(module.Data, _ => { }, request => sound?.Invoke(request.Sound),
            source =>
            {
                if (copy is null) throw new InvalidDataException("An uncaptured Copy transition was requested.");
                copy.ValidateSource(source);
            });

    private EffectBattleSelectionLifecycle RestoreNativeSelection(PcNativeHeaderPlayback saved,
        PcNativeSelectedSkillRequest request, Action<byte>? sound = null)
    {
        var module = Content.ResolveNativeBattleGraphics(saved.ModuleSha256);
        return module.RestoreSelection(request.SelectionInput(saved.EntryClock4F, saved.EntryClock51),
            saved.Current.Graphics(), NativePresentationHeader(saved, request).Input(saved.EntryClock4F, saved.EntryClock51),
            NativeSelectionCallbacks(module, sound, request.Copy), sound);
    }

    private void TickNativeSelection(PcBattleState battle, PcBattlePresentation presentation)
    {
        if (ResumeRetainedSceneChange(battle)) return;
        if (battle.NativeSkills?.GetValueOrDefault(presentation.Event)?.PhysicalEntry is not null)
        {
            TickNativePhysicalEntry(battle, presentation);
            return;
        }
        var saved = presentation.NativeHeader!;
        var request = NativePresentationRequest(battle, presentation.Event, saved);
        var sounds = new List<byte>();
        var lifecycle = RestoreNativeSelection(saved, request, sounds.Add);
        var frame = lifecycle.Advance(saved.Confirm, saved.Cancel, render: false);
        // Preserve source call order. A same-tick effect request is registered
        // only after these header/caption requests have entered the PC queue.
        RegisterNativeSelectionSounds(sounds);
        if (!frame.EffectReady)
        {
            presentation.NativeHeader = saved with
            {
                Current = PcBattleGraphicsResidency.Capture(saved.ModuleSha256, lifecycle.Capture()),
                Steps = checked(saved.Steps + 1), Confirm = 0, Cancel = 0
            };
            return;
        }
        if (saved.FirstTurn)
        {
            battle.NativeGraphicsResidency = PcBattleGraphicsResidency.Capture(saved.ModuleSha256, lifecycle.Capture());
            battle.NativeGraphicsResidencyUnavailable = null;
            nativeCompletedGraphicsEvent = presentation.Event;
            battle.Presentation = null;
            AdvanceEvent();
            return;
        }
        var entry = PcBattleGraphicsResidency.Capture(saved.ModuleSha256, lifecycle.CaptureEffectEntry());
        battle.NativeGraphicsResidency = entry;
        battle.NativeGraphicsResidencyUnavailable = null;
        battle.Presentation = null;
        if(request.GohanReaction is {Rage:false})
        {
            // EE returns directly through9C57. The journal supplies the real
            // once-only Ki debit, progress/cards and post-action records.
            nativeCompletedGraphicsEvent=presentation.Event;
            AdvanceEvent();
            return;
        }
        BeginBattlePresentationEffect(entry);
    }

    internal byte[]? RenderNativeSelection()
    {
        if (State.Battle is not { Presentation.NativeHeader: { } saved } battle) return null;
        if (!ReferenceEquals(saved, nativeHeaderPictureState))
        {
            var request = NativePresentationRequest(battle, battle.Presentation.Event, saved);
            nativeHeaderFullRaster = null;
            if (request.PhysicalEntry is not null)
            {
                nativeHeaderPicture = RenderNativePhysicalEntry(saved, request);
            }
            else
            {
                var lifecycle = RestoreNativeSelection(saved, request);
                var captionLayout=request.Action==41?new PcPurpleCometCaptionLayout(Content.ResolveNativeBattleGraphics(saved.ModuleSha256).Data):null;
                if(captionLayout is not null)lifecycle.CaptionTileLayout=captionLayout.Arrange;
                lifecycle.CaptureFullRaster = true;
                lifecycle.FullRasterHeight = PcBattleUiRenderer.Height;
                var drawing = lifecycle.Advance(saved.Confirm, saved.Cancel, render: true).Drawing;
                nativeHeaderPicture = drawing.Pixels;
                nativeHeaderFullRaster = drawing.FullRaster;
                var module = Content.ResolveNativeBattleGraphics(saved.ModuleSha256);
                nativeHeaderCaption = new EffectBattleCaptionLayer(module.Data).Render(captionLayout?.DisplayMemory(lifecycle.Memory)??lifecycle.Memory);
            }
            nativeHeaderPictureState = saved;
        }
        return nativeHeaderPicture?.ToArray();
    }

    public byte[]? RenderNativeSelectionCaption()
    {
        _ = RenderNativeSelection();
        return State.Battle?.Presentation?.NativeHeader is null ? null : nativeHeaderCaption?.ToArray();
    }

    private void LoseNativeGraphicsResidency(string reason)
    {
        if (State.Battle is not { } battle) return;
        battle.NativeGraphicsResidency = null;
        battle.NativeGraphicsResidencyUnavailable = reason;
        NativeGraphicsUnavailableReason = reason;
    }

    private PcBattleGraphicsResidency? PrepareNativeImmediateEntry(PcBattleState battle)
    {
        if (battle.NativeSkills?.GetValueOrDefault(battle.EventCursor) is not { OwnsGraphicsEntry: true } request ||
            request.Header is not null ||
            (request.Group is null || request.Action == 0) && request.HelperSupport is null && !NappaFinaleRequest(request) ||
            Content.NativeBattleGraphics is not { } module || Data.NativeBattleGraphics is not { } asset)
            return null;
        if (battle.NativeGraphicsResidencyUnavailable is not null) return null;
        var retained = battle.NativeGraphicsResidency?.Graphics();
        var memory = retained?.CreateMemory();
        var input = request.Input(memory is null ? unchecked((ushort)State.Ticks) : (ushort)memory.ReadWord(0x4F),
            memory is null ? FrameCounter : (ushort)memory.ReadWord(0x51));
        var resident = retained ?? EffectBattleEntryInitializer.Initialize(module.Data, input);
        var initialized = request.HelperSupport is null && !NappaFinaleRequest(request)
            ? EffectOrdinarySkillInitializer.InitializeGrouped(module.Data, input, resident)
            : EffectOrdinarySkillInitializer.Initialize(module.Data, input, resident);
        var player = module.CreatePlayer(new EffectActorAnimationSeed(initialized.Memory.Bytes.Span),
            initialized.Video, NativeSelectionCallbacks(module));
        player.ApplyWrites(resident.SettingsWrites());
        player.ApplyWrites(initialized.PpuWrites);
        return PcBattleGraphicsResidency.Capture(asset.Sha256, player.CaptureResidency());
    }

    private void PrepareNativeGraphicsShadow(PcBattleState battle, PcBattlePresentation presentation,
        PcBattleGraphicsResidency? entry)
    {
        if (entry is null || presentation.NativeSkill is not null ||
            battle.NativeSkills?.GetValueOrDefault(presentation.Event) is not { } request)
            return;
        var module = Content.ResolveNativeBattleGraphics(entry.ModuleSha256);
        var build = PcNativeSelectedSkillMovie.PrepareInitialized(module, request, entry.Graphics(),
            NativeSelectedPreparationFrames);
        fullRasterEntry = entry;
        fullRasterRequest = request;
        fullRasterMovie = build.Movie;
        presentation.NativeGraphics = new(entry,
            build.Movie is { } movie ? PcBattleGraphicsResidency.Capture(entry.ModuleSha256, movie.FinalGraphicsResidency) : null,
            build.Movie?.Frames ?? 0, build.UnavailableReason);
    }

    private static bool NativeGroupCaption(PcBattleState battle, int index)
        => (uint)index < battle.Events.Count &&
           battle.Events[index] is { Kind: PcBattleEventKind.GroupAttack } header &&
           battle.NativeSkills?.GetValueOrDefault(index + 1) is
               { OwnsGraphicsEntry: true, Group: { Ordinal: 0 } group } request &&
           group.HeaderEvent == index && request.Action == header.Action &&
           request.EnemyAttacks == header.EnemyActor &&
           header.Actor == (request.EnemyAttacks ? request.Enemy : request.Player);

    private void CommitNativeGraphicsPresentation(PcBattleState battle, PcBattlePresentation presentation)
    {
        if (NativeGroupCaption(battle,presentation.Event) ||
            battle.Events[presentation.Event].Kind == PcBattleEventKind.StatusSkipped &&
                battle.NativeSkills?.GetValueOrDefault(presentation.Event)?.StatusSkipped!=true) return;
        if (CompleteNativePowerRestored(battle, presentation)) return;
        if (presentation.NativeSkill is not null)
        {
            var movie = ActiveNativeSelectedSkill()!;
            if (NativeMovieRequestsSceneChange(movie))
            {
                LoseNativeGraphicsResidency(NativeSceneChangeReason);
                return;
            }
            var module = presentation.NativeSkill.ModuleSha256;
            battle.NativeGraphicsResidency = PcBattleGraphicsResidency.Capture(module, movie.FinalGraphicsResidency);
            battle.NativeGraphicsResidencyUnavailable = null;
            ApplyNativeKaiokenGraphics(battle,presentation);
            return;
        }
        if (presentation.NativeGraphics is { Exit: { } final })
        {
            if (final.Memory[0x24] >= 128)
            {
                LoseNativeGraphicsResidency(NativeSceneChangeReason);
                return;
            }
            battle.NativeGraphicsResidency = final.OwnedCopy();
            battle.NativeGraphicsResidencyUnavailable = null;
        }
        else if (battle.NativeGraphicsResidency is not null)
            LoseNativeGraphicsResidency(presentation.NativeGraphics?.UnavailableReason ??
                "The intervening presentation has no captured native graphics exit.");
        ApplyNativeKaiokenGraphics(battle,presentation);
    }

    private void CompleteNativeActionGraphics(int eventIndex)
    {
        var battle = State.Battle!;
        if (battle.NativeActionCompletions?.GetValueOrDefault(eventIndex) is not { } completion ||
            battle.NativeGraphicsResidency is not { } resident) return;
        var request = battle.NativeSkills?.Where(pair => pair.Key >= completion.FirstEvent && pair.Key <= completion.LastEvent)
            .OrderBy(pair => pair.Key).Select(pair => pair.Value).FirstOrDefault();
        if (request is null)
        {
            if (completion.FirstEvent == completion.LastEvent &&
                battle.Events[eventIndex].Kind == PcBattleEventKind.StatusSkipped)
            {
                battle.NativeGraphicsResidency = PcBattleGraphicsResidency.Capture(resident.ModuleSha256,
                    EffectBattleVisualCompletion.SkippedAction(resident.Graphics(),
                        completion.Party.Select(row => new EffectSelectedSkillRecord(row.Index,row.Formation,row.Record)),
                        completion.Enemies.Select(row => new EffectSelectedSkillRecord(row.Index,row.Formation,row.Record)),
                        completion.AttackSeed,completion.DefenseSeed));
                return;
            }
            LoseNativeGraphicsResidency("The action has no captured native graphics entry.");
            return;
        }
        var final = resident.Graphics();
        var memory = final.CreateMemory();
        memory.WriteWord(0x2F, completion.AttackSeed);
        memory.WriteWord(0x31, completion.DefenseSeed);
        // 9C57 copies the now-active C36 byte to previous-active1EE only
        // after this player's entire selected action and nested contacts.
        if (request.Header?.Kaioken is not null && !request.EnemyAttacks)
            memory.WriteByte(0x1EE,memory.ReadByte(0xC36));
        final = new(memory.Bytes.Span, final.CreateVideo(), final.CopyScreens(), final.CopyTiles());
        var after = completion.After(request);
        var completed = request.Header is { SuperSaiyan: true }
            ? EffectBattleVisualCompletion.SuperSaiyan(final,
                after.Party.Single(row => row.Index == completion.Actor))
            : EffectBattleVisualCompletion.Ordinary(final, after);
        if (request.MoonSupport is not null) completed = EffectMoonSupport.CompleteAction(completed);
        battle.NativeGraphicsResidency = PcBattleGraphicsResidency.Capture(resident.ModuleSha256, completed);
    }

    private static void ValidateNativeSelectionPresentation(PcGameData data, PcSave state)
    {
        var battle = state.Battle!;
        var presentation = battle.Presentation!;
        var saved = presentation.NativeHeader!;
        if (presentation.Event != battle.EventCursor || (uint)presentation.Event >= battle.Events.Count ||
            presentation.Frame != 0 || presentation.Frames != 1 || saved.Steps < 0 ||
            presentation.SkillClip is not null || presentation.MotionClip is not null ||
            presentation.SuperSaiyanTrack is not null || presentation.NativeSkill is not null ||
            presentation.NativeGraphics is not null || presentation.PoseTimeline ||
            presentation.PalettePhase is not null || presentation.EffectPalettePhase is not null ||
            presentation.CompletionClockResetApplied || presentation.ConfirmedGates != 0 ||
            NativePresentationRequest(battle, presentation.Event, saved) is not { } request ||
            request.Header is null && request.PhysicalEntry is null ||
            request.Header is not null && request.PhysicalEntry is not null ||
            saved.SharedZoom is not null && request.PhysicalEntry is null ||
            request.Identity() != saved.RequestSha256 || saved.ModuleSha256 != saved.Current.ModuleSha256 ||
            presentation.PlayerIdentity != NativeSelectedPlayerIdentity(request) ||
            presentation.EnemyIdentity != request.Enemies.Single(row => row.Index == request.Enemy).Record.CardId ||
            presentation.EnemyAttacks != request.EnemyAttacks || state.Dialogue is not null ||
            battle.RewardReceipt is not null || battle.ScouterScan is not null)
            throw new InvalidDataException("Invalid saved native selection header.");
        _ = saved.Current.Graphics();
    }
}
