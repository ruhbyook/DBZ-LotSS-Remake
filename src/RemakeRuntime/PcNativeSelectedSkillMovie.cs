using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeRuntime;

public sealed record PcNativeSelectedSkillBuild(PcNativeSelectedSkillMovie? Movie,
    string? UnavailableReason, EffectTextRequest? RequiredText = null)
{
    public EffectCaptionGate? RequiredCaption { get; init; }
}

// A private native graphics execution. Only typed result snapshots enter it.
// Its replay never receives a PcSession or live BattleRecord instance.
public sealed class PcNativeSelectedSkillMovie
{
    private sealed class TextRequired(EffectTextRequest? request, EffectCaptionGate gate)
        : NotSupportedException($"Native battle caption requires {gate.Kind} ({gate.Value}).")
    {
        public EffectTextRequest? Request { get; } = request;
        public EffectCaptionGate Gate { get; } = gate;
    }

    private sealed class CaptionPlayer(EffectBattleFramePlayer player,
        EffectBattleMessages messages, Func<EffectTextRequest?> latestText, IEffectGraphicsData data, PcPurpleCometCaptionLayout? captionLayout,
        ushort? selectionVisual, Func<bool> copyApplied, bool enemyCopy,
        Func<PcNativeBodySwitchDisplay?> bodySwitchDisplay, EffectBattleResultCaptionTail? resultTail, Func<PcNativeMoonDisplay?> moonDisplay,
        bool includeZoomSetupFrame, bool includeImpactClearFrame, bool pursuit,
        PcNativeBattleGraphics module, Action<int> sound,
        Func<EffectBattleGraphicsResidency, CaptionPlayer> resume)
    {
        private EffectBattleCaptionLayer? captionLayer;
        private CaptionPlayer? continuation;
        private EffectBattleSharedZoom? zoom;
        private EffectBattleFrame? pendingImpactClear;
        private int frameOffset;
        private bool pursuitIntroStarted = !pursuit || player.Memory.ReadByte(0xAC)!=0;
        public int FrameIndex => frameOffset + (continuation?.FrameIndex ?? zoom?.Frames ?? player.FrameIndex);
        public byte[]? CaptionPixels { get; private set; }
        public PcNativeCopyDisplay? CopyDisplay { get; private set; }
        public PcNativeBodySwitchDisplay? BodySwitchDisplay { get; private set; }
        public int LeftPortraitIdentity { get; private set; }
        public PcNativeMoonDisplay? MoonDisplay { get; private set; }
        public bool CopyApplied => continuation?.CopyApplied ?? copyApplied();
        public EffectBattleGraphicsResidency CaptureResidency()
            => continuation?.CaptureResidency() ?? zoom?.Capture().Graphics ?? player.CaptureResidency();

        public EffectBattleFrame Advance(bool render)
        {
            if (continuation is not null)
            {
                var next = continuation.Advance(render);
                CaptionPixels = continuation.CaptionPixels;
                CopyDisplay = continuation.CopyDisplay;
                BodySwitchDisplay = continuation.BodySwitchDisplay;
                LeftPortraitIdentity = continuation.LeftPortraitIdentity;
                MoonDisplay = continuation.MoonDisplay;
                return next with { Index = frameOffset + next.Index };
            }
            if (pendingImpactClear is { } cleared)
            {
                pendingImpactClear = null;
                frameOffset++;
                return FinishFrame(cleared);
            }
            if (player.SourceFrameCommit && player.Memory.ReadByte(0x24) >= 128)
            {
                if (player.Memory.ReadByte(0x24) != 0x8C ||
                    !(player.Memory.ReadByte(0x121C) == 0x82 ||
                      player.Memory.ReadByte(0x121C) is >= 4 and <= 6) ||
                    player.Memory.ReadByte(0x15E8) != 2)
                    throw new NotSupportedException("This effect requires its specialized scene-change owner.");
                if (zoom is null)
                {
                    frameOffset += player.FrameIndex;
                    zoom = module.CreateSharedZoom(player.CaptureResidency(), 2, cue => sound(cue));
                    if (includeZoomSetupFrame && player.Memory.ReadByte(0x121C) is >= 4 and <= 6)
                    {
                        // 04:8674 finishes scene setup with forced blank still
                        // enabled. The following scene tick clears it.
                        var blankIndex = frameOffset++;
                        byte[]? blank = null;
                        if (render)
                        {
                            blank = new byte[256 * PcBattleUiRenderer.Height * 4];
                            for (var offset = 3; offset < blank.Length; offset += 4) blank[offset] = 255;
                        }
                        CaptionPixels = null;
                        var waiting = new EffectActorUpdateTick(new(null, 0, 0, true), null, null, null, []);
                        return new(blankIndex, render ? new byte[256 * 128 * 4] : null, false,
                            new EffectMode0Frame([]), waiting, waiting)
                            { FullRaster = blank is null ? null : new(blank, null) };
                    }
                }
                var cutin = zoom.Advance(render);
                CaptionPixels = null;
                EffectBattleRaster? full = null;
                byte[]? arena = null;
                if (cutin.Pixels is { } pixels)
                {
                    full = new(pixels, null);
                    arena = new byte[256 * 128 * 4];
                    pixels.AsSpan(40 * 256 * 4, 127 * 256 * 4).CopyTo(arena);
                }
                var idle = new EffectActorUpdateTick(new(null, 0, 0, true), null, null, null, []);
                var cutinFrame = new EffectBattleFrame(frameOffset + cutin.Index, arena, false,
                    new EffectMode0Frame([]), idle, idle) { FullRaster = full };
                if (cutin.Completed)
                {
                    var returned = module.ReturnSharedZoom(zoom.Capture(), (byte)zoom.Memory.ReadByte(0x15DB));
                    foreach (var cue in returned.Sounds) sound(cue);
                    frameOffset += zoom.Frames;
                    continuation = resume(returned.Graphics);
                    zoom = null;
                }
                return cutinFrame;
            }
            if (messages.PendingGate is { } gate &&
                !(gate.Kind == EffectCaptionGateKind.ExternalTimer && selectionVisual is { } name &&
                  player.Memory.ReadWord(0x14E4) == name && player.Memory.ReadWord(0x726) == 0xFFFF) &&
                !(resultTail is { Started: false } && gate.Kind == EffectCaptionGateKind.Confirmation &&
                  selectionVisual is { } passiveName && gate.VisualId == passiveName &&
                  player.Memory.ReadWord(0x14E4) == passiveName) &&
                !(pursuit && (!pursuitIntroStarted || gate.VisualId==0xED &&
                    gate.Kind is EffectCaptionGateKind.Confirmation or EffectCaptionGateKind.ExternalTimer)))
                throw new TextRequired(latestText(), gate);
            // The new power-up tail follows the observed drawing/message/NMI
            // order. Earlier saved result owners retain their original order.
            var lateMessage = resultTail is { Started: true, MessageAfterDrawing: true };
            if (!lateMessage) messages.ExecuteTick();
            if (render)
            {
                // The source observes caption tiles after the message tick and
                // drawing/upload, before either actor update can launch4F/65.
                // Arena drawing does not write3000..37FF, so this small image
                // captures that same boundary without cloning private WRAM.
                BodySwitchDisplay = bodySwitchDisplay();
                LeftPortraitIdentity = player.Memory.ReadByte(0xD01);
                MoonDisplay = moonDisplay();
                var active = enemyCopy ? 0x1440 : 0x1400;
                CopyDisplay = copyApplied() ? new(
                    player.Memory.ReadByte(active + 1), player.Memory.ReadWord(active + 3),
                    player.Memory.ReadWord(active + 10), player.Memory.ReadLong(active + 7)) : null;
                CaptionPixels = latestText() is null ? null :
                    (captionLayer ??= new(data)).Render(captionLayout?.DisplayMemory(player.Memory)??player.Memory);
            }
            if (!pursuitIntroStarted)
            {
                // 05:8D3A starts ED after drawing and before either actor update.
                var drawing=player.DrawOnly(render,BeforePursuitCamera);
                if (!drawing.SkipRemainingUpdates)
                {
                    new EffectBattleVisualScript(data,player.Memory).StartSelected(0xED);
                    player.Memory.WriteByte(0xB6,3);
                    player.Memory.WriteByte(0xAC,1);
                    pursuitIntroStarted=true;
                }
                player.Memory.WriteWord(0x4F,player.Memory.ReadWord(0x4F)+1);
                player.Memory.WriteWord(0x51,player.Memory.ReadWord(0x51)+1);
                player.CommitFrame();
                var idle=new EffectActorUpdateTick(new(null,0,0,true),null,null,null,[]);
                return new(frameOffset+drawing.Index,drawing.Pixels,false,drawing.Settings,idle,idle)
                    {FullRaster=drawing.FullRaster};
            }
            if (resultTail is { Started: true })
            {
                var tailFrame = resultTail.Advance(render, lateMessage ? messages.ExecuteTick : null);
                return tailFrame with { Index = frameOffset + tailFrame.Index };
            }
            var frame = player.Advance(render);
            if (includeImpactClearFrame && frame.ImpactClearFrame is { } clear)
            {
                var idle = new EffectActorUpdateTick(new(null, 0, 0, true), null, null, null, []);
                // Both pictures share one actor update. The offset counts
                // the additional display frame when the clear is consumed.
                pendingImpactClear = new(frame.Index, clear.Pixels, frame.Completed, clear.Settings, idle, idle)
                    { FullRaster = clear.FullRaster };
                return frame with { Index = frameOffset + frame.Index, Completed = false };
            }
            return FinishFrame(frame);
        }

        private bool BeforePursuitCamera()
        {
            var gate=new EffectBattleTransition(data,player.Memory).ExecuteFrameGate();
            if(gate.Transition is {} update)
            {
                player.ApplyWrites(update.PpuWrites);
                if(update.State>=0x8C)
                    player.ApplyWrites(new EffectVideoTransfers(data,player.Memory,player.Video)
                        .ExecuteBlankingUpload().RegisterWrites);
            }
            if(gate.SkipRemainingUpdates)return true;
            new EffectBattleHud(data,player.Memory).ExecuteTick();
            return false;
        }

        private EffectBattleFrame FinishFrame(EffectBattleFrame frame)
        {
            frame = frame with { Index = frameOffset + frame.Index };
            if (frame.Completed && resultTail is not null)
            {
                // Source89B8 replaces the passive action-name confirmation
                // at real actor readiness. No input is supplied to that name.
                resultTail.Begin();
                return frame with { Completed = false };
            }
            return frame;
        }
    }

