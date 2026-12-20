using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
namespace DbzLotss.RemakeDataCompiler;

public static class PcBattleEffectReference
{
    // 1D:805C common battle marker tiles/palette. Seed resolved graphics only;
    // never alter the already-qualified motion producer's retained scratch.
    public static void Initialize(OriginalEffectData data,EffectVmMemory memory,OriginalVideoMemory video)
    {
        var separate=new EffectVmMemory(new byte[0x20000]);var loader=new OriginalGraphicsResourceLoader(data,separate);
        loader.LoadPlanar(0x08EB84,0x9000);
        foreach(var destination in new[]{0x0F70,0x1F70})
        {
            video.SetVramAddress((ushort)destination,0x80);
            for(var i=0;i<separate.ReadWord(0x89);i++)video.WriteVramPort((i&1)!=0,(byte)separate.ReadByte(0x9000+i));
        }
        for(var i=0;i<32;i++)memory.WriteByte(0x300+i,data.ReadByte(0x10827D+i));
        // 05:E018, the base impact graphics at the ordinary presentation entry.
        separate.WriteByte(0x1541,2);new OriginalImpactAnimation(data,separate).StartTierGraphics(5);
        new OriginalVideoTransfers(data,separate,video).ExecuteBlankingUpload();
    }
    public static (PcShadowStyle[] Styles,(byte[] Pixels,int Width,int Height,int OriginX,int OriginY)[] Textures) Shadows(OriginalEffectData data)
    {
        var styles=Enumerable.Range(0,106).Select(id=>
        {
            var mapped=data.ReadByte(0x0D8200+id)&127;var family=data.ReadByte(0x1ECB09+id*4);
            var wide=id!=0x35&&mapped is not(0x0D or 0x0F or 0x34)&&!(mapped is >=3 and <11)&&!(mapped is >=0x25 and <0x28);
            return new PcShadowStyle(family is 0 or 5?-2:0,data.ReadByte(0x01FD7A+id*2),wide);
        }).ToArray();
        var textures=new List<(byte[],int,int,int,int)>();
        foreach(var size in new[]{6,8,10,12,14})
        {
            var m=new EffectVmMemory(new byte[0x20000]);var video=new OriginalVideoMemory();Initialize(data,m,video);
            m.WriteWord(0x0C,64);m.WriteWord(0x0A,112);new OriginalSpriteLayoutWriter(data,m).AppendImpactLayout(size);m.WriteByte(0x715,1);
            for(var at=m.ReadWord(0x55);at<512;at+=4)m.WriteByte(0x401+at,240);new OriginalVideoTransfers(data,m,video).ExecuteBlankingUpload();
            var rgba=OriginalSpriteLayerRenderer.Render(video);var occupied=Enumerable.Range(0,256*224).Where(i=>rgba[i*4+3]!=0).ToArray();
            Console.WriteLine($"Source shadow layout{size}:{occupied.Length} visible pixels.");
            if(occupied.Length==0){textures.Add((new byte[4],1,1,0,0));continue;}
            var left=occupied.Min(i=>i%256);var right=occupied.Max(i=>i%256);var top=occupied.Min(i=>i/256);var bottom=occupied.Max(i=>i/256);var width=right-left+1;var height=bottom-top+1;var pixels=new byte[width*height*4];
            for(var row=0;row<height;row++)rgba.AsSpan(((top+row)*256+left)*4,width*4).CopyTo(pixels.AsSpan(row*width*4));textures.Add((pixels,width,height,64-left,112-top));
        }
        return(styles,textures.ToArray());
    }
    public static byte[] ShadowAt(OriginalEffectData data,int id,bool air,int distance,int x)
    {
        var m=new EffectVmMemory(new byte[0x20000]);var video=new OriginalVideoMemory();Initialize(data,m,video);
        m.WriteByte(0x1420,id);m.WriteByte(0x1460,128);m.WriteByte(0x1434,data.ReadByte(0x1ECB09+id*4));m.WriteWord(0x1424,x);m.WriteWord(0x1426,112-distance);m.WriteByte(0xB0,air?0x18:0x1C);m.WriteWord(0x17E5,344);
        new OriginalActorShadows(data,m).ExecuteTick();var end=m.ReadWord(0x55);for(var at=end;at<512;at+=4)m.WriteByte(0x401+at,240);m.WriteByte(0x715,1);
        new OriginalVideoTransfers(data,m,video).ExecuteBlankingUpload();return OriginalSpriteLayerRenderer.Render(video);
    }
    public static byte[] Layer(OriginalVideoMemory video,int start,int end)
    {
        var oam=video.Oam.ToArray();for(var at=0;at<512;at+=4)if(at<start||at>=end)oam[at+1]=240;
        return OriginalSpriteLayerRenderer.Render(new OriginalVideoMemory(video.Vram.Span,video.Cgram.Span,oam));
    }
    public static byte[] Texture(OriginalVideoMemory video,int character,int flags,int size)
        => Texture(video,character,flags,size,null);
    public static (byte[] Pixels,byte[] Indices) IndexedTexture(OriginalVideoMemory video,int character,int flags,int size)
    {
        var indices=new byte[size*size];
        return (Texture(video,character,flags,size,indices),indices);
    }
    private static byte[] Texture(OriginalVideoMemory video,int character,int flags,int size,byte[]? indices)
    {
        var result=new byte[size*size*4];var tiles=video.Vram.Span;var colors=video.Cgram.Span;
        for(var y=0;y<size;y++)for(var x=0;x<size;x++)
        {
            var tile=((flags&1)*256+(((character>>4)+(y>>3))&15)*16+((character+(x>>3))&15))&2047;
            var at=tile*32+(y&7)*2;var bit=7-(x&7);var color=(tiles[at]>>bit&1)|(tiles[at+1]>>bit&1)<<1|(tiles[at+16]>>bit&1)<<2|(tiles[at+17]>>bit&1)<<3;
            if(color==0)continue;var palette=(128+((flags>>1)&7)*16+color)*2;var rgb=colors[palette]|colors[palette+1]<<8;var target=(y*size+x)*4;
            if(indices is not null)indices[y*size+x]=(byte)(palette/2);
            for(var c=0;c<3;c++){var v=rgb>>(c*5)&31;result[target+c]=(byte)(v<<3|v>>2);}result[target+3]=255;
        }
        return result;
    }
}
