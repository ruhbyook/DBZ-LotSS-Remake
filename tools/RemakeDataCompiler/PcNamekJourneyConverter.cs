using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeDataCompiler;

internal static class PcNamekJourneyConverter
{
    internal static void Populate(PcGameData game,OriginalEffectData source,Action<string,int,int,byte[],int,int> image)
    {
        var result=new PcNamekJourneyData{FollowingCaption=source.ReadWord(0x04D937+26)};game.NamekJourney=result;
        var m=new EffectVmMemory(new byte[0x20000]);var loader=new OriginalGraphicsResourceLoader(source,m);var art=new PcFieldArtConverter(source);
        loader.LoadPlanar(0x0983FA,0x9000);var tiles=m.Bytes.Slice(0x9000,m.ReadWord(0x89)).ToArray();
        void World(string id,int resource,int palette)
        {
            if(game.Images.Any(i=>i.Id==id))return;loader.LoadRaw(resource);var length=m.ReadWord(0x89);var rgba=new byte[512*256*4];
            for(var y=0;y<256;y++)for(var x=0;x<512;x++)
            {
                var cell=(x/256)*2048+((y/8)*32+(x/8)%32)*2;var tile=cell+1<length?m.ReadWord(0x9000+cell)|0x1000:0;
                var xx=(x&7)^((tile&0x4000)!=0?7:0);var yy=(y&7)^((tile&0x8000)!=0?7:0);var at=(tile&1023)*32+yy*2;var bit=7-xx;
                var c=at+17<tiles.Length?((tiles[at]>>bit)&1)|(((tiles[at+1]>>bit)&1)<<1)|(((tiles[at+16]>>bit)&1)<<2)|(((tiles[at+17]>>bit)&1)<<3):0;
                if(c==0)continue;var index=(((tile>>10)&7)-4)*16+c;if(index<0||index>=48)continue;var rgb=source.ReadWord(palette+index*2);var p=(y*512+x)*4;
                for(var k=0;k<3;k++){var v=(rgb>>(k*5))&31;rgba[p+k]=(byte)((v<<3)|(v>>2));}rgba[p+3]=255;
            }
            image(id,512,256,rgba,0,0);
        }
        World(result.DepartureImage,0x0AD3B7,0x08DE04);World(result.ArrivalImage,0x0AD5D4,0x08DE84);
        if(!game.Images.Any(i=>i.Id==result.ShipImage))
        {
            loader.LoadPlanar(0x13AE64,0x9000);var vram=new byte[65536];m.Bytes.Slice(0x9000,m.ReadWord(0x89)).CopyTo(vram);
            var palette=new byte[256];for(var i=0;i<64;i++)palette[i]=source.ReadByte(0x13E461+i);
            var entry=0x13EB9F+0x3A*8;var pointer=source.ReadWord(entry)|(source.ReadByte(entry+2)<<16);var d=art.Layout(pointer,vram,palette,0);
            image(result.ShipImage,d.Width,d.Height,d.Pixels,d.X,d.Y);
        }
        PopulateSpace(game,source,image);
        if(!game.Images.Any(i=>i.Id==result.CapsuleImage))
        {var res=art.Resources(1,11,false);var d=art.Layout(0x020000|source.ReadWord(0x02802E+22*2),res.Vram,res.Palette,1);image(result.CapsuleImage,d.Width,d.Height,d.Pixels,d.X,d.Y);}
    }
    internal static void PopulateSpace(PcGameData game,OriginalEffectData source,Action<string,int,int,byte[],int,int> image)
    {
        var a=game.NamekJourney;a.SpaceNearImage="story/namek/space-near";a.SpaceFarImage="story/namek/space-far";a.ShadowImage="story/namek/launch-shadow";
        var m=new EffectVmMemory(new byte[0x20000]);var loader=new OriginalGraphicsResourceLoader(source,m);loader.LoadPlanar(0x13E5A2,0x9000);var tiles=m.Bytes.Slice(0x9000,m.ReadWord(0x89)).ToArray();
        loader.LoadPlanar(0x088000,0x9000);loader.LoadRaw(0x13E7BD);
        foreach(var near in new[]{true,false})
        {
            var rgba=new byte[256*256*4];
            for(var y=0;y<256;y++)for(var x=0;x<256;x++)
            {
                var cell=(y/8*32+x/8)*2;var tile=m.ReadWord(0x9000+(near?cell:cell&1023));
                if(near){if(tile<24||tile>=32)tile=24;}else if(tile>=24)tile=0;
                var at=tile*32+(y&7)*2;var bit=7-(x&7);var c=((tiles[at]>>bit)&1)|(((tiles[at+1]>>bit)&1)<<1)|(((tiles[at+16]>>bit)&1)<<2)|(((tiles[at+17]>>bit)&1)<<3);if(c==0)continue;
                var rgb=source.ReadWord(0x13E582+c*2);var p=(y*256+x)*4;for(var k=0;k<3;k++){var v=(rgb>>(k*5))&31;rgba[p+k]=(byte)(v<<3|v>>2);}rgba[p+3]=255;
            }
            image(near?a.SpaceNearImage:a.SpaceFarImage,256,256,rgba,0,0);
        }
        loader.LoadPlanar(0x13AE64,0x9000);var vram=new byte[65536];m.Bytes.Slice(0x9000,m.ReadWord(0x89)).CopyTo(vram);var palette=new byte[256];for(var i=0;i<64;i++)palette[i]=source.ReadByte(0x13E461+i);
        var entry=0x13EB9F;var pointer=source.ReadWord(entry)|source.ReadByte(entry+2)<<16;var d=new PcFieldArtConverter(source).Layout(pointer,vram,palette,0);
        image(a.ShadowImage,d.Width,d.Height,d.Pixels,d.X-source.ReadWord(entry+5),d.Y-source.ReadWord(entry+3));
    }

}