    private readonly PcNativeBattleGraphics module;
    private readonly PcNativeSelectedSkillRequest request;
    private readonly ushort clock4F;
    private readonly ushort clock51;
    private readonly bool sourceFrameCommit;
    private readonly EffectBattleGraphicsResidency? initializedEntry;
    private CaptionPlayer? reader;
    private byte[]? lastPixels;
    private EffectBattleRaster? lastFullRaster;
    private int lastFrame = -1;

    private PcNativeSelectedSkillMovie(PcNativeBattleGraphics module, PcNativeSelectedSkillRequest request,
        ushort clock4F, ushort clock51, int frames, PcMotionCue[] cues,
        EffectBattleGraphicsResidency? initializedEntry, EffectBattleGraphicsResidency finalGraphics, bool sourceFrameCommit)
    {
        this.module = module;
        this.request = request;
        this.clock4F = clock4F;
        this.clock51 = clock51;
        this.initializedEntry = initializedEntry;
        this.sourceFrameCommit = sourceFrameCommit;
        FinalGraphicsResidency = finalGraphics;
        Frames = frames;
        Cues = Array.AsReadOnly(cues);
        CueKey = cues.Length == 0 ? null : PcBattleAudioPlayback.Key(frames, cues);
    }

    public EffectBattleGraphicsResidency FinalGraphicsResidency { get; }
    public int Frames { get; }
    public IReadOnlyList<PcMotionCue> Cues { get; }
    public string? CueKey { get; }

