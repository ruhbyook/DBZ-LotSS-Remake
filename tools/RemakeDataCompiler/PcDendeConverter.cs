using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;
internal static class PcDendeConverter
{
    internal static void Upgrade(string reference,string previous,string destination,string media)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial"))throw new IOException("Preserve prior packs.");Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        using var parent=new PcContent(previous,intermediateFormat:39);using var old=ZipFile.OpenRead(previous);using var json=old.GetEntry("game.json")!.Open();var game=JsonSerializer.Deserialize<PcGameData>(json)!;var source=new OriginalEffectData(File.ReadAllBytes(reference));
        var movies=Enumerable.Range(0,4).Select(v=>ZipFile.OpenRead(Path.Combine(media,$"porunga11480-v{v}.zip"))).ToArray();
        try
        {
        var clip=new PcDendeData{Variants=movies.Select(movie=>{using var stream=movie.GetEntry("manifest.json")!.Open();return JsonSerializer.Deserialize<PcDendeClip>(stream)!;}).ToArray()};
        if(clip.Variants.Where((c,i)=>c.Frames.Length!=new[]{1298,1309,1492,1503}[i]||c.Pauses.Length!=new[]{9,11,14,16}[i]||c.GiftFrame!=((i&1)!=0?699:-1)||c.Pauses.Any(p=>p.ResumeFrame!=p.Frame+1)).Any()||source.ReadWord(0x06FCDF+22*4)!=1136||source.ReadWord(0x06FCE1+22*4)!=2480||source.ReadWord(0x03EA34)!=0x16C9||source.ReadByte(0x03EA38)!=0x22)throw new InvalidDataException("Unexpected conditional Porunga media/source.");
        clip.Routes=new[]{11,12}.Select(id=>
        {
            var pointer=0x060000|source.ReadWord(0x06DFAE+id*2);var segments=new List<PcFlightSegment>();
            for(var i=0;i<16;i++,pointer+=3){var dir=source.ReadByte(pointer);if(dir==255)return segments.ToArray();if(dir>3||source.ReadByte(pointer+1)==0||source.ReadByte(pointer+2)==0)throw new InvalidDataException("Invalid Dende flight route.");segments.Add(new(dir,source.ReadByte(pointer+1),source.ReadByte(pointer+2)));}throw new InvalidDataException("Unterminated Dende route.");
        }).ToArray();
        clip.ShadowHeights=new[]{16,22}.Select(id=>{var map=game.Map(id);var original=new OriginalFieldMap(source,(byte)id);var heights=new byte[map.Width/32*(map.Height/32)];for(var y=0;y<map.Height;y+=32)for(var x=0;x<map.Width;x+=32){var tile=original.Sample(x,y)!.Value.Metatile;var index=((tile>>1)&15)|((tile>>2)&0xFF0);heights[y/32*(map.Width/32)+x/32]=source.ReadByte(0x0186D8+index);}return heights;}).ToArray();
        var preserved=game.Images.Count;game.Dende=clip;game.Format="lotss-pc-content-40";game.PreviousContentIdentities=game.PreviousContentIdentities.Append(parent.Identity).Distinct(StringComparer.Ordinal).ToArray();
        try
        {
            using(var output=ZipFile.Open(destination+".partial",ZipArchiveMode.Create))
            {
                void Write(string name,byte[] bytes){using var stream=output.CreateEntry(name,CompressionLevel.Fastest).Open();stream.Write(bytes);}
                foreach(var image in game.Images)Write(image.Entry,parent.Pixels(image.Id));
                foreach(var id in clip.Variants.SelectMany(c=>c.Frames).Distinct(StringComparer.Ordinal))
                {
                    const string prefix="story/namek/porunga/";if(!id.StartsWith(prefix,StringComparison.Ordinal)||id.Length!=prefix.Length+64)throw new InvalidDataException("Invalid Porunga media id.");using var input=movies.Select(movie=>movie.GetEntry("images/"+id+".rgba")).First(entry=>entry is not null)!.Open();using var bytes=new MemoryStream();input.CopyTo(bytes);var pixels=bytes.ToArray();var hash=Convert.ToHexString(SHA256.HashData(pixels));if(pixels.Length!=256*224*4||hash!=id[prefix.Length..])throw new InvalidDataException("Invalid Porunga fixed pixels.");var entry="images/"+id+".rgba";game.Images.Add(new(id,entry,256,224,0,0,hash));Write(entry,pixels);
                }
                var art=new PcFieldArtConverter(source);var playerList=0x020000|source.ReadWord(0x028002);
                foreach(var group in new[]{17,19})
                {
                    var gfx=new OriginalFieldGraphics(source,false);gfx.LoadGroup(1);gfx.LoadGroup((byte)group);var m=new EffectVmMemory(new byte[0x20000]);m.WriteByte(0x1D2,1);m.WriteByte(0x1D3,group);gfx.LoadPalettes(m);var vram=gfx.Vram.ToArray();var palette=m.Bytes.Span.Slice(0x300,256).ToArray();
                    void Image(string id,int pointer,int bank,int flip=0,bool mirror=false)
                    {var image=art.Layout(pointer,vram,palette,bank,flip,mirror,flipLayoutY:(flip&128)!=0);var entry="images/"+id+".rgba";game.Images.Add(new(id,entry,image.Width,image.Height,image.X,image.Y,Convert.ToHexString(SHA256.HashData(image.Pixels)),image.Priority));Write(entry,image.Pixels);}
                    for(var p=0;p<25;p++){var pointer=0x020000|source.ReadWord(playerList+p*2);Image(clip.Player(group,p),pointer,0);Image(clip.Player(group,p,true),pointer,0,64,true);}
                    for(var f=0;f<4;f++)Image(clip.Streak(group,f),0x020000|source.ReadWord(playerList+game.Zarbon.Return.StreakPoses[f]*2),0,source.ReadByte(0x0183A4+f),f==3);
                    if(group==17){var actors=0x020000|source.ReadWord(0x02806C+41*2);for(var p=0;p<2;p++)Image(clip.Actor(p),0x020000|source.ReadWord(actors+p*2),1);}
                }
                Write("game.json",JsonSerializer.SerializeToUtf8Bytes(game));
            }
            using(var check=new PcContent(destination+".partial",intermediateFormat:40))Console.WriteLine($"Validated {game.Images.Count} images/{preserved} preserved,four conditional Porunga movies,110 native field poses.");
            File.Move(destination+".partial",destination);File.WriteAllText(destination+".conversion.json",JsonSerializer.Serialize(new{game.Format,Images=game.Images.Count,PreservedImages=preserved,MovieFrames=clip.Variants.Select(c=>c.Frames.Length).ToArray(),InteractivePauses=clip.Variants.Select(c=>c.Pauses.Length).ToArray(),GiftFrames=clip.Variants.Select(c=>c.GiftFrame).ToArray(),FieldPoses=110,FixedMediaOfflineSourceCpuExecuted=true,ConversionCpuExecuted=false,RuntimeCpuRequired=false,ParentSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(previous))),MediaSha256=Enumerable.Range(0,4).Select(v=>Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(media,$"porunga11480-v{v}.zip"))))).ToArray(),OutputSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(destination)))},new JsonSerializerOptions{WriteIndented=true}));
        }
        catch{if(File.Exists(destination+".partial"))File.Delete(destination+".partial");throw;}
        }finally{foreach(var movie in movies)movie.Dispose();}
    }
}
