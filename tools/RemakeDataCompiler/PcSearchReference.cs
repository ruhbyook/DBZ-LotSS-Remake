using DbzLotss.RemakeGame;
namespace DbzLotss.RemakeDataCompiler;

// Offline projection of the original conditional-data walk; no source CPU runs.
public sealed class PcSearchReference(byte[] rom)
{
    private readonly OriginalEffectData source=new(rom);
    public (int Message,uint Flags,int Condition) Resolve(int id,uint flags)
    {
        if(id is <160 or >210)throw new ArgumentOutOfRangeException(nameof(id));
        var p=0x030000|source.ReadWord(0x03A24B+(id-160)*2);var condition=0;
        for(var step=0;step<128;step++)
        {
            var op=source.ReadByte(p);var bit=op&31;
            if(op>=128){condition=bit;p=(flags&(1u<<bit))!=0?0x030000|source.ReadWord(p+1):p+3;}
            else if((op&64)!=0){flags|=1u<<bit;p++;}
            else return(source.ReadWord(p+1),flags,condition);
        }
        throw new InvalidDataException("Cyclic source Search graph.");
    }
    public (int? Item,int Rank,int Damage,bool Money,bool Theft) Prepare(int id,byte latch)
    {
        var p=0x030000|source.ReadWord(0x03A10D+(id-160)*2);
        if(source.ReadByte(p)==0x4C)p=0x030000|source.ReadWord(p+1);
        if(p==0x03A178)return(null,source.ReadByte(0x03A1A6+(latch&7)),source.ReadByte(0x03A1AE+(latch&7)),false,false);
        if(p==0x03A1C2)return(null,0,0,false,true);
        if(p==0x03A215)return(null,0,0,true,false);
        if(source.ReadByte(p)==0x6B)return(null,0,0,false,false);
        if(source.ReadByte(p)!=0xA9||source.ReadByte(p+2)!=0x4C||source.ReadWord(p+3)!=0x9CF4)throw new InvalidDataException("Unknown source Search preparation.");
        return(source.ReadByte(p+1),0,0,false,false);
    }
}
