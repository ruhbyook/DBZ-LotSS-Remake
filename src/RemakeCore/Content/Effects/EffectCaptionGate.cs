namespace DbzLotss.RemakeCore.Content.Effects;

public enum EffectCaptionGateKind
{
    Page,
    Confirmation,
    MessageEvent,
    Portrait,
    ExternalTimer
}

public sealed record EffectCaptionGate(EffectCaptionGateKind Kind, ushort VisualId,
    int Value, byte Family, ushort TextIndex);

public sealed class EffectCaptionGateRequiredException(EffectCaptionGate gate)
    : NotSupportedException($"Native battle caption requires {gate.Kind} ({gate.Value}).")
{
    public EffectCaptionGate Gate { get; } = gate;
}
