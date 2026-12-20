namespace DbzLotss.RemakeCore.Content.Effects;

// These records contain decoded graphics operations and their scratch inputs.
// Original addresses are stable program IDs, not runtime ROM addresses.
public sealed record EffectGraphicsCommand(
    ushort Address,
    byte Opcode,
    byte[] Operands,
    ushort PrefetchedOperandA,
    ushort PrefetchedOperandB);

public enum EffectActorOperation
{
    Stop,
    Wait,
    Pose,
    Marker,
    Skip
}

public sealed record EffectActorInstruction(
    ushort Address,
    EffectActorOperation Operation,
    byte Argument);

public sealed record EffectGraphicsProgramBoundary(
    int Effect,
    bool Active,
    ushort Address,
    byte Opcode,
    string Reason);

public sealed record EffectGraphicsProgramData(
    string Format,
    string SourceSha256,
    ushort[] ActiveEntries,
    ushort[] OpposingEntries,
    ushort[] SharedEntries,
    EffectGraphicsCommand[] Commands,
    ushort[] PrimaryActorEntries,
    ushort[] OpposingActorEntries,
    EffectActorInstruction[] ActorInstructions,
    EffectGraphicsProgramBoundary[] Boundaries)
{
    public const string CurrentFormat = "lotss-native-graphics-programs-1";
}
