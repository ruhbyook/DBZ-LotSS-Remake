using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeRuntime;

public sealed record PcNativeSharedZoomState(EffectMode7View View, int Frames, ushort EntryClock51);

public sealed partial class PcSession
{
    private bool TryBeginNativePhysicalEntry(PcBattleState battle)
    {
        if (battle.NativeSkills?.GetValueOrDefault(battle.EventCursor) is not { PhysicalEntry: { } physical } request ||
            Content.NativeBattleGraphics is not { } module || Data.NativeBattleGraphics is not { } asset)
            return false;
        if (battle.NativeGraphicsResidency is not { } current)
        {
            NativeGraphicsUnavailableReason = battle.NativeGraphicsResidencyUnavailable ??
                "The physical continuation has no completed preceding graphics entry.";
            return false;
        }
        var resident = current.Graphics();
        var memory = resident.CreateMemory();
        var clock4F = (ushort)memory.ReadWord(0x4F);
        var clock51 = (ushort)memory.ReadWord(0x51);
        memory.WriteByte(0x1D0, request.CaptionSpeed);
        resident = new(memory.Bytes.Span, resident.CreateVideo(), resident.CopyScreens(), resident.CopyTiles());
        var input = request.Input(clock4F, clock51);
        try
        {
            var sounds = new List<byte>();
            var lifecycle = module.CreatePhysicalContinuation(input, resident, physical.Input(),
                NativeSelectionCallbacks(module, sounds.Add), sounds.Add);
            var saved = new PcNativeHeaderPlayback(asset.Sha256, request.Identity(),
                PcBattleGraphicsResidency.Capture(asset.Sha256, lifecycle.Capture()), clock4F, clock51);
            if (lifecycle.PendingAuxiliaryRequest is not null)
                saved = BeginNativeSharedZoom(module, saved, sounds);
            battle.Presentation = new()
            {
                Event = battle.EventCursor, Frame = 0, Frames = 1,
                PlayerIdentity = request.Party.Single(row => row.Index == request.Player).Record.CardId,
                EnemyIdentity = request.Enemies.Single(row => row.Index == request.Enemy).Record.CardId,
                EnemyAttacks = request.EnemyAttacks, NativeHeader = saved
            };
            RegisterNativeSelectionSounds(sounds);
            if (saved.SharedZoom is null && lifecycle.EffectReady)
                FinishNativePhysicalEntry(battle, saved, lifecycle.CaptureEffectEntry(), lifecycle.EffectCompletedAtEntry);
            return true;
        }
        catch (NotSupportedException error)
        {
            LoseNativeGraphicsResidency(error.Message);
            return false;
        }
    }

    private PcNativeHeaderPlayback BeginNativeSharedZoom(PcNativeBattleGraphics module,
        PcNativeHeaderPlayback saved, List<byte> sounds)
    {
        // PcNativeEffectAudioData validates its converted ordinary bank as2.
        // Older native modules use that same explicit component-bank default.
        var soundProgram = checked((byte)(Data.NativeEffectAudio?.Bank ?? 2));
        var zoom = module.CreateSharedZoom(saved.Current.Graphics(), soundProgram, sounds.Add);
        return SaveSharedZoom(saved, zoom.Capture());
    }

    private static PcNativeHeaderPlayback SaveSharedZoom(PcNativeHeaderPlayback saved,
        EffectSharedZoomCheckpoint current) => saved with
    {
        Current = PcBattleGraphicsResidency.Capture(saved.ModuleSha256, current.Graphics),
        SharedZoom = new(current.View, current.Frames, current.EntryClock51), Confirm = 0, Cancel = 0
    };

    private static EffectSharedZoomCheckpoint SharedZoomCheckpoint(PcNativeHeaderPlayback saved)
    {
        var zoom = saved.SharedZoom ?? throw new InvalidDataException("Native cut-in lost its saved state.");
        return new(saved.Current.Graphics(), zoom.View, zoom.Frames, zoom.EntryClock51);
    }

    private EffectBattlePhysicalContinuationLifecycle RestoreNativePhysicalEntry(PcNativeBattleGraphics module,
        PcNativeHeaderPlayback saved, PcNativeSelectedSkillRequest request, Action<byte>? sound = null)
        => module.RestorePhysicalContinuation(request.Input(saved.EntryClock4F, saved.EntryClock51),
            saved.Current.Graphics(), request.PhysicalEntry!.Input(), NativeSelectionCallbacks(module, sound), sound);

