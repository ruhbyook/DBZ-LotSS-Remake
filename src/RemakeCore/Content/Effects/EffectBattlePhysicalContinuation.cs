namespace DbzLotss.RemakeCore.Content.Effects;

public enum EffectPhysicalContinuationKind { FollowUp, Counter, Pursuit }

public sealed record EffectPhysicalContinuationEntry(EffectPhysicalContinuationKind Kind, byte SourceMode14C2)
{
    public ushort VisualId => Kind == EffectPhysicalContinuationKind.Pursuit ? (ushort)0xED :
        Kind == EffectPhysicalContinuationKind.FollowUp ? (ushort)5 : (ushort)0x57;

    public bool Supports(EffectOrdinarySkillInput input)
    {
        if (input.Action != 0 || input.Effect >= 0x20 || input.Result.Staged == 2 ||
            (input.Result.FlowFlags & 0x44) != 0 || (SourceMode14C2 & 1) != (input.EnemyAttacks ? 1 : 0))
            return false;
        return Kind switch
        {
            EffectPhysicalContinuationKind.FollowUp => input.Effect == 0x12 && SourceMode14C2 is 8 or 9,
            EffectPhysicalContinuationKind.Counter => SourceMode14C2 is 2 or 3 or 10 or 11,
            EffectPhysicalContinuationKind.Pursuit => SourceMode14C2==0 && input.Effect==0x12 &&
                input.Result.FlowFlags==1 && input.Result.Result.HitCount==240,
            _ => false
        };
    }
}

public sealed record EffectPhysicalContinuationFrame(EffectBattleDrawingFrame Drawing,
    EffectCaptionGate? CaptionGate, bool EffectReady, bool EffectCompletedAtEntry);

public sealed record EffectPhysicalAuxiliaryRequest(byte Request, byte Class, byte Stage, byte Context);

// Source8AF1's ordinary follow-up,8BED's counter and8CCC's pursuit entry.
// The actual gameplay resolver supplies both the decision and its result.
public sealed class EffectBattlePhysicalContinuationLifecycle
{
    private readonly EffectGraphicsProgramProvider programs;
    private readonly IEffectGraphicsData data;
    private readonly EffectOrdinarySkillInput input;
    private readonly EffectPhysicalContinuationEntry entry;
    private readonly EffectBattleFramePlayer player;
    private readonly EffectBattleMessages messages;
    private readonly EffectBattleTransition transition;
    private readonly EffectBattleHud hud;

    public EffectVmMemory Memory => player.Memory;
    public EffectVideoMemory Video => player.Video;
    public int FullRasterHeight { get => player.FullRasterHeight; set => player.FullRasterHeight = value; }
    public IEffectGraphicsData? InterfaceData { get => player.InterfaceData; set => player.InterfaceData = value; }
    public bool CaptureFullRaster
    {
        get => player.CaptureFullRaster;
        set => player.CaptureFullRaster = value;
    }
    public bool EffectReady { get; private set; }
    public bool EffectCompletedAtEntry { get; private set; }
    public EffectPhysicalAuxiliaryRequest? PendingAuxiliaryRequest =>
        Memory.ReadByte(0x24) >= 128 && Memory.ReadByte(0x15E8) != 0 && Memory.ReadByte(0x121C) == 0x82
            ? new((byte)Memory.ReadByte(0x121B), (byte)Memory.ReadByte(0x121C),
                (byte)Memory.ReadByte(0x15E8), (byte)Memory.ReadByte(0x24)) : null;

    public EffectBattlePhysicalContinuationLifecycle(EffectGraphicsProgramProvider programs,
        IEffectGraphicsData data, EffectOrdinarySkillInput input,
        EffectBattleGraphicsResidency residency, EffectPhysicalContinuationEntry entry,
        IEffectActorAnimationCallbacks callbacks, Action<byte>? sound = null)
        : this(programs, data, input, residency, entry, callbacks, sound, false)
    {
    }

