namespace DbzLotss.RemakeCore.Content.Effects;

public sealed record EffectBattleSelectionFrame(EffectBattleDrawingFrame Drawing,
    EffectCaptionGate? CaptionGate, bool EffectReady, bool SuperSaiyan);

// The graphics part of Selection.Finish ->872A ->8887 ->894A.
// The caller supplies the actual selected rows, result and message decision.
public sealed class EffectBattleSelectionLifecycle
{
    private readonly IEffectGraphicsData data;
    private readonly EffectGraphicsProgramProvider programs;
    private readonly EffectOrdinarySkillInput input;
    private readonly EffectBattleSelectionHeader header;
    private readonly EffectBattleFramePlayer player;
    private readonly EffectBattleMessages messages;
    private readonly EffectBattleHud hud;
    private readonly EffectBattleTransition transition;
    public EffectVmMemory Memory => player.Memory;
    public EffectVideoMemory Video => player.Video;
    public int FullRasterHeight { get => player.FullRasterHeight; set => player.FullRasterHeight = value; }
    public IEffectGraphicsData? InterfaceData { get => player.InterfaceData; set => player.InterfaceData = value; }
    public Func<ReadOnlyMemory<byte>,ReadOnlyMemory<ushort>,ushort[]>? CaptionTileLayout {get=>player.CaptionTileLayout;set=>player.CaptionTileLayout=value;}
    public bool CaptureFullRaster
    {
        get => player.CaptureFullRaster;
        set => player.CaptureFullRaster = value;
    }
    public bool EffectReady { get; private set; }

    public EffectBattleSelectionLifecycle(EffectGraphicsProgramProvider programs,
        IEffectGraphicsData data, EffectOrdinarySkillInput input,
        EffectBattleGraphicsResidency residency, EffectBattleSelectionHeader header,
        IEffectActorAnimationCallbacks callbacks, Action<byte>? sound = null,
        Action<EffectCaptionGate>? messageEvent = null)
        : this(programs, data, input, residency, header, callbacks, sound, messageEvent, false)
    {
    }

    private EffectBattleSelectionLifecycle(EffectGraphicsProgramProvider programs,
        IEffectGraphicsData data, EffectOrdinarySkillInput input,
        EffectBattleGraphicsResidency residency, EffectBattleSelectionHeader header,
        IEffectActorAnimationCallbacks callbacks, Action<byte>? sound,
        Action<EffectCaptionGate>? messageEvent, bool restoring)
    {
        ArgumentNullException.ThrowIfNull(programs);
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(residency);
        ArgumentNullException.ThrowIfNull(header);
        ArgumentNullException.ThrowIfNull(callbacks);
        if (!header.SuperSaiyan && !EffectOrdinarySkillInitializer.Supports(input) &&
            !EffectOrdinarySkillInitializer.SupportsMoon(input) &&
            !EffectOrdinarySkillInitializer.SupportsPhysical(input) &&
            !EffectOrdinarySkillInitializer.SupportsGrouped(input) &&
            !(EffectOrdinarySkillInitializer.SupportsImmediate(input) &&
              (input.Action == 64 || header.Kaioken is not null || input.DefenseBoost is not null || input.PowerBoost is not null)))
            throw new NotSupportedException("This selection uses its specialized source entry.");
        this.data = data;
        this.programs = programs;
        this.input = input;
        this.header = header;
        var memory = residency.CreateMemory();
        var video = residency.CreateVideo();
        if (!restoring)
        {
            // Drain the previous final tick before selection copies can
            // overwrite its resident transfer sources.
            new EffectVideoTransfers(data, memory, video).ExecuteBlankingUpload();
            var supportEnemy = input.MoonSupport is null ? null : memory.Bytes.Slice(0x1440, 32).ToArray();
            if (input.MoonSupport is null)
            {
                if (memory.ReadByte(0x1D6) < 0x80)
                {
                    memory.WriteByte(0x17E0, memory.ReadByte(0x17E0) ^ 1);
                    memory.WriteByte(0x17E4, memory.ReadByte(0x17E4) ^ 1);
                }
                memory.WriteByte(0x14FC, memory.ReadByte(0x14FD));
                memory.WriteByte(0x14FD, 0x80);
            }
            EffectBattleSelectionState.BindRows(memory, input);
            if (supportEnemy is not null)
                for (var offset = 0; offset < supportEnemy.Length; offset++)
                    memory.WriteByte(0x1440 + offset, supportEnemy[offset]);
            input.HelperSupport?.Prepare(memory);
            header.Write(memory);
            input.GohanReaction?.Prepare(data,memory);
            input.MoonSupport?.PrepareSelection(data, memory);
            EffectBattleSelectionState.FinishSelection(data, memory);
            if (input.StatusSkipped)
                new EffectBattleVisualScript(data,memory).StartSelected(0x55);
            if (input.EscapeAttempt)
                new EffectBattleVisualScript(data,memory).StartSelected(0x5E);
            if (input.HelperSupport?.Actor.Snapshot.CardId == 9)
            {
                memory.WriteByte(0xB6,2);
                new EffectBattleVisualScript(data,memory).StartSelected(0x42);
            }
        }
        var actors = new EffectActorAnimation(programs, data,
            new EffectActorAnimationSeed(memory.Bytes.Span), callbacks);
        player = new(actors, data, video) { SourceFrameCommit = true };
        player.ApplyWrites(residency.SettingsWrites());
        messages = new(data, Memory, sound: cue =>
        {
            EffectSoundQueue.Enqueue(Memory, cue);
            sound?.Invoke(cue);
        }, messageEvent: messageEvent);
        hud = new(data, Memory);
        transition = new(data, Memory);
        EffectReady = restoring && (Memory.ReadByte(0xAB) is 5 or 0x1A);
    }

