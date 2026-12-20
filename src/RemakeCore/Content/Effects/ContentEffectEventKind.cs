namespace DbzLotss.RemakeCore.Content.Effects;

public enum ContentEffectEventKind
{
    EffectTriggered,
    OperationSkipped,
    HpChanged,
    KiChanged,
    StatChanged,
    StatusApplied,
    StatusCleared,
    FlagSet,
    FlagCleared,
    GlobalFlagSet,
    GlobalFlagCleared,
    GlobalCounterIncremented,
    SpriteRequested,
    SoundRequested,
    WaitRequested
}
