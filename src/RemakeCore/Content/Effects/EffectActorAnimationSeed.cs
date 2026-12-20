namespace DbzLotss.RemakeCore.Content.Effects;

// A private post-initialization visual checkpoint. Typed pre-contact/result
// provenance belongs to the initializer that produced this checkpoint.
public sealed class EffectActorAnimationSeed
{
    private readonly byte[] initializedMemory;

    // Version-zero saved movies keep their already-recorded finite timing.
    public bool LegacyBodySwitchTiming { get; init; }

    // PC presentation correction: original effect4D explicitly reloads Ginyu49
    // before contact, including when its captured caster is Goku-body98.
    // Offline source observers leave this disabled; body exchange rules are exact.
    public bool PreserveBodySwitchCasterAppearance { get; init; }

    public EffectActorAnimationSeed(ReadOnlySpan<byte> initializedMemory)
    {
        if (initializedMemory.Length != 0x20000)
            throw new ArgumentException("Actor graphics require a complete private128KiB visual checkpoint.", nameof(initializedMemory));
        this.initializedMemory = initializedMemory.ToArray();
    }

    public EffectVmMemory CreateMemory() => new(initializedMemory);
}

// Every presentation service is supplied explicitly. Implementations mutate
// only the provided private visual memory and emit presentation observations.
public interface IEffectActorAnimationCallbacks
{
    void DispatchSound(EffectVmMemory memory, int sound);
    void RefreshPortrait(EffectVmMemory memory, int side, int identity);
    void StartMessage(EffectVmMemory memory, int message, Action<byte, byte> multiplicationWrite);
    void StartVisualScript(EffectVmMemory memory, int visual);
    void StageCopy(EffectVmMemory memory);
}