    private EffectBattlePhysicalContinuationLifecycle(EffectGraphicsProgramProvider programs,
        IEffectGraphicsData data, EffectOrdinarySkillInput input,
        EffectBattleGraphicsResidency residency, EffectPhysicalContinuationEntry entry,
        IEffectActorAnimationCallbacks callbacks, Action<byte>? sound, bool restoring)
    {
        ArgumentNullException.ThrowIfNull(programs);
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(residency);
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(callbacks);
        if (!entry.Supports(input)) throw new NotSupportedException("This continuation has a distinct source entry.");
        this.programs = programs;
        this.data = data;
        this.input = input;
        this.entry = entry;
        var memory = residency.CreateMemory();
        var video = residency.CreateVideo();
        if (!restoring)
        {
            if (memory.ReadByte(0x24) >= 128 && memory.ReadByte(0x121C) == 0x82 &&
                memory.ReadByte(0x15E8) != 0)
                throw new NotSupportedException("The preceding physical auxiliary scene has not returned to battle.");
            // Drain the prior frame's pending NMI before any continuation
            // loader reuses its retained transfer source.
            new EffectVideoTransfers(data, memory, video).ExecuteBlankingUpload();
            memory.WriteWord(0x4F, input.Environment.Clock4F);
            memory.WriteWord(0x51, input.Environment.Clock51);
            if (entry.Kind == EffectPhysicalContinuationKind.Counter)
            {
                // FollowupDecision's no-followup path enters phase9. The
                // first counter decision runs after its first drawing pass.
                memory.WriteByte(0xAB, 9);
                memory.WriteByte(0xAC, 0);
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
        });
        transition = new(data, Memory);
        hud = new(data, Memory);
        if (entry.Kind is EffectPhysicalContinuationKind.FollowUp or EffectPhysicalContinuationKind.Pursuit)
        {
            if (!restoring) BeginFollowUp();
            EffectReady = PendingAuxiliaryRequest is null;
        }
        else if (restoring && Memory.ReadByte(0xAB) == 10 && Memory.ReadByte(0xAC) != 0)
        {
            EffectReady = true;
            EffectCompletedAtEntry = (Memory.ReadByte(0xB8) & 0xC0) == 0xC0;
        }
    }

    public static EffectBattlePhysicalContinuationLifecycle Restore(EffectGraphicsProgramProvider programs,
        IEffectGraphicsData data, EffectOrdinarySkillInput input,
        EffectBattleGraphicsResidency current, EffectPhysicalContinuationEntry entry,
        IEffectActorAnimationCallbacks callbacks, Action<byte>? sound = null)
        => new(programs, data, input, current, entry, callbacks, sound, true);

    private void ApplyCapturedWorkingRows()
    {
        var left = input.Party.Single(row => row.Index == input.SelectedPlayerIndex);
        var right = input.Enemies.Single(row => row.Index == input.SelectedEnemyIndex);
        left.Write(Memory, 0x1400);
        right.Write(Memory, 0x1440);
        Memory.WriteWord(0x14C3, left.Index * 32);
        Memory.WriteWord(0x14C5, right.Formation * 32);
        Memory.WriteByte(0x14C2, entry.SourceMode14C2);
        Memory.WriteByte(0x14C7, input.Result.FlowFlags);
        Memory.WriteByte(0x14DF, input.Result.RepeatCount);
        Memory.WriteByte(0x14E8, input.Result.Staged);
        EffectBattleSelectionState.ApplyObservedResult(Memory, input.Result);
        // Persistent B00/E00 copyback belongs to real action completion.
        // Display records1420/1460 and all resident graphics remain owned.
    }

    private void BeginFollowUp()
    {
        // The20 flags word selects a projectile return with message3B.
        // Its existing specialized return owner keeps that distinct entry.
        if (entry.Kind==EffectPhysicalContinuationKind.FollowUp && Memory.ReadWord(0x1527) == 0x20)
            throw new NotSupportedException("This continuation retains its projectile-return entry.");
        ApplyCapturedWorkingRows();
        if ((data.ReadByte(0x0D8200 + (Memory.ReadByte(0x1401) & 127)) & 127) == 0 &&
            Memory.ReadByte(0xC36) >= 128)
            Memory.WriteByte(0x153B, 0x81);
        if (entry.Kind==EffectPhysicalContinuationKind.FollowUp)
        {
            new EffectBattleVisualScript(data, Memory).StartSelected(5);
            Memory.WriteByte(0xB6, 2);
        }
        var setup = new EffectBattleActorSetup(data, Memory);
        setup.ResetScroll();
        setup.InitializeActors();
        Memory.WriteByte(0x1427, 2);
        Memory.WriteByte(0x1467, 2);
        // 05:95C9 leaves the request bus unchanged for an FF identity row.
        var actor = (entry.SourceMode14C2 & 1) == 0 ? 0x1400 : 0x1440;
        var request = data.ReadByte(0x1D8C67 + (Memory.ReadByte(actor + 0x20) & 127));
        Memory.WriteByte(0, 0x82);
        if (request != 255)
        {
            Memory.WriteByte(0x121B, request);
            Memory.WriteByte(0x121C, 0x82);
            Memory.WriteByte(0x15E8, 1);
            Memory.WriteByte(0x121E, 4);
            Memory.WriteByte(0x24, 0x8C);
        }
        player.ApplyWrites(new EffectBattleSetup(Memory).Start(0x12));
        Memory.WriteByte(0xAC, 0);
        Memory.WriteByte(0xAB, 8);
        FlushEntryUpload();
    }

