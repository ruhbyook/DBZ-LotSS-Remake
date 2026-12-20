using DbzLotss.RemakeGame;
namespace DbzLotss.RemakeDataCompiler;

// Developer-only fixed source-handler projection. No CPU executes.
public static class PcLaunchReference
{
    public static bool Alternate(byte[] rom,ushort latch)
    {
        var data=new OriginalEffectData(rom);byte[] code=[0xAD,0x2F,0,0x29,3,0xD0,0xEA,0xA9,0x1B,0x8D,0x7C,0x0D];
        for(var i=0;i<code.Length;i++)if(data.ReadByte(0x018C79+i)!=code[i])throw new InvalidDataException("Unexpected Launch alternate selector.");
        return (latch&data.ReadByte(0x018C7D))==0;
    }
    public static (bool Eligible,int Flags,int Control) Grant(byte[] rom,byte flags,byte control)
    {
        var data=new OriginalEffectData(rom);
        byte[] code=[0xAC,0x48,7,0xB9,0,0x0B,0x29,0x10,0xD0,0x23,0xB9,0,0x0B,9,0x10,0x99,0,0x0B,0xB9,0x18,0x0B,9,8,0x99,0x18,0x0B];
        for(var i=0;i<code.Length;i++)if(data.ReadByte(0x01E074+i)!=code[i])throw new InvalidDataException("Unexpected Launch physical-record effect.");
        var eligible=(flags&data.ReadByte(0x01E07B))==0;
        return(eligible,eligible?flags|data.ReadByte(0x01E082):flags,eligible?control|data.ReadByte(0x01E08A):control);
    }
    public static void CheckAlternateBody(byte[] rom)
    {
        var data=new OriginalEffectData(rom);byte[] code=[0xAD,0x3C,7,0x20,0x44,0xBF,0xB8,0xEC,0xC2,0xEC,0xD7,0xEC,0xCF,0xDD];
        for(var i=0;i<code.Length;i++)if(data.ReadByte(0x01ECAA+i)!=code[i])throw new InvalidDataException("Unexpected Launch alternate phases.");
        byte[] animation=[0x8C,0x2C,7,0xA9,0x80,0x8D,0x1B,7,0x9C,0x2A,7,0x6B];
        for(var i=0;i<animation.Length;i++)if(data.ReadByte(0x0089AC+i)!=animation[i])throw new InvalidDataException("Unexpected Launch animation queue.");
    }
}
