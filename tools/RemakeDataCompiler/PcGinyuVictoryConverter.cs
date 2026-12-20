using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;
internal static class PcGinyuVictoryConverter
{
    internal static void Upgrade(string previous,string media,string destination)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial"))throw new IOException("Preserve existing PC assets.");Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        using var parent=new PcContent(previous,intermediateFormat:35);using var old=ZipFile.OpenRead(previous);using var dataStream=old.GetEntry("game.json")!.Open();var game=JsonSerializer.Deserialize<PcGameData>(dataStream)!;
        if(old.Entries.Count!=game.Images.Count+1)throw new InvalidDataException("Unexpected parent entries.");
        using var movie=ZipFile.OpenRead(media);using var manifest=movie.GetEntry("manifest.json")?.Open()??throw new InvalidDataException("Missing Ginyu animation manifest.");
        var clip=JsonSerializer.Deserialize<PcGinyuVictoryData>(manifest)??throw new InvalidDataException("Missing Ginyu clip.");
        if(clip.Frames.Length!=822||!clip.Pauses.Select(p=>p.Frame).SequenceEqual(new[]{86,133,519,537,659,682,713})||clip.Pauses.Any(p=>p.ResumeFrame!=p.Frame+1)||clip.ReturnX!=1976||clip.ReturnY!=856)throw new InvalidDataException("Unexpected Ginyu clip boundary.");
        var unique=clip.Frames.ToHashSet(StringComparer.Ordinal);if(movie.Entries.Count!=unique.Count+1||movie.Entries.Select(e=>e.FullName).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=movie.Entries.Count)throw new InvalidDataException("Unexpected Ginyu media entries.");
        var preserved=game.Images.Count;game.GinyuVictory=clip;game.Format="lotss-pc-content-36";game.PreviousContentIdentities=game.PreviousContentIdentities.Append(parent.Identity).Distinct(StringComparer.Ordinal).ToArray();
        try
        {
            using(var output=ZipFile.Open(destination+".partial",ZipArchiveMode.Create))
            {
                void Write(string name,byte[] bytes){using var stream=output.CreateEntry(name,CompressionLevel.Fastest).Open();stream.Write(bytes);}
                foreach(var image in game.Images)Write(image.Entry,parent.Pixels(image.Id));
                foreach(var id in unique.Order(StringComparer.Ordinal))
                {
                    const string prefix="story/namek/ginyu-victory/";if(!id.StartsWith(prefix,StringComparison.Ordinal)||id.Length!=prefix.Length+64||game.Images.Any(i=>i.Id==id))throw new InvalidDataException("Invalid Ginyu image identity.");
                    using var input=movie.GetEntry("images/"+id+".rgba")?.Open()??throw new InvalidDataException("Missing Ginyu frame.");using var buffer=new MemoryStream();input.CopyTo(buffer);var rgba=buffer.ToArray();var hash=Convert.ToHexString(SHA256.HashData(rgba));
                    if(rgba.Length!=256*224*4||hash!=id[prefix.Length..])throw new InvalidDataException("Invalid Ginyu image hash/dimensions.");
                    var entry="images/"+id+".rgba";game.Images.Add(new(id,entry,256,224,0,0,hash));Write(entry,rgba);
                }
                Write("game.json",JsonSerializer.SerializeToUtf8Bytes(game));
            }
            using(var verified=new PcContent(destination+".partial",intermediateFormat:36))Console.WriteLine($"Validated{game.Images.Count} images,{preserved} preserved,822 victory frames/seven confirmations.");
            File.Move(destination+".partial",destination);
            File.WriteAllText(destination+".conversion.json",JsonSerializer.Serialize(new{game.Format,Images=game.Images.Count,PreservedImages=preserved,Frames=822,InteractivePauses=7,FixedMediaOfflineSourceCpuExecuted=true,CpuExecuted=false,CopiesCartridge=false,ParentSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(previous))),MediaSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(media))),OutputSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(destination)))},new JsonSerializerOptions{WriteIndented=true}));
        }
        catch{if(File.Exists(destination+".partial"))File.Delete(destination+".partial");throw;}
    }
}
