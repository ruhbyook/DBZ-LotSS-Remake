using DbzLotss.RemakeGame;
using DbzLotss.RemakeCore.Content.Effects;
namespace DbzLotss.RemakeDataCompiler;
// Offline read-only analysis of script34's bounded conditional text fragment.
// Only the resolved message/flag result is compared;no source stream is a PC input.
public static class PcSummoningReference
{
    public static byte[] Actor(byte[] rom,int type,int pose)
    {
        var source=new OriginalEffectData(rom);var m=new EffectVmMemory(new byte[0x20000]);var g=new OriginalFieldGraphics(source,false);
        g.LoadGroup(1);g.LoadGroup(12);m.WriteByte(0x1D2,1);m.WriteByte(0x1D3,12);g.LoadPalettes(m);g.LoadGroup(23);// Read the original8954 source-indexed palette slice independently.
        var entry=0x06F945+21*3;var pointer=source.ReadWord(entry)|source.ReadByte(entry+2)<<16;
        for(var y=190;y>=160;y-=2)m.WriteWord(0x300+y,source.ReadWord(pointer+y));
        var table=0x020000|source.ReadWord(0x02806C+type*2);m.WriteWord(0,source.ReadWord(table+pose*2));m.WriteByte(2,2);m.WriteByte(3,pose>=6?64:0);m.WriteByte(0x10,1);m.WriteByte(0x12,0);m.WriteWord(0x0C,128);m.WriteWord(0x0A,112);
        new OriginalSpriteLayoutWriter(source,m).AppendFieldLayout();return PcZarbonReference.OamPixels(m,g.Vram.Span,out _);
    }
    public static (int Message,bool KrillinFlag) Conversation(byte[] rom,bool krillin,bool yamcha,bool vegeta)
    {
        var data=new OriginalEffectData(rom);var flags=(krillin?8:0)|(yamcha?16:0)|(vegeta?128:0);var krillinFlag=false;
        var pc=0x06DA45;
        for(var i=0;i<16;i++)
        {
            var op=data.ReadByte(pc++);
            if(op==5)return(data.ReadWord(pc),krillinFlag);
            if(op==11){var flag=data.ReadByte(pc++);var target=0x060000|data.ReadWord(pc);pc+=2;if((flags&(1<<flag))!=0)pc=target;}
            else if(op is 12 or 13){var flag=data.ReadByte(pc++);if(flag!=33)throw new InvalidDataException("Unexpected summoning text flag.");krillinFlag=op==12;}
            else throw new InvalidDataException("Unexpected summoning text control.");
        }
        throw new InvalidDataException("Summoning text branch didnotterminate.");
    }
}
