using System.Security.Cryptography;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
namespace DbzLotss.RemakeDataCompiler;

internal sealed class PcSuperSaiyanCaptionReference
{
    private readonly byte[] font,palette;
    private readonly Dictionary<string,byte[]> cache=new(StringComparer.Ordinal);
    public int ExactRasterComparisons {get;private set;}
    public PcSuperSaiyanCaptionReference(OriginalEffectData data)
    {
        var m=new EffectVmMemory(new byte[0x20000]);new OriginalGraphicsResourceLoader(data,m).LoadPlanar(0x088000,0x9000);font=m.Bytes.Slice(0x9000,m.ReadWord(0x89)).ToArray();
        palette=new byte[512];for(var i=0;i<64;i++)palette[i]=data.ReadByte(0x08DD44+i);
    }
    public byte[] Resolve(EffectVmMemory m)
    {
        var words=new byte[18*6*2];for(var y=0;y<6;y++)m.Bytes.Slice(0x35CE+y*64,36).CopyTo(words.AsMemory(y*36));
        var key=Convert.ToHexString(SHA256.HashData(words));if(cache.TryGetValue(key,out var old))return old;
        var pixels=new byte[144*48*4];
        for(var y=0;y<6;y++)for(var x=0;x<18;x++)
        {
            var at=(y*18+x)*2;var word=words[at]|words[at+1]<<8;
            for(var yy=0;yy<8;yy++)for(var xx=0;xx<8;xx++)
            {
                var row=yy^((word&32768)!=0?7:0);var bit=xx^((word&16384)!=0?0:7);var tile=(word&1023)*16+row*2;
                if(tile+1>=font.Length)throw new InvalidDataException("Super Saiyan caption glyph exceeds font.");
                var color=(font[tile]>>bit&1)|(font[tile+1]>>bit&1)<<1;if(color==0)continue;color+=(word>>10&7)*4;
                var rgb=palette[color*2]|palette[color*2+1]<<8;var dest=((y*8+yy)*144+x*8+xx)*4;
                for(var c=0;c<3;c++){var v=rgb>>(c*5)&31;pixels[dest+c]=(byte)(v<<3|v>>2);}pixels[dest+3]=255;
            }
        }
        // An independent original tile renderer verifies the resolved glyphs,
        // palette, mirror bits and SNES row offset. No live HUD values are baked.
        var vram=new byte[65536];font.CopyTo(vram,0x4000);
        for(var y=0;y<6;y++)words.AsSpan(y*36,36).CopyTo(vram.AsSpan(0x7800+(23+y)*64+14,36));
        var video=new OriginalVideoMemory(vram,palette,new byte[544]);
        var raster=OriginalTiledBackgroundRenderer.Render(video,[new(0x3C,2),new(0,0),new(0,0),new(0,0)],1,0,false,renderHeight:239);
        for(var y=0;y<48;y++)if(!pixels.AsSpan(y*144*4,144*4).SequenceEqual(raster.AsSpan(((183+y)*256+56)*4,144*4)))throw new InvalidDataException("Super Saiyan caption differs from original raster.");
        ExactRasterComparisons++;cache.Add(key,pixels);return pixels;
    }
}
