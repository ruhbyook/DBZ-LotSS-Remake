using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

// Offline art/animation decoding only. PC gameplay loads ordinary RGBA images
// and resolved affine animation frames; no video hardware or CPU at runtime.
internal static class PcTrainingJourneyConverter
{
    internal static void Populate(PcGameData game, OriginalEffectData source, Action<string,int,int,byte[],int,int> image)
    {
        var data = new PcTrainingJourneyData { Backgrounds = ["story/snake-near", "story/snake-far"], ArrivalImage = "story/kaio-planet",
            ArrivalOverlays = Enumerable.Range(0,12).Select(i => $"story/kaio-overlay/{i}").ToArray() };
        byte[] Fade(byte command, int initial, bool requestFrame)
        {
            var m=new EffectVmMemory(new byte[0x20000]);m.WriteByte(0x716,command);m.WriteByte(0x29,initial);
            var frames=new List<byte>();if(requestFrame)frames.Add((byte)initial);
            for(var i=0;i<128&&m.ReadByte(0x716)!=0;i++)
            { new OriginalFrameServices(source,m).ExecuteScreenFade();frames.Add((byte)m.ReadByte(0x29)); }
            if(m.ReadByte(0x716)!=0)throw new InvalidDataException("Unbounded scene fade.");return frames.ToArray();
        }
        data.ExitBrightness=Fade(0x82,15,true);data.FieldEntryBrightness=Fade(0x61,0,false);
        var actors = new List<PcStoryActor>(); var at = 0x040000 | source.ReadWord(0x04974E);
        for (var count=0; source.ReadByte(at)<128 && count<9; count++,at+=5)
            actors.Add(new(source.ReadByte(at)&63,source.ReadWord(at+1),source.ReadByte(at+3),source.ReadByte(at+4)));
        data.Actors = actors.ToArray(); game.TrainingJourney = data;
        var memory = new EffectVmMemory(new byte[0x20000]); var loader = new OriginalGraphicsResourceLoader(source,memory);
        loader.LoadPlanar(0x13E92A,0x9000); var graphics = memory.Bytes.Slice(0x9000,memory.ReadWord(0x89)).ToArray();
        var layouts = new OriginalStoryTileLayout(source,memory); layouts.Load(0x04E754,0x8000); layouts.Load(0x04E774,0x4000);
        for(var layer=0;layer<2;layer++)
        {
            var rgba = new byte[256*256*4]; var map = layer==0?0x8000:0x4000;
            for(var y=0;y<256;y++)for(var x=0;x<256;x++)
            {
                var tile = memory.ReadWord(map+((y/8)*32+x/8)*2); var xx=(x&7)^((tile&0x4000)!=0?7:0);var yy=(y&7)^((tile&0x8000)!=0?7:0);
                var addr=(tile&1023)*16+yy*2; var color=addr+1<graphics.Length?((graphics[addr]>>(7-xx))&1)|(((graphics[addr+1]>>(7-xx))&1)<<1):0;
                if(color==0)continue;
                var rgb=source.ReadWord(0x13E9C9+(layer*32+((tile>>10)&7)*4+color)*2);
                Pixel(rgba,(y*256+x)*4,rgb);
            }
            image(data.Backgrounds[layer],256,256,rgba,0,0);
        }
        new PcFieldArtConverter(source).PopulateTrainingJourney(game,image);
        int Pointer(int table) { var entry=0x040000|source.ReadWord(table);return source.ReadWord(entry)|(source.ReadByte(entry+2)<<16); }
        loader.LoadPlanar(Pointer(0x0490FD),0x9000); var planetTiles=memory.Bytes.Slice(0x9000,memory.ReadWord(0x89)).ToArray();
        loader.LoadRaw(Pointer(0x049113)); var mapBytes=memory.Bytes.Slice(0x9000,0x800).ToArray();
        var palette=Pointer(0x049129); var bitmap=new byte[1024*1024*4];
        for(var y=0;y<1024;y++)for(var x=0;x<1024;x++)
        {
            var tile=x<256&&y<256?mapBytes[((y/8)*32+x/8)*2]:255;
            var offset=tile*32+(y&7)*2;var bit=7-(x&7);var color=0;
            if(offset+17<planetTiles.Length)color=((planetTiles[offset]>>bit)&1)|(((planetTiles[offset+1]>>bit)&1)<<1)|(((planetTiles[offset+16]>>bit)&1)<<2)|(((planetTiles[offset+17]>>bit)&1)<<3);
            Pixel(bitmap,(y*1024+x)*4,source.ReadWord(palette+color*2));
        }
        image(data.ArrivalImage,1024,1024,bitmap,0,0);
        // Resolve the original fixed-angle, class-zero zoom as PC animation data.
        var frames = new List<PcImageTransform>(); var scale=1024;var stage=0;var angle=source.ReadByte(0x048A8F);
        int Coeff(int phase,int currentScale,bool reverse)
        {
            var value=(phase&127)==64?currentScale:source.ReadByte(0x0481FE+(phase&127))*(currentScale>>8)+(source.ReadByte(0x0481FE+(phase&127))*(currentScale&255)>>8);
            return (phase>=128)!=reverse?-value:value;
        }
        PcImageTransform Transform() => new(Coeff((angle+64)&255,scale,false),Coeff(angle,scale,false),Coeff(angle,scale,true),Coeff((angle+64)&255,scale,false));
        var transform=Transform();
        for(var tick=0;tick<1024;tick++)
        {
            frames.Add(transform);transform=Transform();
            if(scale<=0)break;
            var row=0x040000|source.ReadWord(0x048D17+(stage&7)*2);
            if(source.ReadWord(row)>=scale&&stage<7)stage++;
            scale-=source.ReadByte(row+2);
            if(scale<0)break;
        }
        data.ArrivalTransforms=frames.ToArray();
        if(frames.Count>=1024)throw new InvalidDataException("Arrival zoom failed to terminate.");
        loader.LoadPlanar(0x13EA49,0x9000);var overlayTiles=memory.Bytes.Slice(0x9000,memory.ReadWord(0x89)).ToArray();
        var objPalette=new PcFieldArtConverter(source).Resources(0,8,false).Palette;
        var gokuPalette=source.ReadWord(0x1ECB06)|source.ReadByte(0x1ECB08)<<16;
        for(var i=0;i<32;i++)objPalette[i]=source.ReadByte(gokuPalette+i);
        for(var frame=0;frame<12;frame++)
        {
            var rgba=new byte[256*224*4];
            // Earlier OAM descriptors take priority over later descriptors.
            for(var part=3;part>=0;part--)
            {
                var entry=0x13EB9F+source.ReadByte(0x048F92+frame*4+part)*8;
                var pointer=source.ReadWord(entry)|source.ReadByte(entry+2)<<16;
                var oy=source.ReadWord(entry+3);var ox=source.ReadWord(entry+5);var flags=source.ReadByte(entry+7);
                var size=(source.ReadByte(pointer)&1)==0?8:16;var pieces=new List<int>();
                for(var i=1;i<1024&&source.ReadByte(pointer+i)!=128;i+=4)pieces.Add(i);
                foreach(var i in pieces.AsEnumerable().Reverse())
                {
                    var py=(oy+(sbyte)source.ReadByte(pointer+i))&255;
                    var px=source.ReadByte(pointer+i+3);if((flags&64)!=0)px=(byte)(248-px);
                    var left=ox+(sbyte)px;var attributes=((source.ReadByte(pointer+i+2)^flags)&254)|(source.ReadByte(pointer+i+2)&1)|(flags&1);
                    var tile=source.ReadByte(pointer+i+1)|((attributes&1)<<8);
                    for(var y=0;y<size;y++)for(var x=0;x<size;x++)
                    {
                        var dx=left+x;var dy=py+y;if((uint)dx>=256||(uint)dy>=224)continue;
                        var xx=(attributes&64)==0?x:size-1-x;var yy=(attributes&128)==0?y:size-1-y;
                        var t=((tile&0x1F0)|((tile+xx/8)&15))+yy/8*16;
                        var off=((t*32+(yy&7)*2)-0x2000)&65535;var bit=7-(xx&7);if(off+17>=overlayTiles.Length)continue;
                        var c=((overlayTiles[off]>>bit)&1)|(((overlayTiles[off+1]>>bit)&1)<<1)|(((overlayTiles[off+16]>>bit)&1)<<2)|(((overlayTiles[off+17]>>bit)&1)<<3);
                        if(c==0)continue;var pal=((attributes>>1)&7)*32+c*2;
                        Pixel(rgba,(dy*256+dx)*4,objPalette[pal]|objPalette[pal+1]<<8);
                    }
                }
            }
            image(data.ArrivalOverlays[frame],256,224,rgba,0,0);
        }
    }
    private static void Pixel(byte[] rgba,int target,int bgr)
    {
        for(var c=0;c<3;c++){var value=(bgr>>(c*5))&31;rgba[target+c]=(byte)((value<<3)|(value>>2));}rgba[target+3]=255;
    }
}
