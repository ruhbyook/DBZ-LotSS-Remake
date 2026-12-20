using DbzLotss.RemakeGame;
using DbzLotss.RemakeCore.Content.Effects;
namespace DbzLotss.RemakeDataCompiler;
public static class PcCopyFriezaArtReference
{
    public sealed record Image(int Width,int Height,int X,int Y,byte[] Pixels,byte[]? Priority=null);
    public static Image Field(byte[] rom,string stage,int frame,int pose,int objects=12)
    {
        var source=new OriginalEffectData(rom);var memory=new EffectVmMemory(new byte[0x20000]);var graphics=new OriginalFieldGraphics(source,false);graphics.LoadGroup(1);graphics.LoadGroup((byte)objects);
        memory.WriteByte(0x1D2,1);memory.WriteByte(0x1D3,objects);graphics.LoadPalettes(memory);var palette=memory.Bytes.Span.Slice(0x300,256).ToArray();var vram=graphics.Vram.ToArray();
        var type=stage=="frieza-out"?29:stage=="ball-full"?4:7;var resource=type==29?28:7;var entry=0x0283C4+resource*4;
        if(!stage.EndsWith("full",StringComparison.Ordinal)){new OriginalGraphicsResourceLoader(source,memory).LoadPlanar(0x0F0000|source.ReadWord(entry),0x9000);var length=memory.ReadWord(0x89);
        if(!stage.EndsWith("full",StringComparison.Ordinal))
        {
            var outward=stage.EndsWith("out",StringComparison.Ordinal);var mask=source.ReadWord(0x05C273+(outward?30-frame:14-frame)*2);
            for(var i=0;i<length;i+=2)memory.WriteWord(0x9000+i,memory.ReadWord(0x9000+i)&mask);
        }
        memory.Bytes.Span.Slice(0x9000,length).CopyTo(vram.AsSpan(source.ReadWord(entry+2)*2));}
        var table=0x020000|source.ReadWord(0x02806C+type*2);var d=new PcFieldArtConverter(source).Layout(0x020000|source.ReadWord(table+pose*2),vram,palette,1);return new(d.Width,d.Height,d.X,d.Y,d.Pixels,d.Priority);
    }
    public static Image Battle(byte[] rom,bool outward,int frame,bool sourceFade=false)
    {
        var source=new OriginalEffectData(rom);var identity=outward?99:5;var loaded=new OriginalBattleGraphics(rom).Load(identity,23);var tiles=loaded.Memory.Tiles.ToArray();
        if(sourceFade)
        {
            var m=new EffectVmMemory(new byte[0x20000]);for(var i=0;i<0x800;i++)m.WriteByte(0x13000+i,tiles[i]);m.WriteByte(0x1429,(outward?0x8F:15)-frame);m.WriteWord(0x15E9,0);m.WriteWord(0x803,0x3000);m.WriteByte(0x805,0x7F);m.WriteWord(0x806,0x800);
            new OriginalActorFade(source,m).ExecuteFieldTick();m.Bytes.Span.Slice(0x13000,0x800).CopyTo(tiles);
        }
        else
        {
            var mask=source.ReadWord(0x05C273+(outward?30-frame:14-frame)*2);for(var i=0;i<0x800;i+=2){var word=(tiles[i]|tiles[i+1]<<8)&mask;tiles[i]=(byte)word;tiles[i+1]=(byte)(word>>8);}
        }
        var palette=source.ReadWord(0x1ECB06+identity*4)|source.ReadByte(0x1ECB08+identity*4)<<16;
        var left=loaded.Pieces.Min(p=>p.X);var top=loaded.Pieces.Min(p=>p.Y);var width=loaded.Pieces.Max(p=>p.X+8)-left;var height=loaded.Pieces.Max(p=>p.Y+8)-top;var pixels=new byte[width*height*4];
        foreach(var p in loaded.Pieces.Reverse())for(var y=0;y<8;y++)for(var x=0;x<8;x++)
        {
            var tx=(p.Attributes&64)==0?x:7-x;var ty=(p.Attributes&128)==0?y:7-y;var at=p.Tile*32+ty*2;var bit=7-tx;
            var color=((tiles[at]>>bit)&1)|(((tiles[at+1]>>bit)&1)<<1)|(((tiles[at+16]>>bit)&1)<<2)|(((tiles[at+17]>>bit)&1)<<3);if(color==0)continue;
            var bgr=source.ReadWord(palette+color*2);var dest=((p.Y-top+y)*width+p.X-left+x)*4;for(var c=0;c<3;c++){var v=(bgr>>(c*5))&31;pixels[dest+c]=(byte)((v<<3)|(v>>2));}pixels[dest+3]=255;
        }
        return new(width,height,-left,-top,pixels);
    }
}
