using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

// Resolve original scene12/class3 into ordinary PC image/affine-frame data.
internal static class PcEarthPartyConverter
{
    internal static void Populate(PcGameData game,OriginalEffectData source,Action<string,int,int,byte[],int,int> image)
    {
        var data=new PcEarthPartyData{ApproachImage="story/goku-approach",ApproachOverlays=Enumerable.Range(0,12).Select(i=>$"story/goku-overlay/{i}").ToArray()};
        game.EarthParty=data;
        int Entry(int script)=>0x060000|source.ReadWord(0x06D109+script*2);
        var krillin=Entry(6);var yamcha=Entry(7);var tien=Entry(8);
        if(Entry(9)!=tien||source.ReadByte(krillin+10)!=0x1C||source.ReadByte(krillin+12)!=8||source.ReadByte(yamcha+15)!=8||source.ReadByte(tien+26)!=8||source.ReadByte(tien+29)!=8)
            throw new InvalidDataException("Recruitment construction source changed.");
        data.Recruits=[new(6,50,[source.ReadWord(krillin+4)],[-1],[source.ReadByte(krillin+11)],[source.ReadByte(krillin+9)]),
            new(7,51,[source.ReadWord(yamcha+7)],[source.ReadByte(yamcha+5)],[source.ReadByte(yamcha+14)],[source.ReadByte(yamcha+12)]),
            new(8,52,[source.ReadWord(tien+7),source.ReadWord(tien+14)],[source.ReadByte(tien+5),source.ReadByte(tien+12)],
                [source.ReadByte(tien+25),source.ReadByte(tien+28)],[source.ReadByte(tien+21),source.ReadByte(tien+23)]),
            new(9,53,[source.ReadWord(tien+7),source.ReadWord(tien+14)],[source.ReadByte(tien+5),source.ReadByte(tien+12)],
                [source.ReadByte(tien+25),source.ReadByte(tien+28)],[source.ReadByte(tien+21),source.ReadByte(tien+23)])];
        var memory=new EffectVmMemory(new byte[0x20000]);var loader=new OriginalGraphicsResourceLoader(source,memory);
        int Pointer(int table){var p=0x040000|source.ReadWord(table);return source.ReadWord(p)|source.ReadByte(p+2)<<16;}
        loader.LoadPlanar(Pointer(0x048FEF),0x9000);var tiles=memory.Bytes.Slice(0x9000,memory.ReadWord(0x89)).ToArray();
        // OriginalOpeningGraphics.DecodeLayout: byte literal/repeat/increment runs.
        var map=Enumerable.Repeat((byte)255,16384).ToArray();var cursor=0x040000|source.ReadWord(0x049049);var destination=0;var ended=false;
        int Word()=>source.ReadWord(cursor);
        for(var command=0;command<4096;command++)
        {
            var header=Word();if(header<32768){destination=header;cursor+=2;header=Word();}cursor+=2;
            var count=header&255;var mode=(header>>8)&3;if(mode==3){ended=true;break;}
            var value=Word();if(mode is 1 or 2)cursor++;
            for(var i=0;i<(count==0?65536:count);i++)
            {
                if(mode==0){value=Word();cursor++;}
                if(destination<32768)map[destination/2]=(byte)value;
                destination=(destination+2)&65535;if(mode==2)value=(value+1)&65535;
            }
        }
        if(!ended)throw new InvalidDataException("Unterminated Goku approach layout.");
        var palette=Pointer(0x0490A3);var bitmap=new byte[1024*1024*4];
        for(var y=0;y<1024;y++)for(var x=0;x<1024;x++)
        {
            var tile=map[(y/8)*128+x/8];var off=tile*32+(y&7)*2;var bit=7-(x&7);var color=0;
            if(off+17<tiles.Length)color=((tiles[off]>>bit)&1)|(((tiles[off+1]>>bit)&1)<<1)|(((tiles[off+16]>>bit)&1)<<2)|(((tiles[off+17]>>bit)&1)<<3);
            Pixel(bitmap,(y*1024+x)*4,source.ReadWord(palette+color*2));
        }
        image(data.ApproachImage,1024,1024,bitmap,0,0);
        // 04:8B7D retains byte sine rounding, dynamic center and two-frame
        // matrix/scale ordering. Full fades/window/audio/RNG remain separate work.
        var frames=new List<PcArrivalFrame>();var scale=1024;var angle=(ushort)(sbyte)source.ReadByte(0x048A8F);var stage=0;var cx=128;var cy=128;
        int Coefficient(int phase,bool reverse)
        {var factor=source.ReadByte(0x0481FE+(phase&127));var value=(phase&127)==64?scale:factor*(scale>>8)+(factor*(scale&255)>>8);return (phase>=128)!=reverse?-value:value;}
        PcImageTransform Matrix(){var phase=angle&255;return new(Coefficient((phase+64)&255,false),Coefficient(phase,false),Coefficient(phase,true),Coefficient((phase+64)&255,false));}
        var matrix=Matrix();
        for(var tick=0;tick<2048;tick++)
        {
            frames.Add(new(matrix,cx,cy));matrix=Matrix();
            if(scale<0x120){cy=(cy+1)&65535;cx=(cx-1)&65535;}
            if(scale==0||scale>=32768)break;
            var row=0x040000|source.ReadWord(0x048D27+stage*2);
            if(source.ReadWord(row)>=scale&&stage<7)stage++;
            scale=(scale-source.ReadByte(row+2))&65535;if(scale>=32768)break;
            if(scale<0x140&&angle!=0)angle=(ushort)(angle+1);
        }
        if(frames.Count>=2048)throw new InvalidDataException("Unbounded Goku approach zoom.");data.ApproachFrames=frames.ToArray();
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
                var entry=0x13EB9F+source.ReadByte(0x048F62+frame*4+part)*8;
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
            image(data.ApproachOverlays[frame],256,224,rgba,0,0);
        }
        new PcFieldArtConverter(source).PopulateEarthGoku(game,image);
    }
    private static void Pixel(byte[] rgba,int target,int bgr)
    {for(var c=0;c<3;c++){var value=(bgr>>(c*5))&31;rgba[target+c]=(byte)((value<<3)|(value>>2));}rgba[target+3]=255;}
}
