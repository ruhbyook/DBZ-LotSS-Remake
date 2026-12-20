using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
namespace DbzLotss.RemakeDataCompiler;
public static class PcKiTrainingReference
{
    public static (int Gain,int Cost,int Current) Result(byte[] rom,int maximum,int current,byte meter)
    {
        var m=new EffectVmMemory(new byte[0x20000]);var d=new OriginalEffectData(rom);m.WriteWord(0xB0C,maximum);m.WriteWord(0xB05,current);m.WriteByte(0x14CC,meter);
        var message=new OriginalEffectMessage(d,m,(_,_)=>{});message.Start(0xBD);var gain=m.ReadWord(0);message.Start(0xCA);
        // Number formatting overwrites DP0 with its final decimal digit.
        // Payment is the actual selected record delta, not that scratch byte.
        return(gain,current-m.ReadWord(0xB05),m.ReadWord(0xB05));
    }
}