    public static EffectBattleSelectionLifecycle Restore(EffectGraphicsProgramProvider programs,
        IEffectGraphicsData data, EffectOrdinarySkillInput input,
        EffectBattleGraphicsResidency current, EffectBattleSelectionHeader header,
        IEffectActorAnimationCallbacks callbacks, Action<byte>? sound = null,
        Action<EffectCaptionGate>? messageEvent = null)
        => new(programs, data, input, current, header, callbacks, sound, messageEvent, true);

    public EffectBattleSelectionFrame Advance(byte confirm = 0, byte cancel = 0, bool render = true)
    {
        if (EffectReady) throw new InvalidOperationException("The selected effect is ready to begin.");
        messages.SetInput(confirm, cancel);
        messages.ExecuteTick();
        var drawing = player.DrawOnly(render, BeforeCamera);
        if (!drawing.SkipRemainingUpdates) ExecuteHeaderState();
        AdvanceClocks();
        if (EffectReady)
        {
            // 894A runs after drawing. Its tier5/portrait queue reaches VRAM
            // on the following NMI, before first-effect body loading can
            // reuse its resident transfer source.
            player.ApplyWrites(new EffectVideoTransfers(data, Memory, Video)
                .ExecuteBlankingUpload().RegisterWrites);
        }
        player.CommitFrame();
        return new(drawing, messages.PendingGate, EffectReady, header.SuperSaiyan);
    }

    private bool BeforeCamera()
    {
        var gate = transition.ExecuteFrameGate();
        if (gate.Transition is { } update)
        {
            player.ApplyWrites(update.PpuWrites);
            // 9A74's completed arena restore queues the fixed OBJ tiles in
            // 7F:0000. The next NMI consumes them before actor decompression
            // reuses that same buffer on the following drawing boundary.
            if (update.State >= 0x8C)
                player.ApplyWrites(new EffectVideoTransfers(data, Memory, Video)
                    .ExecuteBlankingUpload().RegisterWrites);
        }
        if (gate.SkipRemainingUpdates) return true;
        hud.ExecuteTick();
        return false;
    }

