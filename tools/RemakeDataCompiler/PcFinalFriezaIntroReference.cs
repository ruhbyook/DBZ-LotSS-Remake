using System.Security.Cryptography;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;
// Offline-only source texture/camera verification. Original rendering stays here.
public sealed class PcFinalFriezaIntroReference
{
    private readonly OriginalVideoMemory video;
    private readonly PcContent content;
    public PcFinalIntroView[] Views {get;}
    public int SoundFrame {get;}
    public string TextureSha256 {get;}
    public PcFinalFriezaIntroReference(byte[] rom,PcContent content)
    {
        this.content=content;var source=new OriginalEffectData(rom);var memory=new EffectVmMemory(new byte[0x20000]);
        void Pin(int at,byte[] bytes){for(var i=0;i<bytes.Length;i++)if(source.ReadByte(at+i)!=bytes[i])throw new InvalidDataException("Final introduction source changed.");}
        Pin(0x06DD47,[0x13,0xA3,0x0E,0x6B,0x13,0x4B,0x16,4,0x1E,0,2,2,0x28,15,0x10,16,5,0x1A,1,0x1B,0x3C,1]);
        Pin(0x048B4E,[0xC2,0x20,0xAD,2,0x12,0x30,0x1C,0xF0,0x1A,0xA9,0x37,0x8D]);
        Pin(0x048CED,[0xA9,0xC0,0xFF,0x8D,0x14,0x12]);
        // Original class-two integer zoom: previous matrix is displayed before
        // its next scale is calculated. Class0 picture has no rotation/sign.
        var views=new List<PcFinalIntroView>();var scale=1024;var matrix=1024;var y=65472;var stage=0;var sound=-1;
        for(var frame=0;frame<1024;frame++)
        {
            views.Add(new(matrix,y));matrix=scale;if(scale==0||scale>=32768)break;
            var row=0x040000|source.ReadWord(0x048D37+stage*2);
            if(source.ReadWord(row)>=scale&&stage<7)stage++;
            scale=(scale-source.ReadByte(row+2))&65535;if(scale>=32768)break;
            if(scale>=224)y=(y+1)&65535;
            if(scale<512&&sound<0)sound=frame+1;
        }
        if(views.Count>=1024||sound<0)throw new InvalidDataException("Unbounded source camera.");Views=views.ToArray();SoundFrame=sound;
        var loader=new OriginalGraphicsResourceLoader(source,memory);
        int Pointer(int table){var at=0x040000|source.ReadWord(table);return source.ReadWord(at)|source.ReadByte(at+2)<<16;}
        loader.LoadPlanar(Pointer(0x048FEF),0x9000);var tiles=memory.Bytes.Slice(0x9000,memory.ReadWord(0x89)).ToArray();
        var map=Enumerable.Repeat((byte)255,16384).ToArray();var cursor=0x040000|source.ReadWord(0x049049);var destination=0;var ended=false;
        for(var command=0;command<4096;command++)
        {
            var h=source.ReadWord(cursor);if(h<32768){destination=h;cursor+=2;h=source.ReadWord(cursor);}cursor+=2;
            var count=h&255;var mode=(h>>8)&3;if(mode==3){ended=true;break;}
            var value=source.ReadWord(cursor);if(mode is 1 or 2)cursor++;
            for(var i=0;i<(count==0?65536:count);i++)
            {
                if(mode==0){value=source.ReadWord(cursor);cursor++;}
                if(destination<32768)map[destination/2]=(byte)value;
                destination=(destination+2)&65535;if(mode==2)value=(value+1)&65535;
            }
        }
        if(!ended)throw new InvalidDataException("Unbounded source portrait map.");
        var vram=new byte[65536];for(var i=0;i<map.Length;i++)vram[i*2]=map[i];
        for(var tile=0;tile<256;tile++)for(var yy=0;yy<8;yy++)for(var xx=0;xx<8;xx++)
        {
            var off=tile*32+yy*2;var shift=7-xx;var color=0;
            if(off+17<tiles.Length)color=((tiles[off]>>shift)&1)|(((tiles[off+1]>>shift)&1)<<1)|(((tiles[off+16]>>shift)&1)<<2)|(((tiles[off+17]>>shift)&1)<<3);
            vram[(tile*64+yy*8+xx)*2+1]=(byte)color;
        }
        var palette=new byte[512];var paletteAt=Pointer(0x0490A3);for(var i=0;i<32;i++)palette[i]=source.ReadByte(paletteAt+i);
        video=new(vram,palette,new byte[544]);var texture=new byte[1024*1024*4];
        for(var py=0;py<1024;py++)for(var px=0;px<1024;px++)
        {
            var tile=vram[((py/8)*128+px/8)*2];var color=vram[(tile*64+(py&7)*8+(px&7))*2+1];var rgb=palette[color*2]|palette[color*2+1]<<8;var at=(py*1024+px)*4;
            for(var c=0;c<3;c++){var n=(rgb>>(c*5))&31;texture[at+c]=(byte)((n<<3)|(n>>2));}texture[at+3]=255;
        }
        TextureSha256=Convert.ToHexString(SHA256.HashData(texture));
        if(!texture.SequenceEqual(content.Pixels(content.Data.EarthParty.ApproachImage)))throw new InvalidDataException("Existing Goku art differs from source portrait0.");
    }
    public byte[] Render(int frame)
    {
        var view=Views[frame];var pixels=OriginalMode7Renderer.Render(video,new((ushort)view.Scale,0,0,(ushort)view.Scale,128,128,0,(ushort)view.ScrollY));
        // Existing qualified low-identity object images are reused,not recaptured.
        var overlay=content.Pixels(content.Data.EarthParty.ApproachOverlays[frame%12]);
        for(var at=0;at<pixels.Length;at+=4)if(overlay[at+3]!=0)overlay.AsSpan(at,4).CopyTo(pixels.AsSpan(at,4));return pixels;
    }
}
