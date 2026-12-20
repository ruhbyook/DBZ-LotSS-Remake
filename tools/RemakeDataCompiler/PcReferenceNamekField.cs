using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;

namespace DbzLotss.RemakeDataCompiler;

// Existing pure translated source oracle, development only. No CPU/core call.
public static class PcReferenceNamekField
{
    public sealed record Result(int? Script,bool ShipFlag,int Clock,int? Message);
    public static Result Request(int x,int y,bool flying,int[] flags,int clock)
    {
        var memory=new EffectVmMemory(new byte[0x20000]);memory.WriteByte(0x1A0,9);memory.WriteWord(0x1A2,x);memory.WriteWord(0x1A4,y);
        memory.WriteByte(0x1BC,flying?1:0);memory.WriteByte(0x1649,clock);
        foreach(var flag in flags)memory.WriteByte(0x170+(flag>>3),memory.ReadByte(0x170+(flag>>3))|1<<(flag&7));
        var request=OriginalNamekFieldEvents.TryRequest(memory);
        return new(request,(memory.ReadByte(0x173)&1)!=0,memory.ReadByte(0x1649),memory.ReadByte(0x71B)>=128?memory.ReadWord(0x72C):null);
    }
}