    private void ExecuteHeaderState()
    {
        // 05:8873 ->90CC: EA is a timed first-turn notice, followed by
        // selection82. It neither runs actor programs nor resolves an attack.
        if (header.VisualId == 0xEA && Memory.ReadByte(0xAB) == 0x15)
        {
            if (Memory.ReadByte(0x71B) != 0) return;
            Memory.WriteWord(0x14E4, 0); Memory.WriteByte(0xAB, 0x82);
            EffectReady = true;
            return;
        }
        if (input.GohanReaction is {} waitingReaction && Memory.ReadByte(0xAB)==0x12)
        {
            if(Memory.ReadByte(0x71B)!=0)return;
            if(!waitingReaction.Rage){EffectReady=true;return;}
            // 05:8DAE resumes8887 directly, retaining these portraits and HUD.
            Memory.WriteByte(0xAB,3);
            StartSelectedEffect();
            return;
        }
        if (Memory.ReadByte(0xAB) == 4)
        {
            EnterOrdinaryWhenReady();
            return;
        }
        var subphase = Memory.ReadByte(0xAC);
        Memory.WriteByte(0xAC, subphase + 1);
        if (subphase == 0)
        {
            // 00:993D waits for the pending uploads before01:C987 reuses
            // descriptors800/808. Drawing may just have queued both bodies.
            UploadPendingInterfaceGraphics();
            var transient = Memory.ReadWord(0x14E4) == 0x42;
            if (transient) Memory.WriteByte(0x1420, 0xFE);
            new EffectBattlePortrait(data, Memory).RefreshLeft();
            // Preserve the requested portrait before actor decompression reuses9000.
            UploadPendingInterfaceGraphics();
            if (Memory.ReadByte(0x1420) == 0xFE) Memory.WriteByte(0x1420, 9);
            return;
        }
        if (subphase == 1)
        {
            UploadPendingInterfaceGraphics();
            new EffectBattlePortrait(data, Memory).RefreshRight();
            // Preserve the requested portrait before actor decompression reuses9000.
            UploadPendingInterfaceGraphics();
            return;
        }
        if (subphase == 2)
        {
            new EffectBattleSelectionHud(data, Memory).Draw();
            new EffectBattleActorSetup(data, Memory).ResetScroll();
            if(input.GohanReaction is {} reaction)
            {
                Memory.WriteByte(0xB6,3);
                new EffectBattleVisualScript(data,Memory).StartSelected(reaction.VisualId);
                Memory.WriteByte(0xAC,0);Memory.WriteByte(0xAB,0x12);
                return;
            }
            if (header.VisualId == 0xEA)
            {
                Memory.WriteByte(0xB6, 3); Memory.WriteByte(0xAB, 0x15); Memory.WriteByte(0xAC, 0);
                new EffectBattleVisualScript(data, Memory).StartSelected(0xEA);
                return;
            }
            if (header.SuperSaiyan) EnterSuperSaiyan();
            if (input.StatusSkipped)
            {
                Memory.WriteByte(0x14C7,Memory.ReadByte(0x14C7)|8);
                Memory.WriteByte(0xB6,(Memory.ReadByte(0x14C2)&1)+3);
                Memory.WriteByte(0x1427,2);Memory.WriteByte(0x1467,2);
                player.ApplyWrites(new EffectBattleSetup(Memory).Start(0x15));
                new EffectBattleVisualScript(data,Memory).StartSelected(0x55);
                Memory.WriteByte(0xAC,0);Memory.WriteByte(0xAB,5);
                EffectReady=true;
            }
            if (input.EscapeAttempt)
            {
                Memory.WriteByte(0xB6,4);
                Memory.WriteWord(0x17DF,0);
                Memory.WriteByte(0xB0,0);
                player.ApplyWrites(new EffectBattleSetup(Memory).Start(0x16));
                Memory.WriteByte(0x1427,2);
                Memory.WriteByte(0x1467,2);
                new EffectBattleVisualScript(data,Memory).StartSelected(0x5E);
                Memory.WriteByte(0xAC,0);
                Memory.WriteByte(0xAB,5);
                EffectReady=true;
            }
            if (input.HelperSupport?.Actor.Snapshot.CardId == 9)
            {
                // 05:872A subphase2 ->87Dx, Gohan's special message42 entry.
                player.ApplyWrites(new EffectBattleSetup(Memory).Start(0x5C));
                Memory.WriteByte(0x1427,2);
                Memory.WriteByte(0x1467,2);
                Memory.WriteByte(0xB0,0);
                new EffectActorPalette(data,Memory).LoadPalette(0x1400);
                new EffectBattleVisualScript(data,Memory).StartSelected(0x42);
                Memory.WriteByte(0xAC,0);
                Memory.WriteByte(0xAB,5);
                EffectReady=true;
            }
            return;
        }

        StartSelectedEffect();
    }

    private void UploadPendingInterfaceGraphics()
    {
        if (player.InterfaceData is not null)
            player.ApplyWrites(new EffectVideoTransfers(data, Memory, Video)
                .ExecuteBlankingUpload().RegisterWrites);
    }

    private void StartSelectedEffect()
    {
        var forced = data.ReadByte(0x058205);
        if (forced != 0xFF)
        {
            player.ApplyWrites(new EffectBattleSetup(Memory).Start(forced));
        }
        else
        {
            // SelectEffect is a graphics-only read of the captured records
            // and private RNG words. It never advances either RNG stream.
            player.ApplyWrites(new EffectBattleVisualSelector(data, Memory).SelectEffect());
            var selected = Memory.ReadByte(0xB7);
            if (selected is not (0x5A or 0x6B) && selected < 0x70 && input.Action != 0)
                player.ApplyWrites(new EffectBattleSetup(Memory).Start(input.Effect));
        }
        Memory.WriteByte(0xB6, 2);
        new EffectBattleVisualScript(data, Memory).StartSelected(header.VisualId);
        Memory.WriteByte(0xAC, 0);
        Memory.WriteByte(0xAB, (Memory.ReadByte(0xAB) & 127) + 1);
        if (input.HelperSupport?.Actor.Snapshot.CardId == 83)
        {
            // 05:8887's6B branch keeps the refreshed portraits and cancels
            // the ordinary action-name wait before entering894A.
            Memory.WriteByte(0x1427,2);Memory.WriteByte(0x1467,2);
            Memory.WriteByte(0x1421,0x80);Memory.WriteWord(0x726,0xFFFF);
            Memory.WriteByte(0x71B,0);Memory.WriteByte(0xB0,0);
        }
        // 05:8887 starts the name, then immediately enters the captured result
        // for Ki groups. It does not wait for894A or load ordinary tier5.
        if ((Memory.ReadByte(0x14C7) & 0x44) == 0x44 ||
            Memory.ReadByte(0xB7) is 0x44 or 0x4B or 0x52 or 0x5F ||
            Memory.ReadByte(0xB7) == 0x5A && input.MoonSupport is not null) EnterImmediate();
    }