    // The caller selects the finite preparation budget, using its qualified
    // ordinary-program bound. Exhaustion returns to the existing fallback.
    public static PcNativeSelectedSkillBuild Prepare(PcNativeBattleGraphics module,
        PcNativeSelectedSkillRequest request, ushort clock4F, ushort clock51, int frameBudget)
        => PrepareCore(module, request, clock4F, clock51, frameBudget, null, false);

    public static PcNativeSelectedSkillBuild PrepareInitialized(PcNativeBattleGraphics module,
        PcNativeSelectedSkillRequest request, EffectBattleGraphicsResidency entry, int frameBudget, bool sourceFrameCommit = false)
    {
        ArgumentNullException.ThrowIfNull(entry);
        var memory = entry.CreateMemory();
        return PrepareCore(module, request, (ushort)memory.ReadWord(0x4F),
            (ushort)memory.ReadWord(0x51), frameBudget, entry, sourceFrameCommit);
    }

    private static PcNativeSelectedSkillBuild PrepareCore(PcNativeBattleGraphics module,
        PcNativeSelectedSkillRequest request, ushort clock4F, ushort clock51, int frameBudget,
        EffectBattleGraphicsResidency? initializedEntry, bool sourceFrameCommit)
    {
        ArgumentNullException.ThrowIfNull(module);
        ArgumentNullException.ThrowIfNull(request);
        if (frameBudget < 1) throw new ArgumentOutOfRangeException(nameof(frameBudget));
        request = request.OwnedCopy();
        var frame = 0;
        var cues = new List<PcMotionCue>();
        try
        {
            var player = Create(module, request, clock4F, clock51,
                sound => cues.Add(new(frame, sound)), initializedEntry, sourceFrameCommit);
            for (; frame < frameBudget; frame++)
            {
                var drawing = player.Advance(render: false);
                if (!drawing.Completed) continue;
                if (request.Copy is not null && !player.CopyApplied)
                    throw new InvalidDataException("Copy completed without its captured source transition.");
                var final = player.CaptureResidency();
                request.BodySwitch?.ValidatePrivateFinal(final.CreateMemory());
                var movie = new PcNativeSelectedSkillMovie(module, request, clock4F, clock51,
                    frame + 1, cues.ToArray(), initializedEntry, final, sourceFrameCommit);
                return new(movie, null);
            }
            return new(null, "The native graphics program exceeded the qualified preparation budget.");
        }
        catch (TextRequired exception)
        {
            return new(null, exception.Message, exception.Request) { RequiredCaption = exception.Gate };
        }
        catch (NotSupportedException exception)
        {
            return new(null, exception.Message);
        }
        catch (InvalidDataException exception) when (exception.Message.StartsWith("Missing native graphics resource ", StringComparison.Ordinal))
        {
            return new(null, exception.Message);
        }
    }

