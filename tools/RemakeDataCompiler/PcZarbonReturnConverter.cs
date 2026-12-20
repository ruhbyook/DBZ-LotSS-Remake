using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;
internal static class PcZarbonReturnConverter
{
    internal static void Upgrade(string reference,string previous,string destination)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial"))throw new IOException("Preserve previous content.");Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        using var parent=new PcContent(previous,intermediateFormat:31);using var old=ZipFile.OpenRead(previous);using var json=old.GetEntry("game.json")!.Open();var game=JsonSerializer.Deserialize<PcGameData>(json)!;
        if(old.Entries.Count!=game.Images.Count+1)throw new InvalidDataException("Unexpected parent entries.");var source=new OriginalEffectData(File.ReadAllBytes(reference));
        if(source.ReadWord(0x06DFAE+8*2)!=0xE006||source.ReadWord(0x06DFAE+9*2)!=0xE016||source.ReadWord(0x03B6A8+38*2)!=0xC0D2||source.ReadWord(0x03B6A8+39*2)!=0xC11A)throw new InvalidDataException("Unexpected Zarbon aftermath source.");
        var d=game.Zarbon.Return;d.Routes=new[]{8,9}.Select(id=>
        {
            var list=0x060000|source.ReadWord(0x06DFAE+id*2);var result=new List<PcFlightSegment>();
            for(var i=0;i<16;i++,list+=3){var direction=source.ReadByte(list);if(direction==255)return result.ToArray();var speed=source.ReadByte(list+1);var duration=source.ReadByte(list+2);if(direction>3||speed==0||duration==0)throw new InvalidDataException("Invalid flight segment.");result.Add(new(direction,speed,duration));}
            throw new InvalidDataException("Unterminated flight route.");
        }).ToArray();
        d.TransitionPoses=Enumerable.Range(0,4).Select(i=>source.ReadByte(0x0183BD+i*3)).ToArray();d.StreakPoses=Enumerable.Range(0,4).Select(i=>source.ReadByte(0x0183B8+i)).ToArray();
        var map=game.Map(11);var original=new OriginalFieldMap(source,11);d.ShadowColumns=map.Width/32;d.ShadowHeights=new byte[d.ShadowColumns*(map.Height/32)];
        for(var y=0;y<map.Height;y+=32)for(var x=0;x<map.Width;x+=32){var tile=original.Sample(x,y)!.Value.Metatile;var index=((tile>>1)&15)|((tile>>2)&0xFF0);d.ShadowHeights[y/32*d.ShadowColumns+x/32]=source.ReadByte(0x0186D8+index);}
        var preserved=game.Images.Count;game.Format="lotss-pc-content-32";game.PreviousContentIdentities=game.PreviousContentIdentities.Append(parent.Identity).Distinct(StringComparer.Ordinal).ToArray();
        try
        {
            using(var archive=ZipFile.Open(destination+".partial",ZipArchiveMode.Create))
            {
                void Write(string name,byte[] bytes){using var stream=archive.CreateEntry(name,CompressionLevel.Fastest).Open();stream.Write(bytes);}
                foreach(var image in game.Images)Write(image.Entry,parent.Pixels(image.Id));var art=new PcFieldArtConverter(source);
                var gfx=new OriginalFieldGraphics(source,false);gfx.LoadGroup(1);gfx.LoadGroup(11);gfx.LoadGroup(9);gfx.LoadGroup(5);
                var memory=new EffectVmMemory(new byte[0x20000]);memory.WriteByte(0x1D2,1);memory.WriteByte(0x1D3,11);gfx.LoadPalettes(memory);var vram=gfx.Vram.ToArray();var palette=memory.Bytes.Span.Slice(0x300,256).ToArray();
                void Image(string id,int pointer,int bank,int flip=0,bool flipLayoutX=false)
                {var image=art.Layout(pointer,vram,palette,bank,flip,flipLayoutX);var path="images/"+id+".rgba";game.Images.Add(new(id,path,image.Width,image.Height,image.X,image.Y,Convert.ToHexString(SHA256.HashData(image.Pixels)),image.Priority));Write(path,image.Pixels);}
                var list=0x020000|source.ReadWord(0x028002);for(var pose=0;pose<25;pose++){var pointer=0x020000|source.ReadWord(list+pose*2);Image(d.Player(pose),pointer,0);Image(d.Player(pose,true),pointer,0,64,true);}
                for(var facing=0;facing<4;facing++)Image(d.Streak(facing),0x020000|source.ReadWord(list+d.StreakPoses[facing]*2),0,source.ReadByte(0x0183A4+facing),facing==3);
                gfx=new OriginalFieldGraphics(source,false);gfx.LoadGroup(1);gfx.LoadGroup(17);gfx.LoadGroup(3);memory.WriteByte(0x1D3,17);gfx.LoadPalettes(memory);vram=gfx.Vram.ToArray();palette=memory.Bytes.Span.Slice(0x300,256).ToArray();
                var pods=0x020000|source.ReadWord(0x02806C+5*2);Image(d.Pod,0x020000|source.ReadWord(pods+2*2),1);
                Write("game.json",JsonSerializer.SerializeToUtf8Bytes(game));
            }
            using(var verified=new PcContent(destination+".partial"))Console.WriteLine($"Validated{game.Images.Count} images,{preserved} preserved,source5+1 flight segments,50 player/four streak/one pod poses.");
            File.Move(destination+".partial",destination);File.WriteAllText(destination+".conversion.json",JsonSerializer.Serialize(new{game.Format,Images=game.Images.Count,PreservedImages=preserved,CpuExecuted=false,CopiesCartridge=false,ParentSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(previous))),OutputSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(destination)))},new JsonSerializerOptions{WriteIndented=true}));
        }
        catch{if(File.Exists(destination+".partial"))File.Delete(destination+".partial");throw;}
    }
}