    private void TickNativePhysicalEntry(PcBattleState battle, PcBattlePresentation presentation)
    {
        var saved = presentation.NativeHeader!;
        var request = battle.NativeSkills![presentation.Event];
        var module = Content.ResolveNativeBattleGraphics(saved.ModuleSha256);
        var sounds = new List<byte>();
        if (saved.SharedZoom is not null)
        {
            var zoom = module.RestoreSharedZoom(SharedZoomCheckpoint(saved), sounds.Add);
            if (!zoom.Completed) zoom.Advance(render: false);
            if (!zoom.Completed)
            {
                presentation.NativeHeader = SaveSharedZoom(saved with { Steps = checked(saved.Steps + 1) }, zoom.Capture());
                RegisterNativeSelectionSounds(sounds);
                return;
            }
            var memory = zoom.Memory;
            var returned = module.ReturnSharedZoom(zoom.Capture(), (byte)memory.ReadByte(0x15DB));
            sounds.AddRange(returned.Sounds);
            saved = saved with
            {
                Current = PcBattleGraphicsResidency.Capture(saved.ModuleSha256, returned.Graphics),
                SharedZoom = null, Steps = checked(saved.Steps + 1), Confirm = 0, Cancel = 0
            };
            presentation.NativeHeader = saved;
            var resumed = RestoreNativePhysicalEntry(module, saved, request, sounds.Add);
            RegisterNativeSelectionSounds(sounds);
            if (!resumed.EffectReady)
                throw new InvalidDataException("The physical cut-in returned before its source entry was ready.");
            FinishNativePhysicalEntry(battle, saved, resumed.CaptureEffectEntry(), resumed.EffectCompletedAtEntry);
            return;
        }
        var lifecycle = RestoreNativePhysicalEntry(module, saved, request, sounds.Add);
        var frame = lifecycle.Advance(saved.Confirm, saved.Cancel, render: false);
        RegisterNativeSelectionSounds(sounds);
        if (frame.EffectReady)
        {
            FinishNativePhysicalEntry(battle, saved, lifecycle.CaptureEffectEntry(), frame.EffectCompletedAtEntry);
            return;
        }
        presentation.NativeHeader = saved with
        {
            Current = PcBattleGraphicsResidency.Capture(saved.ModuleSha256, lifecycle.Capture()),
            Steps = checked(saved.Steps + 1), Confirm = 0, Cancel = 0
        };
    }

    private void FinishNativePhysicalEntry(PcBattleState battle, PcNativeHeaderPlayback saved,
        EffectBattleGraphicsResidency entry, bool completed)
    {
        var previous = battle.Presentation!;
        battle.NativeGraphicsResidency = PcBattleGraphicsResidency.Capture(saved.ModuleSha256, entry);
        battle.NativeGraphicsResidencyUnavailable = null;
        battle.Presentation = null;
        if (completed)
        {
            // Readiness can close on the same frame as the counter message.
            // Its damage result still precedes the source turn completion.
            if (TryBeginNativeResult(battle, previous)) return;
            ResetFrameCounterLow((byte)((FrameCounter & 0xF9) | 2));
            nativeCompletedGraphicsEvent = battle.EventCursor;
            AdvanceEvent();
        }
        else
        {
            BeginBattlePresentationEffect(battle.NativeGraphicsResidency);
        }
    }

    private byte[] RenderNativePhysicalEntry(PcNativeHeaderPlayback saved, PcNativeSelectedSkillRequest request)
    {
        var module = Content.ResolveNativeBattleGraphics(saved.ModuleSha256);
        if (saved.SharedZoom is not null)
        {
            var zoom = module.RestoreSharedZoom(SharedZoomCheckpoint(saved));
            var pixels = zoom.Advance(render: true).Pixels!;
            nativeHeaderFullRaster = new(pixels, null);
            // The current battle view consumes the source arena rows. The
            // Core owner retains the complete224-row image for other hosts.
            nativeHeaderCaption = null;
            return pixels.AsSpan(PcBattleRenderer.FirstRow * PcBattleRenderer.Width * 4,
                PcBattleRenderer.Width * PcBattleRenderer.Height * 4).ToArray();
        }
        var lifecycle = RestoreNativePhysicalEntry(module, saved, request);
        lifecycle.CaptureFullRaster = true;
                lifecycle.FullRasterHeight = PcBattleUiRenderer.Height;
        var drawing = lifecycle.Advance(saved.Confirm, saved.Cancel, render: true).Drawing;
        nativeHeaderFullRaster = drawing.FullRaster;
        nativeHeaderCaption = new EffectBattleCaptionLayer(module.Data).Render(lifecycle.Memory);
        return drawing.Pixels!;
    }

    private static bool ValidateNativePhysicalHeader(PcContent content,
        PcNativeSelectedSkillRequest request, PcNativeHeaderPlayback saved)
    {
        if (request.PhysicalEntry is null)
        {
            if (saved.SharedZoom is not null) throw new InvalidDataException("Orphaned physical cut-in state.");
            return false;
        }
        if (request.Header is not null || request.Group is not null)
            throw new InvalidDataException("A physical continuation duplicated its selection header.");
        var module = content.ResolveNativeBattleGraphics(saved.ModuleSha256);
        if (saved.SharedZoom is not null)
        {
            if (request.PhysicalEntry.Kind is not (EffectPhysicalContinuationKind.FollowUp or EffectPhysicalContinuationKind.Pursuit))
                throw new InvalidDataException("A counter acquired a followup cut-in.");
            var zoom = module.RestoreSharedZoom(SharedZoomCheckpoint(saved));
            if (zoom.Completed)
                throw new InvalidDataException("A completed cut-in has not returned to its physical entry.");
        }
        else
        {
            var lifecycle = module.RestorePhysicalContinuation(request.Input(saved.EntryClock4F, saved.EntryClock51),
                saved.Current.Graphics(), request.PhysicalEntry.Input(), NativeSelectionCallbacks(module));
            if (lifecycle.EffectReady || lifecycle.PendingAuxiliaryRequest is not null)
                throw new InvalidDataException("A physical entry lost its pending header or owned cut-in.");
        }
        return true;
    }
}