    private static CaptionPlayer Create(PcNativeBattleGraphics module,
        PcNativeSelectedSkillRequest request, ushort clock4F, ushort clock51, Action<int> sound,
        EffectBattleGraphicsResidency? initializedEntry, bool sourceFrameCommit)
    {
        var input = request.Input(clock4F, clock51);
        EffectOrdinarySkillState? initial = null;
        EffectVmMemory memory;
        EffectVideoMemory video;
        if (initializedEntry is null)
        {
            if (request.PhysicalEntry is not null || request.ProjectileReturn is not null || request.MoonSupport is not null)
                throw new NotSupportedException("The continuation requires its preceding graphics and owned source entry.");
            initial = request.Action == 0 && request.Group is not null
                ? EffectOrdinarySkillInitializer.InitializePhysical(module.Data, input)
                : request.Group is null
                ? EffectOrdinarySkillInitializer.Initialize(module.Data, input)
                : EffectOrdinarySkillInitializer.InitializeGrouped(module.Data, input);
            memory = initial.Memory;
            video = initial.Video;
        }
        else
        {
            memory = initializedEntry.CreateMemory();
            video = initializedEntry.CreateVideo();
        }
        memory.WriteByte(0x1D0, request.CaptionSpeed);
        EffectTextRequest? latestText = initializedEntry is not null && memory.ReadByte(0x71B) >= 0x80
            ? new((ushort)memory.ReadWord(0x14E4), false,
                (ushort)memory.ReadWord(0x738), (byte)memory.ReadByte(0x73A),
                (ushort)memory.ReadWord(0x72C), (byte)memory.ReadByte(0x71B),
                (ushort)memory.ReadWord(0x726), (byte)memory.ReadByte(0x1640),
                (byte)memory.ReadByte(0x1642), (byte)memory.ReadByte(0x1644),
                memory.Bytes.Slice(0x1610, 32).ToArray()) : null;
        var copyCount = 0;
        var callbacks = new EffectActorPresentationServices(module.Data,
            text => latestText = text,
            cue => sound(cue.Sound),
            source =>
            {
                if (request.Copy is not { } copy)
                    throw new InvalidDataException("An uncaptured Copy transition was requested.");
                copy.ValidateSource(source);
                if (++copyCount != 1) throw new InvalidDataException("Copy staged more than once.");
            },
            initializedEntry is null && request.BodySwitch is null
                ? _ => throw new NotSupportedException("Portrait-changing skills require their existing specialized presentation owner.")
                : null);
        var player = module.CreatePlayer(new EffectActorAnimationSeed(memory.Bytes.Span)
            { LegacyBodySwitchTiming = input.BodySwitch?.LegacyTiming == true,
                PreserveBodySwitchCasterAppearance = request.BodySwitch is not null }, video, callbacks);
        // The first isolated movie modules predate the interface-object pass.
        // Their saved clocks and graphics remain valid without portrait tables.
        if (initializedEntry is null && !module.Data.TryReadByte(0x02A264, out _))
            player.InterfaceData = null;
        if (initializedEntry is not null) player.ApplyWrites(initializedEntry.SettingsWrites());
        if (initial is not null) player.ApplyWrites(initial.PpuWrites);
        // The actor constructor clones the initializer memory. Text drawing
        // must use that same owned checkpoint as subsequent actor commands.
        player.CaptureFullRaster = true;
        player.UseDrawingScreenForUpperRows = initializedEntry is null && !sourceFrameCommit;
        player.FullRasterHeight = PcBattleUiRenderer.Height;
        player.UpdateBattleHud = true;
        player.SourceFrameCommit = sourceFrameCommit;
        if(request.Action==0)player.ObjectTileLayout=memory=>PcCleanRushSpriteLayout.Capture(module,memory);
        var captionLayout=request.Action==41?new PcPurpleCometCaptionLayout(module.Data):null;
        if(captionLayout is not null)player.CaptionTileLayout=captionLayout.Arrange;
        var messages = new EffectBattleMessages(module.Data, player.Memory,
            sound: id => callbacks.DispatchSound(player.Memory, id));
        return new(player, messages, () => latestText, module.Data, captionLayout,
            initializedEntry is null ? null : request.Header is { SuperSaiyan: false } header
                ? header.VisualId : request.PhysicalEntry?.Input().VisualId ?? request.ProjectileReturn?.Input().VisualId,
            () => copyCount != 0, request.EnemyAttacks,
            () => request.BodySwitch is null ? null : PcNativeBodySwitchDisplay.Capture(player.Memory),
            input.BodySwitch?.CreateResultTail(module.Data, player) ??
            input.DefenseBoost?.CreateResultTail(module.Data, player) ?? input.PowerBoost?.CreateResultTail(module.Data, player) ?? input.MoonSupport?.CreateResultTail(module.Data, player) ??
                (input.StatusSkipped ? new EffectBattleResultCaptionTail(player,_=>{}) : null),
            () => request.MoonSupport is null ? null : PcNativeMoonDisplay.Capture(player.Memory),
            request.IncludeZoomSetupFrame, request.IncludeImpactClearFrame,
            request.PhysicalEntry?.Kind==EffectPhysicalContinuationKind.Pursuit, module, sound, next => Create(module, request,
                (ushort)next.CreateMemory().ReadWord(0x4F), (ushort)next.CreateMemory().ReadWord(0x51),
                sound, next, sourceFrameCommit));
    }

