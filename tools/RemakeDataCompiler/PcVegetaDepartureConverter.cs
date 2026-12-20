using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeDataCompiler;

internal static class PcVegetaDepartureConverter
{
    internal static void Populate(PcGameData game,OriginalEffectData source,Action<string,int,int,byte[],int,int> image)
    {
        var placement=0x040000|source.ReadWord(0x049C32+7*2);var player=0x040000|source.ReadWord(0x0497FC+2*2);
        PcStoryActor Actor(int selector)
        {var p=0x040000|source.ReadWord(0x049744+selector*2);return new(source.ReadByte(p),source.ReadWord(p+1),source.ReadByte(p+3),source.ReadByte(p+4));}
        PcStoryActor Object(int selector)
        {var p=0x040000|source.ReadWord(0x0498B6+selector*2);return new(source.ReadByte(p)&31,source.ReadWord(p+1),source.ReadWord(p+3),0);}
        var memory=new EffectVmMemory(new byte[0x20000]);memory.WriteByte(0x716,0x82);memory.WriteByte(0x29,15);var fade=new List<byte>();
        var services=new OriginalFrameServices(source,memory);
        while(memory.ReadByte(0x716)!=0&&fade.Count<100){services.ExecuteScreenFade();fade.Add((byte)memory.ReadByte(0x29));}
        var ids=new List<string>();var converter=new PcFieldArtConverter(source);
        void Export(string id,int pointer,int group,int objects,int bank)
        {
            ids.Add(id);if(game.Images.Any(i=>i.Id==id))return;
            var resources=converter.Resources(group,objects,false);var decoded=converter.Layout(pointer,resources.Vram,resources.Palette,bank);
            image(id,decoded.Width,decoded.Height,decoded.Pixels,decoded.X,decoded.Y);game.Images[^1]=game.Images[^1] with{Priority=decoded.Priority};
        }
        var vegeta=Actor(2);var kai=Actor(4);var pod=Object(3);var cutaway=Object(4);
        foreach(var pose in new[]{0,6,7})
        {var table=0x020000|source.ReadWord(0x02806C+vegeta.Type*2);Export($"story/departure/vegeta/{pose}",0x020000|source.ReadWord(table+pose*2),0,9,1);}
        for(var pose=0;pose<2;pose++)
        {var table=0x020000|source.ReadWord(0x02806C+kai.Type*2);Export($"story/departure/kai/{pose}",0x020000|source.ReadWord(table+pose*2),8,8,1);}
        var playerTable=0x020000|source.ReadWord(0x028000);var facing=source.ReadByte(player+7);var standing=game.StandingPoses[facing];
        Export("story/departure/goku",0x020000|source.ReadWord(playerTable+standing*2),0,9,0);
        Export("story/departure/pod",0x020000|source.ReadWord(0x02802E+pod.Type*2),0,9,1);
        Export("story/departure/cutaway-object",0x020000|source.ReadWord(0x02802E+cutaway.Type*2),8,8,1);
        game.VegetaDeparture=new(){Setting=new(7,source.ReadByte(placement+4),source.ReadWord(placement),source.ReadWord(placement+2),source.ReadWord(player+1),source.ReadWord(player+3),facing),
            Vegeta=vegeta,KingKai=kai,Pod=pod,CutawayObject=cutaway,Caption=source.ReadWord(0x04D937+12*2),NextCinematic=source.ReadByte(0x04D997+12),FadeOut=fade.ToArray(),Images=ids.ToArray()};
    }
}
