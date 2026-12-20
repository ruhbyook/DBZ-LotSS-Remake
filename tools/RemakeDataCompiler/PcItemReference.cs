using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
namespace DbzLotss.RemakeDataCompiler;
public static class PcItemReference
{
    public static (int Power,int Flags) Boost(int item,int power)
    {
        var m=new EffectVmMemory(new byte[0x20000]);m.WriteByte(0xD7C,item);m.WriteByte(0xB00,192);m.WriteWord(0xB07,power);m.WriteByte(0xB09,power>>16);
        OriginalBattlePowerItem.Stage(m);return(m.ReadLong(0x744),m.ReadByte(0xB00));
    }
    public static (int Hp,int Ki) FieldStep(byte[] rom,int item,int hp,int ki,int hpGoal,int kiGoal)
    {
        var source=new OriginalEffectData(rom);var m=new EffectVmMemory(new byte[0x20000]);m.WriteByte(0x73C,1);m.WriteWord(0x748,0);m.WriteWord(0xB03,hp);m.WriteWord(0x740,hpGoal);
        if(item is 0 or 1 or 2 or 8 or 14)OriginalItem00HpApply.Step(m);
        if(source.ReadWord(0x01DD3B)!=11||source.ReadWord(0x01DEB7)!=4)throw new InvalidDataException("Unexpected original recovery increments.");
        if(item is 3 or 4 or 8 or 14){var sum=(ki+source.ReadWord(0x01DEB7))&65535;ki=sum<kiGoal?sum:kiGoal;}
        return(m.ReadWord(0xB03),ki);
    }
    public sealed record Recovery(int Level,int Experience,int Hp,int MaxHp,int Ki,int MaxKi,int Power);
    public static Recovery Critical(byte[] rom,int identity,int level,int power,int hp,int maxHp,int ki,int maxKi,bool blocked=false,int experience=0)
    {
        var source=new OriginalEffectData(rom);var m=new EffectVmMemory(new byte[0x20000]);var p=0xB00;
        m.WriteByte(p,192);m.WriteByte(p+28,identity);m.WriteByte(p+2,level);m.WriteWord(p+3,hp);m.WriteWord(p+10,maxHp);m.WriteWord(p+5,ki);m.WriteWord(p+12,maxKi);
        m.WriteWord(p+15,experience);m.WriteByte(p+17,experience>>16);
        m.WriteWord(p+7,power);m.WriteByte(p+9,power>>16);
        var cap=source.ReadByte(0x03850E+identity);
        if(hp<6&&identity is 0 or 1 or 7)
        {
            if(level>=cap)m.WriteWord(p+5,maxKi);
            else if(!blocked)
            {
                var row=0x020000|source.ReadWord(0x02C13B+identity*2);row+=level*11;
                var bp=(m.ReadLong(p+7)+source.ReadWord(row)+(source.ReadByte(row+2)<<16))&0xFFFFFF;
                m.WriteWord(p+7,bp);m.WriteByte(p+9,bp>>16);m.WriteWord(p+10,source.ReadWord(row+6));
                m.WriteWord(p+12,m.ReadWord(p+12)+source.ReadWord(row+8));m.WriteWord(p+5,m.ReadWord(p+12));
                new OriginalPlayerLevelProgression(source,m,(_,_)=>{}).SeedNextThreshold(p);
            }
        }
        m.WriteWord(p+3,m.ReadWord(p+10));
        return new(m.ReadByte(p+2),m.ReadLong(p+15),m.ReadWord(p+3),m.ReadWord(p+10),m.ReadWord(p+5),m.ReadWord(p+12),m.ReadLong(p+7));
    }
}