    private void EnterImmediate()
    {
        // The caller already owns899C's actual result. This entry does not
        // wait for the action-name timer and does not load ordinary tier5.
        EffectBattleSelectionState.ApplyObservedResult(Memory,input.Result);
        input.DefenseBoost?.Apply(data, Memory);
        input.PowerBoost?.Initialize(Memory);
        var setup = new EffectBattleActorSetup(data,Memory);
        setup.ResetScroll();
        Memory.WriteByte(0xB0,0x10);
        setup.InitializeActors();
        Memory.WriteByte(0x1429,0);
        Memory.WriteByte(0x1469,0);
        Memory.WriteByte(0x1427,2);
        Memory.WriteByte(0x1467,2);
        Memory.WriteWord(0x726,0xFFFF);
        Memory.WriteByte(0xB6,(Memory.ReadByte(0x14C2)&1)+3);
        Memory.WriteByte(0xAB,Memory.ReadByte(0xAB)+1);
        EffectReady = true;
    }

    private void EnterOrdinaryWhenReady()
    {
        if (Memory.ReadByte(0xB7) < 0x20)
        {
            // 05:894A calls05:9488 for physical entries. Message completion
            // is71B==0, independently of the ordinary skill countdown.
            if (Memory.ReadByte(0x71B) != 0) return;
        }
        else
        {
            var timer = Memory.ReadWord(0x726);
            if (timer != 0xFFFF)
            {
                if (timer != 1) return;
                Memory.WriteWord(0x726, 0xFFFF);
            }
        }
        // 05:899C's real result and post-calculation private seeds are typed
        // input. They are applied after the header, without a second roll.
        EffectBattleSelectionState.ApplyObservedResult(Memory, input.Result);
        input.BodySwitch?.Apply(Memory);
        var setup = new EffectBattleActorSetup(data, Memory);
        setup.ResetScroll();
        setup.InitializeActors();
        var effect = Memory.ReadByte(0xB7);
        if (effect is >= 0x20 and < 0x70)
        {
            if (effect == 0x6B) Memory.WriteByte(0xB0, 0);
            Memory.WriteByte(0x1427, 2);
            Memory.WriteByte(0x1467, 2);
        }
        else
        {
            Memory.WriteByte(0xB6, Memory.ReadByte(0x14C2) & 1);
        }
        Memory.WriteByte(0x1541, 2);
        player.ApplyWrites(new EffectImpactAnimation(data, Memory).StartTierGraphics(5));
        if (input.SpiritBombCharge is not null && input.Effect == 0x59) Memory.WriteByte(0xB6, 3);
        Memory.WriteByte(0xAB, Memory.ReadByte(0xAB) + 1);
        EffectReady = true;
    }

    private void EnterSuperSaiyan()
    {
        // 05:8772 branches before8887's ordinary action-name wait. The
        // current enemy fade and loaded header artwork remain resident.
        player.ApplyWrites(new EffectBattleSetup(Memory).Start(0x68));
        Memory.WriteByte(0x1429, 0);
        Memory.WriteByte(0x1427, 2);
        Memory.WriteByte(0x1467, 2);
        Memory.WriteByte(0xC37, 0);
        Memory.WriteByte(0xC36, 0);
        Memory.WriteByte(0x1EE, 0);
        Memory.WriteByte(0xAB, 0x1A);
        Memory.WriteByte(0xAC, 0);
        EffectReady = true;
    }

    private void AdvanceClocks()
    {
        Memory.WriteWord(0x4F, Memory.ReadWord(0x4F) + 1);
        Memory.WriteWord(0x51, Memory.ReadWord(0x51) + 1);
    }

    public EffectBattleGraphicsResidency CaptureEffectEntry()
    {
        if (!EffectReady) throw new InvalidOperationException("The source header has not completed.");
        return player.CaptureResidency();
    }

    public EffectBattleGraphicsResidency Capture() => player.CaptureResidency();

    public EffectBattleFramePlayer CreateEffectPlayer(IEffectActorAnimationCallbacks callbacks)
    {
        var entry = CaptureEffectEntry();
        var actors = new EffectActorAnimation(programs, data,
            new EffectActorAnimationSeed(entry.CreateMemory().Bytes.Span), callbacks);
        var effect = new EffectBattleFramePlayer(actors, data, entry.CreateVideo());
        effect.ApplyWrites(entry.SettingsWrites());
        return effect;
    }
}
