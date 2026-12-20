using DbzLotss.RemakeCore.Content.Effects;
namespace DbzLotss.RemakeGame;

// Compatibility guard for the sole CPU-backed branch in the linked developer
// reference. This is not a CPU implementation and never falls back to one.
internal static class OriginalFieldSourceCpu
{
    internal static void Run(OriginalEffectData data,EffectVmMemory memory,int address,int maxInstructions,Action<int,int> ppuWrite)
        =>throw new NotSupportedException("CPU-backed Raditz item reference is unavailable in independent animation conversion.");
}
