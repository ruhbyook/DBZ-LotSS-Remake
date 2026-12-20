using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
namespace DbzLotss.RemakeDataCompiler;

// Offline comparison only. The standalone player does not reference this assembly.
public static class PcHealerServiceReference
{
    public static void Begin(EffectVmMemory memory)
    {
        memory.WriteByte(0x29,15);memory.WriteByte(0x718,15);memory.WriteByte(0x25,1);memory.WriteByte(0x72E,0x8D);
        new OriginalHealingService(memory).Tick();
    }
    public static void Tick(OriginalEffectData source,EffectVmMemory memory)
    {
        var frame=new OriginalFrameServices(source,memory);frame.ExecuteScreenFade();frame.ExecuteMosaic();
        new OriginalHealingService(memory).Tick();
    }
}
