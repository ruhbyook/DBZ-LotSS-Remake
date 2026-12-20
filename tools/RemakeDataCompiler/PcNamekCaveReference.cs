using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
namespace DbzLotss.RemakeDataCompiler;
// Developer-only bridge to the existing pure source translation for checks.
public static class PcNamekCaveReference
{
    public static bool TryRequest(EffectVmMemory memory)=>OriginalNamekCaveFieldEvent.TryRequest(memory);
    public static void Tick(EffectVmMemory memory)=>OriginalNamekCaveBoulder.Tick(memory);
}
