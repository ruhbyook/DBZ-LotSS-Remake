namespace DbzLotss.RemakeCore.Rendering;

public enum ContentRenderCommandKind
{
    EffectStarted,
    OperationSkipped,
    SpriteRequested,
    SoundRequested,
    WaitRequested,
    HpChanged,
    KiChanged,
    StatChanged,
    StatusApplied,
    StatusCleared,
    FlagSet,
    FlagCleared
}