    public EffectPhysicalContinuationFrame Advance(byte confirm = 0, byte cancel = 0, bool render = true)
    {
        if (EffectReady) throw new InvalidOperationException("The continuation effect is ready to begin.");
        if (PendingAuxiliaryRequest is { } auxiliary)
            throw new NotSupportedException($"Physical continuation requires auxiliary request{auxiliary.Class:X2}/{auxiliary.Request:X2} and its owned battle return.");
        messages.SetInput(confirm, cancel);
        messages.ExecuteTick();
        var drawing = player.DrawOnly(render, BeforeCamera);
        var updateActors = !drawing.SkipRemainingUpdates && ExecuteCounterState();
        if (updateActors)
        {
            // 8C70 waits for the message after drawing, then runs both actor
            // updates in that same frame. Reuse the exact shared update tail.
            var update = player.UpdateDrawnFrame(drawing);
            EffectReady = true;
            EffectCompletedAtEntry = update.Completed;
        }
        else
        {
            Memory.WriteWord(0x4F, Memory.ReadWord(0x4F) + 1);
            Memory.WriteWord(0x51, Memory.ReadWord(0x51) + 1);
        }
        if (EffectReady) FlushEntryUpload();
        player.CommitFrame();
        return new(drawing, messages.PendingGate, EffectReady, EffectCompletedAtEntry);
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

    private bool ExecuteCounterState()
    {
        if (Memory.ReadByte(0xAB) == 10)
        {
            if (Memory.ReadByte(0x71B) != 0) return false;
            Memory.WriteByte(0xB6, entry.SourceMode14C2 & 1);
            Memory.WriteByte(0xAC, 1);
            return true;
        }
        var subphase = Memory.ReadByte(0xAC);
        if (subphase == 0)
        {
            ApplyCapturedWorkingRows();
            new EffectBattleVisualScript(data, Memory).StartSelected(0x57);
            Memory.WriteByte(0xB6, 2);
            Memory.WriteByte(0xAC, 1);
            if ((Memory.ReadByte(0x1420) | Memory.ReadByte(0x1460)) >= 128)
            {
                Memory.WriteByte(0x1429, 0x8F);
                Memory.WriteByte(0x1469, 0x8F);
                return false;
            }
            // Visible actors fall directly through8C29's subphase1 setup.
            subphase = 1;
        }
        if (subphase == 1)
        {
            Memory.WriteByte(0xAC, 2);
            Memory.WriteByte(0x1427, 2);
            Memory.WriteByte(0x1467, 2);
            Memory.WriteByte(0x14FC, 0x80);
            return false;
        }
        if ((Memory.ReadByte(0x1429) & 127) != 0) return false;
        player.ApplyWrites(new EffectBattleVisualSelector(data, Memory).SelectEffect());
        if (Memory.ReadByte(0xB7) != input.Effect)
            throw new InvalidDataException("Captured counter effect differs from its retained source selector.");
        if (Memory.ReadLong(0x1407) >= 10000 && Memory.ReadLong(0x1447) >= 10000)
        {
            Memory.WriteByte(0x1541, 2);
            player.ApplyWrites(new EffectImpactAnimation(data, Memory).StartTierGraphics(5));
        }
        var setup = new EffectBattleActorSetup(data, Memory);
        setup.ResetScroll();
        setup.InitializeActors();
        Memory.WriteByte(0x1429, 0);
        Memory.WriteByte(0x1469, 0);
        Memory.WriteByte(0xAC, 0);
        Memory.WriteByte(0xAB, 10);
        return false;
    }

    private void FlushEntryUpload()
        => player.ApplyWrites(new EffectVideoTransfers(data, Memory, Video).ExecuteBlankingUpload().RegisterWrites);

    public EffectBattleGraphicsResidency Capture() => player.CaptureResidency();

    public EffectBattleGraphicsResidency CaptureEffectEntry()
    {
        if (!EffectReady) throw new InvalidOperationException("The physical continuation entry is still active.");
        return Capture();
    }

    public EffectBattleFramePlayer CreateEffectPlayer(IEffectActorAnimationCallbacks callbacks)
    {
        if (EffectCompletedAtEntry) throw new InvalidOperationException("The source actor pair already completed.");
        var current = CaptureEffectEntry();
        var actors = new EffectActorAnimation(programs, data,
            new EffectActorAnimationSeed(current.CreateMemory().Bytes.Span), callbacks);
        var effect = new EffectBattleFramePlayer(actors, data, current.CreateVideo());
        effect.ApplyWrites(current.SettingsWrites());
        return effect;
    }
}
