using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
namespace DbzLotss.RemakeDataCompiler;
public static class PcUtilityReference
{
    public static (int[] Cards,int Attack,int Defense) Hand(byte[] rom,ushort attack,ushort defense)
    {
        var m=new EffectVmMemory(new byte[0x20000]);m.WriteWord(0x2F,attack);m.WriteWord(0x31,defense);
        new OriginalFieldCardDraw(new OriginalEffectData(rom),m).InitializeHand();
        return(Enumerable.Range(0,5).SelectMany(i=>Enumerable.Range(0,3).Select(j=>m.ReadByte(0x143+6*i+j))).ToArray(),m.ReadWord(0x2F),m.ReadWord(0x31));
    }
    public static byte Advance(int item,byte counter)
    {
        var m=new EffectVmMemory(new byte[0x20000]);m.WriteByte(0x1AE,counter);m.WriteByte(0x1AF,item);
        OriginalFieldEncounterTransition.AdvanceEffect(m);return(byte)m.ReadByte(0x1AE);
    }
    public static int Increment(byte[] rom,long power)
    {
        var data=new OriginalEffectData(rom);var high=(int)(power>>16);var middle=(int)(power>>8)&255;int index;
        if(high>=data.ReadByte(0x01E73B))index=8;
        else if(high>=data.ReadByte(0x01E740))index=7;
        else if(high>=data.ReadByte(0x01E745))index=6;
        else if(high>=data.ReadByte(0x01E74A))index=5;
        else if(high!=0||middle>=data.ReadByte(0x01E755))index=4;
        else if(middle>=data.ReadByte(0x01E75A))index=3;
        else if(middle>=data.ReadByte(0x01E75F))index=2;
        else if(middle>=data.ReadByte(0x01E764))index=1;
        else index=0;
        return data.ReadWord(0x01E769+2*index);
    }
    public static int Limit(byte[] rom,int item)
    {var data=new OriginalEffectData(rom);return item==16?data.ReadWord(0x01F427):data.ReadWord(0x01F41E)|(data.ReadByte(0x01F418)<<16);}
}
