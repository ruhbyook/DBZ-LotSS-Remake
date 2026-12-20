using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

internal static class PcEarlyStoryConverter
{
    internal static void Populate(PcGameData game, OriginalEffectData data, Action<string,int,int,byte[],int,int> image)
    {
        var actors = new List<PcStoryActor>(); var at = 0x040000 | data.ReadWord(0x049744);
        while (data.ReadByte(at) < 128)
        { actors.Add(new(data.ReadByte(at), data.ReadWord(at+1), data.ReadByte(at+3), data.ReadByte(at+4))); at += 5; }
        var pods = new List<PcStoryActor>(); at = 0x040000 | data.ReadWord(0x0498B6);
        while (data.ReadByte(at) < 128)
        { pods.Add(new(data.ReadByte(at)&31, data.ReadWord(at+1), data.ReadWord(at+3), 0)); at += 5; }
        PcStorySetting Setting(int id)
        {
            var p = 0x040000 | data.ReadWord(0x049C32 + id*2);
            var s = 0x040000 | data.ReadWord(0x0497FC + (id == 3 ? 2 : 0));
            return new(id, data.ReadByte(p+4), data.ReadWord(p), data.ReadWord(p+2), data.ReadWord(s+1), data.ReadWord(s+3), data.ReadByte(s+7));
        }
        game.EarlyStory = new() { Captions = Enumerable.Range(0,7).Select(i => (int)data.ReadWord(0x04D937+i*2)).ToArray(),
            Settings = [Setting(1),Setting(3)], Actors = actors.ToArray(), Pods = pods.ToArray(), SpaceImage = "story/saiyan-space" };
        // Decode the ordinary space tile art once. Runtime draws a PC bitmap;
        // there is no Mode1, VRAM, SPC or cartridge reader in the game.
        var memory = new DbzLotss.RemakeCore.Content.Effects.EffectVmMemory(new byte[0x20000]);
        var loader = new OriginalGraphicsResourceLoader(data,memory); loader.LoadPlanar(0x13E5A2,0x9000);
        var graphics = memory.Bytes.Slice(0x9000,memory.ReadWord(0x89)).ToArray();
        // Caption font loading precedes the raw map in the original scene.
        // Preserve its scratch tail beyond the raw resource length.
        loader.LoadPlanar(0x088000,0x9000);
        loader.LoadRaw(0x13E7BD);
        var rgba = new byte[256*256*4];
        for (var y=0;y<256;y++) for(var x=0;x<256;x++)
        {
            var cell = ((y/8)*32+x/8)*2;
            var lower=memory.ReadWord(0x9000+(cell&1023));if(lower>=24)lower=0;
            var upper=memory.ReadWord(0x9000+cell);if(upper<24||upper>=32)upper=24;
            int Color(int tile)
            {
                var address=tile*32+(y&7)*2;var bit=7-(x&7);
                return ((graphics[address]>>bit)&1)|(((graphics[address+1]>>bit)&1)<<1)|(((graphics[address+16]>>bit)&1)<<2)|(((graphics[address+17]>>bit)&1)<<3);
            }
            var color=Color(upper);if(color==0)color=Color(lower);
            var rgb=data.ReadWord(0x13E582+color*2);var target=(y*256+x)*4;
            for(var c=0;c<3;c++){var v=(rgb>>(c*5))&31;rgba[target+c]=(byte)((v<<3)|(v>>2));}rgba[target+3]=255;
        }
        image(game.EarlyStory.SpaceImage,256,256,rgba,0,0);
        new PcFieldArtConverter(data).PopulateStory(game,image);
    }
}
