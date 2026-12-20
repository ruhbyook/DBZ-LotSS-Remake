using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
namespace DbzLotss.RemakeDataCompiler;
public static class PcGinyuVictoryReference
{
    public static (int[] Ready,int[] Removed) Roster(byte[] flags,int[] identities)
    {
        var m=new EffectVmMemory(new byte[0x20000]);m.WriteByte(0x1BB,flags.Length);m.WriteByte(0x1D8,50);
        for(var i=0;i<flags.Length;i++){m.WriteByte(0xB00+i*32,flags[i]);m.WriteByte(0xB1C+i*32,identities[i]);m.WriteWord(0xB03+i*32,123);}
        OriginalFieldPartyStorage.Execute(m);
        return (Enumerable.Range(0,9).Where(i=>m.ReadByte(0xB00+i*32)>=0xC0).Select(i=>m.ReadByte(0xB1C+i*32)).ToArray(),identities.Where(c=>m.ReadByte(0x2800+c*32)!=0).ToArray());
    }
}