    public byte[] Render(int frame)
    {
        if ((uint)frame >= Frames) throw new ArgumentOutOfRangeException(nameof(frame));
        if (lastFrame == frame) return lastPixels!.ToArray();
        if (reader is null || frame < lastFrame)
        {
            // Private replay advances the same caption tiles, timer and queue
            // as preparation. Interactive gates retain their explicit owner.
            reader = Create(module, request, clock4F, clock51, _ => { }, initializedEntry, sourceFrameCommit);
            lastFrame = -1;
            lastPixels = null;
            lastFullRaster = null;
        }
        while (lastFrame < frame)
        {
            // A cleared-impact picture retains its preceding drawing pass.
            // Materialize that predecessor when a seek lands on the clear.
            var render = reader.FrameIndex == frame ||
                request.IncludeImpactClearFrame && reader.FrameIndex + 1 == frame;
            var next = reader.Advance(render);
            lastFrame = next.Index;
            if (next.Pixels is not null) lastPixels = next.Pixels;
            if (next.FullRaster is not null) lastFullRaster = next.FullRaster;
            if (next.Completed != (next.Index == Frames - 1))
                throw new InvalidDataException("Native selected-skill completion changed during replay.");
        }
        return lastPixels!.ToArray();
    }

    public EffectBattleRaster RenderFull(int frame)
    {
        _ = Render(frame);
        var raster = lastFullRaster ?? throw new InvalidDataException("Missing native full battle raster.");
        return raster with { Pixels = raster.Pixels.ToArray() };
    }

