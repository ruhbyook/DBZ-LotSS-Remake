using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

// The connected 05:825D..82C2 interval. Later frame helpers and uploads are separate.
public sealed class OriginalBattleObjectPass
{
    private readonly EffectVmMemory memory;
    private readonly OriginalHitMarkerAnimation markers;
    private readonly OriginalObjectAnimation objects;
    private readonly OriginalTimedObjectAnimation timed;
    private readonly OriginalActorDisplay actors;
    private readonly OriginalActorPalettePulse palettes;
    private readonly OriginalBackgroundAnimation backgrounds;
    private readonly OriginalActorShadows shadows;
    private readonly OriginalAuxiliaryActorAnimation auxiliary;
    private readonly OriginalBattleTransition transition;
    private readonly OriginalBattleHud hud;
    private readonly OriginalBattleCamera camera;
    private readonly OriginalBattleStateDispatch stateDispatch;

    public OriginalBattleObjectPass(OriginalEffectData data, OriginalBattleGraphics graphics, EffectVmMemory memory, OriginalDivisionRegisters? division = null)
    {
        this.memory = memory ?? throw new ArgumentNullException(nameof(memory));
        markers = new(data, memory); objects = new(data, memory); timed = new(data, memory);
        actors = new(data, graphics, memory); palettes = new(data, memory);
        backgrounds = new(data, memory);
        shadows = new(data, memory); auxiliary = new(memory);
        transition = new(data, memory);
        hud = new(data, memory);
        camera = new(memory);
        stateDispatch = new(data, memory, division);
    }

    // Ends at 05:8300, before hardware scanline waiting. Unmapped active state handlers remain explicit errors.
    public OriginalDrawingStatePassTick ExecuteDrawingThroughState()
    {
        var previous = ExecuteDrawingThroughCamera();
        var state = previous.Previous.Previous.FrameGate.SkipRemainingUpdates ? null : stateDispatch.ExecuteTick();
        return new(previous, state, previous.PpuWrites.Concat(state?.PpuWrites ?? []).ToArray());
    }

    // Ends before the battle-state dispatcher at 05:82FC, or on the skip path at 05:8300.
    public OriginalDrawingCameraPassTick ExecuteDrawingThroughCamera()
    {
        var previous = ExecuteDrawingThroughHud();
        var update = previous.Previous.FrameGate.SkipRemainingUpdates ? null : camera.ExecuteTick();
        return new(previous, update, previous.Previous.PpuWrites.Concat(update?.PpuWrites ?? []).ToArray());
    }

    // The skipped path stops at 05:8300; the normal path stops before camera update at 05:82F8.
    public OriginalDrawingHudPassTick ExecuteDrawingThroughHud()
    {
        var previous = ExecuteDrawingAndTransition();
        return new(previous, previous.FrameGate.SkipRemainingUpdates ? null : hud.ExecuteTick());
    }

    public OriginalDrawingTransitionPassTick ExecuteDrawingAndTransition()
    {
        var drawing = ExecuteDrawingPass();
        var gate = transition.ExecuteFrameGate();
        var writes = drawing.ObjectBackgrounds.PpuWrites.Concat(gate.Transition?.PpuWrites ?? []).ToArray();
        return new(drawing, gate, writes);
    }

    // Ends at 05:82E4, before the frame-state and camera/actor update gates.
    public OriginalBattleDrawingPassTick ExecuteDrawingPass()
    {
        var previous = ExecuteWithBackgrounds();
        var sideSprites = objects.ExecuteTick(8) + objects.ExecuteTick(16);
        var shadowSprites = shadows.ExecuteTick();
        return new(previous, sideSprites, shadowSprites, auxiliary.ExecuteTick());
    }

    // Extends the interval through 05:82CE; the later side-group/shadow helpers are not included.
    public OriginalObjectBackgroundPassTick ExecuteWithBackgrounds()
    {
        var objects = ExecuteTick();
        var first = backgrounds.ExecuteTick(0);
        var second = backgrounds.ExecuteTick(0x10);
        return new(objects, [first, second], objects.PpuWrites.Concat(first.PpuWrites).Concat(second.PpuWrites).ToArray());
    }

    public OriginalBattleObjectPassTick ExecuteTick()
    {
        var markerSprites = markers.ExecuteTick();
        var groupSprites = objects.ExecuteTick(0);
        var timedSprites = timed.ExecuteTick();
        var calls = new List<OriginalActorLaneDisplay>();
        var writes = new List<OriginalPpuWrite>();
        void Draw(int lane)
        {
            var result = actors.ExecuteDisplayAndFade(lane);
            calls.Add(new(lane, result)); writes.AddRange(result.Display.PpuWrites);
        }
        Draw(0);
        var next = memory.ReadByte(0x14E8) == 2 ? 4 : 2;
        // Preserve the original re-read at each branch, including the backward branch after lane 4.
        for (var iterations = 0; ; iterations++)
        {
            if (iterations >= 16) throw new InvalidDataException("Actor lane ordering failed to terminate.");
            if (next == 2)
            {
                if (memory.ReadByte(0x1D6) < 0x80) Draw(2);
                next = memory.ReadByte(0x14E8) == 2 ? 6 : 4;
            }
            else if (next == 4)
            {
                Draw(4); next = memory.ReadByte(0x14E8) == 2 ? 2 : 6;
            }
            else { Draw(6); break; }
        }
        var paletteUpdates = palettes.ExecuteTick();
        return new(markerSprites, groupSprites, timedSprites, calls, paletteUpdates, writes);
    }
}

public sealed record OriginalActorLaneDisplay(int Lane, OriginalActorDisplayAndFadeTick Result);
public sealed record OriginalBattleObjectPassTick(int MarkerSprites, int GroupSprites, int TimedSprites,
    IReadOnlyList<OriginalActorLaneDisplay> Actors, int PaletteUpdates, IReadOnlyList<OriginalPpuWrite> PpuWrites);
public sealed record OriginalObjectBackgroundPassTick(OriginalBattleObjectPassTick Objects,
    IReadOnlyList<OriginalBackgroundTick> Backgrounds, IReadOnlyList<OriginalPpuWrite> PpuWrites);
public sealed record OriginalBattleDrawingPassTick(OriginalObjectBackgroundPassTick ObjectBackgrounds,
    int SideSprites, int ShadowSprites, OriginalAuxiliaryActorTick Auxiliary);
public sealed record OriginalDrawingTransitionPassTick(OriginalBattleDrawingPassTick Drawing,
    OriginalBattleFrameGateTick FrameGate, IReadOnlyList<OriginalPpuWrite> PpuWrites);
public sealed record OriginalDrawingHudPassTick(OriginalDrawingTransitionPassTick Previous, OriginalBattleHudTick? Hud);
public sealed record OriginalDrawingCameraPassTick(OriginalDrawingHudPassTick Previous,
    OriginalBattleCameraTick? Camera, IReadOnlyList<OriginalPpuWrite> PpuWrites);
public sealed record OriginalDrawingStatePassTick(OriginalDrawingCameraPassTick Previous,
    OriginalBattleStateTick? State, IReadOnlyList<OriginalPpuWrite> PpuWrites);
