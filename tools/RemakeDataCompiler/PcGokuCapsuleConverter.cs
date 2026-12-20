using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;
internal static class PcGokuCapsuleConverter
{
    internal static void Upgrade(string reference,string previous,string media,string destination)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial"))throw new IOException("Preserve existing assets.");Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        using var parent=new PcContent(previous,intermediateFormat:34);using var old=ZipFile.OpenRead(previous);using var input=old.GetEntry("game.json")!.Open();var game=JsonSerializer.Deserialize<PcGameData>(input)!;
        using var movie=ZipFile.OpenRead(media);using var manifest=movie.GetEntry("manifest.json")?.Open()??throw new InvalidDataException("Missing capsule manifest.");var clip=JsonSerializer.Deserialize<PcGokuCapsuleData>(manifest)!;
        var unique=clip.Frames.ToHashSet(StringComparer.Ordinal);
        if(clip.Frames.Length!=1102||!clip.Pauses.Select(p=>p.Frame).SequenceEqual(new[]{649,769,799})||clip.Pauses.Any(p=>p.ResumeFrame!=p.Frame+1)||old.Entries.Count!=game.Images.Count+1||movie.Entries.Count!=unique.Count+1||movie.Entries.Select(e=>e.FullName).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=movie.Entries.Count)throw new InvalidDataException("Unexpected capsule media boundaries.");
        var source=new OriginalEffectData(File.ReadAllBytes(reference));if(source.ReadWord(0x06D109+50*2)!=0xD97A||source.ReadByte(0x06D9AE)!=16)throw new InvalidDataException("Unexpected capsule source.");
        var preserved=game.Images.Count;game.GokuCapsule=clip;game.Format="lotss-pc-content-35";game.PreviousContentIdentities=game.PreviousContentIdentities.Append(parent.Identity).Distinct(StringComparer.Ordinal).ToArray();
        try
        {
            using(var archive=ZipFile.Open(destination+".partial",ZipArchiveMode.Create))
            {
                void Write(string name,byte[] bytes){using var stream=archive.CreateEntry(name,CompressionLevel.Fastest).Open();stream.Write(bytes);}
                void Image(string id,int w,int h,int x,int y,byte[] pixels,byte[]? priority=null)
                {var entry="images/"+id+".rgba";game.Images.Add(new(id,entry,w,h,x,y,Convert.ToHexString(SHA256.HashData(pixels)),priority));Write(entry,pixels);}
                foreach(var image in game.Images)Write(image.Entry,parent.Pixels(image.Id));
                foreach(var id in unique.Order(StringComparer.Ordinal))
                {
                    const string prefix="story/namek/goku-capsule/";if(!id.StartsWith(prefix,StringComparison.Ordinal)||id.Length!=prefix.Length+64||game.Images.Any(i=>i.Id==id))throw new InvalidDataException("Invalid capsule image identity.");
                    using var stream=movie.GetEntry("images/"+id+".rgba")?.Open()??throw new InvalidDataException("Missing capsule image.");using var buffer=new MemoryStream();stream.CopyTo(buffer);var pixels=buffer.ToArray();
                    if(pixels.Length!=256*224*4||Convert.ToHexString(SHA256.HashData(pixels))!=id[prefix.Length..])throw new InvalidDataException("Invalid capsule pixels.");Image(id,256,224,0,0,pixels);
                }
                // CGADSUB82 selects BG2 subtraction,without bit6 halving.
                // Preserve historical image hashes;point new metadata at the
                // corrected effect and the original atlas when fixed color=0.
                var atlas=parent.Image(game.Map(16).Atlas);var subtraction=parent.Pixels(atlas.Id).ToArray();
                for(var i=0;i<subtraction.Length;i+=4)for(var c=0;c<3;c++){var channel=Math.Max(0,(subtraction[i+c]>>3)-12);subtraction[i+c]=(byte)((channel<<3)|(channel>>2));}
                game.GinyuField.FrozenAtlas="story/namek/ginyu-field/subtract12";game.GinyuField.RestoredAtlas=atlas.Id;
                Image(game.GinyuField.FrozenAtlas,atlas.Width,atlas.Height,atlas.OriginX,atlas.OriginY,subtraction,atlas.Priority);
                var art=new PcFieldArtConverter(source);var resource=art.Resources(0,17,false);var table=0x020000|source.ReadWord(0x028000);
                foreach(var pose in game.StandingPoses.Concat(game.WalkingPoses).Concat(game.FlyingPoses).Concat(game.WalkingPoses.Concat(game.FlyingPoses).Select(p=>(byte)(p+1))).Concat(game.Zarbon.Return.TransitionPoses.Select(p=>(byte)(p+2))).Append((byte)7).Distinct())
                {
                    var id=$"field/player/0/17/{pose}";if(game.Images.Any(i=>i.Id==id))continue;var d=art.Layout(0x020000|source.ReadWord(table+pose*2),resource.Vram,resource.Palette,0);Image(id,d.Width,d.Height,d.X,d.Y,d.Pixels,d.Priority);
                }
                Write("game.json",JsonSerializer.SerializeToUtf8Bytes(game));
            }
            using(var verified=new PcContent(destination+".partial",intermediateFormat:35))Console.WriteLine($"Validated{game.Images.Count} images,{preserved} preserved,1102 capsule frames/three confirmations.");
            File.Move(destination+".partial",destination);File.WriteAllText(destination+".conversion.json",JsonSerializer.Serialize(new{game.Format,Images=game.Images.Count,PreservedImages=preserved,Frames=1102,InteractivePauses=3,CpuExecuted=false,FixedMediaOfflineCpuExecuted=true,CopiesCartridge=false,ParentSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(previous))),MediaSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(media))),OutputSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(destination)))},new JsonSerializerOptions{WriteIndented=true}));
        }
        catch{if(File.Exists(destination+".partial"))File.Delete(destination+".partial");throw;}
    }
}
