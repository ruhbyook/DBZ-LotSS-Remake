using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;

// Offline source constants and fixed-handler projection,never a player input.
public static class PcPorungaStockReference
{
    public static void Check(byte[] rom)
    {
        var data=new OriginalEffectData(rom);
        var body=new byte[]{0xBF,0xA1,0x2B,0x7E,0x38,0xE5,0,0x9F,0xA1,0x2B,0x7E,0xBF,0xA0,0x2B,0x7E,5,1,0x9F,0xA0,0x2B,0x7E,0x6B};
        for(var i=0;i<body.Length;i++)if(data.ReadByte(0x01E30E+i)!=body[i])throw new InvalidDataException("Porunga stock source differs.");
        if(data.ReadWord(0x01E30A)!=0x8032||data.ReadWord(0x01E534)!=0x4032||data.ReadWord(0x01E5EF)!=0x2032||
            data.ReadByte(0x04D37F)!=150||!Enumerable.Range(0,3).Select(i=>data.ReadByte(0x01F2FC+i)).SequenceEqual(new byte[]{128,64,32}))
            throw new InvalidDataException("Porunga original charge/cost/used-wish table differs.");
    }
    public static (int Charge,byte Used) Spend(byte[] rom,int charge,int used,PcPorungaWish wish)
    {
        var data=new OriginalEffectData(rom);var literal=wish switch{PcPorungaWish.Hand=>0x01E30A,PcPorungaWish.Level=>0x01E534,_=>0x01E5EF};
        return ((charge-data.ReadByte(literal))&255,(byte)(used|data.ReadByte(literal+1)));
    }
    public static PcPorungaWish[] Available(byte[] rom,int used)
    {var data=new OriginalEffectData(rom);return Enumerable.Range(0,3).Where(i=>(used&data.ReadByte(0x01F2FC+i))==0).Select(i=>(PcPorungaWish)i).ToArray();}
}
