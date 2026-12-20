using System.Text.Json;
using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeRuntime;

public sealed record PcNativeBattleGraphicsAssets(string Format, EffectGraphicsProgramData Programs,
    EffectGraphicsResource[] Resources, EffectGraphicsReplacement[] Replacements)
{
    public const string CurrentFormat = "lotss-native-battle-graphics-1";
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public EffectCameraRasterData? CameraRasters { get; init; }
}

public sealed class PcNativeBattleGraphics
{
    private readonly EffectGraphicsProgramProvider programs;
    public EffectGraphicsData Data { get; }
    public EffectActorGraphics Actors { get; }
    internal IEffectGraphicsData InterfaceData { get; set; } = null!;

    public PcNativeBattleGraphics(PcNativeBattleGraphicsAssets assets)
    {
        ArgumentNullException.ThrowIfNull(assets);
        if (assets.Format != PcNativeBattleGraphicsAssets.CurrentFormat)
            throw new InvalidDataException("Unsupported native battle graphics format.");
        assets.CameraRasters?.Validate();
        Data = new EffectGraphicsData(assets.Resources, assets.Replacements) { CameraRasters = assets.CameraRasters };
        Actors = new EffectActorGraphics(Data);
        InterfaceData = Data;
        programs = new EffectGraphicsProgramProvider(assets.Programs);
    }

    public static PcNativeBattleGraphics Load(ReadOnlySpan<byte> assets)
        => new(JsonSerializer.Deserialize<PcNativeBattleGraphicsAssets>(assets)
            ?? throw new InvalidDataException("Missing native battle graphics data."));

    public EffectBattleFramePlayer CreatePlayer(EffectActorAnimationSeed seed, EffectVideoMemory video,
        IEffectActorAnimationCallbacks callbacks)
        => new(CreateAnimation(seed, callbacks), Data, video) { InterfaceData = InterfaceData };

    public EffectBattleSelectionLifecycle CreateSelection(EffectOrdinarySkillInput input,
        EffectBattleGraphicsResidency residency, EffectBattleSelectionHeader header,
        IEffectActorAnimationCallbacks callbacks, Action<byte>? sound = null)
        => new(programs, Data, input, residency, header, callbacks, sound) { InterfaceData = InterfaceData };

    public EffectBattleSelectionLifecycle RestoreSelection(EffectOrdinarySkillInput input,
        EffectBattleGraphicsResidency current, EffectBattleSelectionHeader header,
        IEffectActorAnimationCallbacks callbacks, Action<byte>? sound = null)
    {
        var lifecycle = EffectBattleSelectionLifecycle.Restore(programs, Data, input, current, header, callbacks, sound);
        lifecycle.InterfaceData = InterfaceData;
        return lifecycle;
    }

    public EffectBattlePhysicalContinuationLifecycle CreatePhysicalContinuation(
        EffectOrdinarySkillInput input, EffectBattleGraphicsResidency residency,
        EffectPhysicalContinuationEntry entry, IEffectActorAnimationCallbacks callbacks,
        Action<byte>? sound = null)
        => new(programs, Data, input, residency, entry, callbacks, sound) { InterfaceData = InterfaceData };

    public EffectBattlePhysicalContinuationLifecycle RestorePhysicalContinuation(
        EffectOrdinarySkillInput input, EffectBattleGraphicsResidency current,
        EffectPhysicalContinuationEntry entry, IEffectActorAnimationCallbacks callbacks,
        Action<byte>? sound = null)
    {
        var lifecycle = EffectBattlePhysicalContinuationLifecycle.Restore(programs, Data, input, current, entry, callbacks, sound);
        lifecycle.InterfaceData = InterfaceData;
        return lifecycle;
    }

    public EffectBattleSharedZoom CreateSharedZoom(EffectBattleGraphicsResidency previous,
        byte soundProgram, Action<byte>? sound = null)
        => new(InterfaceData, SharedZoomGraphics(previous), soundProgram, sound)
        { RenderHeight = PcBattleUiRenderer.Height };

    public EffectBattleSharedZoom RestoreSharedZoom(EffectSharedZoomCheckpoint current,
        Action<byte>? sound = null)
    {
        var zoom = EffectBattleSharedZoom.Restore(InterfaceData,
            current with { Graphics = SharedZoomGraphics(current.Graphics) }, sound);
        zoom.RenderHeight = PcBattleUiRenderer.Height;
        return zoom;
    }

    private static EffectBattleGraphicsResidency SharedZoomGraphics(EffectBattleGraphicsResidency previous)
    {
        var memory = previous.CreateMemory();
        // Earlier private battle seeds omitted inherited screen brightness.
        if (memory.ReadByte(0x29) != 0 || memory.ReadByte(0x716) != 0) return previous;
        memory.WriteByte(0x29, 15);
        return new(memory.Bytes.Span, previous.CreateVideo(), previous.CopyScreens(), previous.CopyTiles());
    }

    public EffectSharedZoomReturn ReturnSharedZoom(EffectSharedZoomCheckpoint completed,
        byte musicEcho) => EffectBattleSharedZoomReturn.Initialize(InterfaceData, completed, musicEcho);

    public EffectKiTrainingPresentation CreateKiTraining(EffectBattleGraphicsResidency graphics,
        Action<byte>? sound = null) => new(programs, Data, graphics, sound);

    public EffectActorAnimation CreateAnimation(EffectActorAnimationSeed seed, IEffectActorAnimationCallbacks callbacks)
        => new(programs, Data, seed, callbacks);
}
