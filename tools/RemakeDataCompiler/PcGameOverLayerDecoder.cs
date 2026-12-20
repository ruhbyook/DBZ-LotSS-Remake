using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
namespace DbzLotss.RemakeDataCompiler;

// Offline source graphics decoding only. Neither cartridge state nor captured
// screen pixels are input assets. Public for the isolated qualification driver.
public static class PcGameOverLayerDecoder
{
    public sealed record Layers(int Selector,int Actor,int Map,byte[] Portrait,byte[][] Letters)
    { public byte[] LetterTexture { get; init; }=[]; public byte[] PortraitOam { get; init; }=[]; public byte[] LetterPalette { get; init; }=[]; }
    public static Layers Decode(string rom,int selector)
    {
        if(selector is<0 or>5)throw new ArgumentOutOfRangeException(nameof(selector));
        var source=new OriginalEffectData(File.ReadAllBytes(rom));var memory=new EffectVmMemory(new byte[0x20000]);
        var actor=source.ReadByte(0x00A7E3+selector*2);var map=source.ReadByte(0x00A7E4+selector*2);
        // A614 loads the selected source Mode7 portrait; A65F turns each
        // populated map tile into the exact positioned OBJ list at7F:8000.
        new PcOpeningMapReference(source,memory).LoadMap(map);
        var destination=0;memory.WriteByte(0x18000+destination++,0);
        for(var row=0;row<32;row++)for(var column=0;column<32;column++)
        {
            var tile=memory.ReadByte(0x10000+row*256+column*2);if(tile==255)continue;
            memory.WriteByte(0x18000+destination++,row*8-128);memory.WriteByte(0x18000+destination++,tile);
            memory.WriteByte(0x18000+destination++,0);memory.WriteByte(0x18000+destination++,column*8-128);
        }
        memory.WriteByte(0x18000+destination,128);
        for(var i=0;i<32;i++)memory.WriteByte(0x300+i,memory.ReadByte(0x200+i));memory.WriteWord(0x200,0);
        memory.WriteWord(0x55,0);memory.WriteWord(0,0x8000);memory.WriteByte(2,0x7F);memory.WriteByte(3,0);
        memory.WriteWord(0x0A,0x7F);memory.WriteWord(0x0C,0x80);memory.WriteByte(9,0);memory.WriteByte(0x0E,0xF0);
        new OriginalSpriteLayoutWriter(source,memory).Append(cameraRelative:true);
        for(var i=memory.ReadWord(0x55);i<512;i+=4)memory.WriteByte(0x401+i,240);
        var vram=new byte[65536];for(var i=0;i<0xE00;i++)vram[0x8000+i]=(byte)memory.ReadByte(0x9000+i);
        var palette=memory.Bytes.Slice(0x200,512).ToArray();var oam=memory.Bytes.Slice(0x400,544).ToArray();
        var portrait=OriginalSpriteLayerRenderer.Render(new(vram,palette,oam),objectSelection:2);
        // A72D decodes EA09 raw planes, interleaves each16-byte block,
        // then C782 packs the four bit streams into Mode7 pixel indices.
        const int resource=0x00EA09;var length=source.ReadWord(resource);
        if(length!=0x480)throw new InvalidDataException("Unexpected GameOver lettering plane length.");
        var decoded=OriginalGraphicsDecompressor.Decode(source.ReadByte,resource,memory.Bytes.Slice(0x9000,length).ToArray(),state:memory,planar:false);
        for(var i=0;i<length;i++){memory.WriteByte(0x9000+i,decoded[i]);memory.WriteByte(0x10000+i,decoded[i]);}
        for(var i=0;i<length;i+=16)
        {
            var block=memory.Bytes.Slice(0x10000+i,16).ToArray();
            for(var row=0;row<8;row++){memory.WriteByte(0x10000+i+row*2,block[row]);memory.WriteByte(0x10000+i+row*2+1,block[row+8]);}
        }
        PackPlanar(memory,length);
        // A750 high-port transfers. Work on ordinary arrays in this offline
        // producer; no mutable legacy video helper needs to cross assemblies.
        for(var i=0;i<0xE00;i++)vram[i*2+1]=(byte)memory.ReadByte(0x9000+i);
        for(var i=0;i<0x3C0;i++)vram[(0xE00+i)*2+1]=(byte)memory.ReadByte(0x9E00+i);
        var loader=new OriginalGraphicsResourceLoader(source,memory);loader.LoadRaw(0x00F608);loader.LoadPlanar(0x00F608,0x9000);
        for(var block=0;block<32;block++)for(var i=0;i<128;i++)
            vram[(block*128+i)*2]=i<32?(byte)memory.ReadByte(0x9000+block*64+i*2):(byte)0;
        for(var i=0;i<6;i++)palette[2+i]=source.ReadByte(0x00B00D+i);
        var video=new OriginalVideoMemory(vram,palette,oam);var letters=new List<byte[]>();
        // A7B9 increments by6 until first >=100, which is102, not100.
        for(var scale=0;scale<=0x102;scale+=6)
            letters.Add(OriginalMode7Renderer.Render(video,new((ushort)scale,0,0,(ushort)scale,0x80,0x78),objects:true,objectSelection:2));
        return new(selector,actor,map,portrait,letters.ToArray()){LetterTexture=(byte[])vram.Clone(),PortraitOam=oam,LetterPalette=palette};
    }
    // Source00:C782: exact four-plane packing from the existing qualified
    // offline helper. This is graphics conversion, not original instruction execution.
    private static void PackPlanar(EffectVmMemory memory,int length)
    {
        var destination=0;
        for(var source=0;source<length;)
        {
            memory.WriteWord(0x91,memory.ReadWord(0x10000+source));memory.WriteWord(0x93,memory.ReadWord(0x10010+source));
            var accumulator=7;
            for(var bit=0;bit<8;bit++)
            {
                for(var address=0x94;address>=0x91;address--)
                {var value=memory.ReadByte(address);var carry=value>>7&1;memory.WriteByte(address,value<<1);accumulator=(accumulator<<1|carry)&255;}
                memory.WriteByte(0x9000+destination++,accumulator&15);
            }
            source+=2;if((source&15)==0)source+=0x10;
        }
    }
}
