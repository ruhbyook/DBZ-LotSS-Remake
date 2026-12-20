using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

internal static class PcNamekVillageConverter
{
    internal static void Populate(PcGameData game,OriginalEffectData source,Action<string,int,int,byte[],int,int> image)
    {
        game.NamekVillage=new(){Ally=source.ReadByte(0x008AE5+11),FirstScenario=source.ReadByte(0x04BCC5),FirstEffect=source.ReadByte(0x05C522),FirstActor=source.ReadByte(0x05C550),FirstTarget=source.ReadByte(0x05C555)};
        var memory=new EffectVmMemory(new byte[0x20000]);var loader=new OriginalGraphicsResourceLoader(source,memory);
        loader.LoadPlanar(0x13C87D,0x9000);var vram=new byte[65536];memory.Bytes.Slice(0x9000,memory.ReadWord(0x89)).CopyTo(vram);
        var palette=new byte[256];for(var i=0;i<64;i++)palette[128+i]=source.ReadByte(0x13E542+i);
        var art=new PcFieldArtConverter(source);
        foreach(var part in new[]{(game.NamekVillage.FirstImage,0x04F4C3),(game.NamekVillage.SecondImage,0x04F5B9)})
        {if(game.Images.Any(i=>i.Id==part.Item1))continue;var decoded=art.Layout(part.Item2,vram,palette,0,8);image(part.Item1,decoded.Width,decoded.Height,decoded.Pixels,decoded.X,decoded.Y);}
    }
}