    // Same144x48 HUD rectangle as the existing SuperSaiyan caption owner.
    // No font resources are read for a movie that never requests a caption.
    public byte[]? RenderCaption(int frame)
    {
        _ = Render(frame);
        return reader!.CaptionPixels?.ToArray();
    }

    internal PcNativeCopyDisplay? CopyDisplay(int frame)
    {
        _ = Render(frame);
        return reader!.CopyDisplay;
    }

    internal PcNativeBodySwitchDisplay? BodySwitchDisplay(int frame)
    {
        _ = Render(frame);
        return reader!.BodySwitchDisplay;
    }

    internal int LeftPortraitIdentity(int frame)
    {
        _ = Render(frame);
        return reader!.LeftPortraitIdentity;
    }

    internal PcNativeMoonDisplay? MoonDisplay(int frame)
    {
        _ = Render(frame);
        return reader!.MoonDisplay;
    }

    public PcNativeSelectedSkillPlayback Checkpoint(string moduleSha256)
        => new(moduleSha256, request.Identity(), clock4F, clock51, Frames, CueKey)
        {
            SourceFrameCommit = sourceFrameCommit,
            InitializedEntrySha256 = initializedEntry is null ? null
                : PcBattleGraphicsResidency.Capture(moduleSha256, initializedEntry).Identity()
        };

    public void ValidateCheckpoint(PcNativeSelectedSkillPlayback saved, string moduleSha256)
    {
        if ((saved with { ReleaseClip = null, Audio = null, ComponentAudioRun = null }) != Checkpoint(moduleSha256))
            throw new InvalidDataException("Saved native selected-skill playback differs from its typed input.");
    }

    public string AudioAvailability(PcAudioBank bank, bool ownsRelease = false)
    {
        if (CueKey is null) return "Silent";
        if (!bank.Contains(CueKey)) return "UnavailableCue";
        var clip = bank.Clip(CueKey);
        var sceneSamples = checked((int)((long)Frames * PcAudioBank.SampleRate / 60));
        if (clip.LoopStart is not null || clip.LoopEnd is not null || clip.Frames < sceneSamples)
            return "UnavailableFiniteClock";
        // The first native fallback connects existing finite phrases whose
        // audible part completes during the movie. Existing static owners
        // continue to handle their qualified overlapping release tails.
        if (!ownsRelease && clip.Samples.AsSpan(sceneSamples * 2).IndexOfAnyExcept((short)0) >= 0)
            return "UnavailableReleaseMetadata";
        return "Available";
    }
}
