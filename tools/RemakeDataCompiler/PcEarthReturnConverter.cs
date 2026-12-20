using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

internal static class PcEarthReturnConverter
{
    internal static void Populate(PcGameData game,OriginalEffectData source,Action<string,int,int,byte[],int,int> image)
    {
        var entry=0x060000|source.ReadWord(0x06D109+0x4E*2);
        if(source.ReadByte(entry)!=5)throw new InvalidDataException("Earth entry message owner changed.");
        game.EarthReturn=new(){PreludeCaption=source.ReadWord(0x04D937+7*2),FollowingCaption=source.ReadWord(0x04D937+9*2),
            HumanActors=Enumerable.Range(3,4).Select(i=>(int)source.ReadByte(0x008AE5+i)).ToArray(),
            EntryMessage=source.ReadWord(entry+1),HouseImage="story/revival-house",DragonImage="story/revival-dragon",EmergingImage="story/revival-emerging",
            HeadImages=["story/revival-head/0","story/revival-head/1"],
            ArrivalActors=[new(11,0x120,0x58,0),new(19,0x140,0x38,0)]};
        var memory=new EffectVmMemory(new byte[0x20000]);var loader=new OriginalGraphicsResourceLoader(source,memory);
        var tiles=new byte[65536];
        void Load(int pointer,int destination)
        {loader.LoadPlanar(pointer,0x9000);memory.Bytes.Span.Slice(0x9000,memory.ReadWord(0x89)).CopyTo(tiles.AsSpan(destination));}
        Load(0x098000,0xE000);Load(0x0983FA,0x6000);Load(0x13B98E,0);Load(0x09AA7A,0xA000);
        var colors=new ushort[256];var paletteIndex=source.ReadByte(0x02E47B+4);
        var paletteEntry=0x02E4AA+paletteIndex*3;var palette=source.ReadWord(paletteEntry)|source.ReadByte(paletteEntry+2)<<16;
        for(var i=0;i<128;i++)colors[i]=(ushort)source.ReadWord(palette+i*2);
        for(var i=0;i<32;i++)colors[80+i]=(ushort)source.ReadWord(0x08E7A4+i*2);
        void Layout(string name,int pointer,int graphicsBase,int bits,bool dragon=false)
        {
            if(dragon)for(var i=0;i<48;i++)colors[64+i]=(ushort)source.ReadWord(0x08E784+i*2);
            for(var i=0;i<0x800;i+=2)memory.WriteWord(0x4000+i,255);
            new OriginalStoryTileLayout(source,memory).Load(pointer,0x4000);
            var rgba=new byte[256*256*4];
            for(var y=0;y<256;y++)for(var x=0;x<256;x++)
            {
                var tile=memory.ReadWord(0x4000+((y/8)*32+x/8)*2);if((tile&1023)==255)continue;
                var xx=(x&7)^((tile&0x4000)!=0?7:0);var yy=(y&7)^((tile&0x8000)!=0?7:0);
                var address=graphicsBase+(tile&1023)*bits*8+yy*2;var bit=7-xx;var color=0;
                for(var plane=0;plane<bits;plane++)color|=((tiles[(address+plane/2*16+plane%2)&65535]>>bit)&1)<<plane;
                if(color==0)continue;var rgb=colors[(((tile>>10)&7)*(1<<bits)+color)&255];var target=(y*256+x)*4;
                for(var c=0;c<3;c++){var value=(rgb>>(c*5))&31;rgba[target+c]=(byte)((value<<3)|(value>>2));}rgba[target+3]=255;
            }
            image(name,256,256,rgba,0,0);
        }
        Layout(game.EarthReturn.HouseImage,0x04E40D,0xA000,4);
        Layout(game.EarthReturn.EmergingImage,0x04DE9F,0xA000,4,true);
        Layout(game.EarthReturn.DragonImage,0x04E2CF,0xA000,4,true);
        var art=new PcFieldArtConverter(source);var objectPalette=new byte[256];
        for(var i=0;i<64;i++)objectPalette[i]=source.ReadByte(0x13E4A1+i);
        for(var frame=0;frame<2;frame++)
        {
            var layout=0x040000|source.ReadWord(0x04B538+frame*2);var head=art.Layout(layout,tiles,objectPalette,0);
            image(game.EarthReturn.HeadImages[frame],head.Width,head.Height,head.Pixels,head.X,head.Y);
        }
        art.PopulateEarthReturn(game,image);
    }
}
