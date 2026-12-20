using DbzLotss.RemakeGame;
namespace DbzLotss.RemakeDataCompiler;

// Developer-only fixed-handler projection. No original CPU or PC runtime call.
public static class PcGrandpaReference
{
    public static byte Status(byte[] rom,byte previous)
    {
        var source=new OriginalEffectData(rom);
        byte[] code=[0xB9,0x19,0x0E,0x29,0x7F,0x1A,0x09,0x80,0x99,0x19,0x0E];
        for(var i=0;i<code.Length;i++)if(source.ReadByte(0x01DFF5+i)!=code[i])
            throw new InvalidDataException("Unexpected original Grandpa status handler.");
        // LDA E19,Y / AND #7F / INC A / ORA #80 / STA E19,Y.
        var accumulator=previous&source.ReadByte(0x01DFF9);
        accumulator=(accumulator+1)&255;
        return (byte)(accumulator|source.ReadByte(0x01DFFC));
    }
}
