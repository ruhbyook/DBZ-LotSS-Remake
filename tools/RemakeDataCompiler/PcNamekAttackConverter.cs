using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;

internal static class PcNamekAttackConverter
{
    internal static void Upgrade(string previous,string media,string destination)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial"))throw new IOException("Preserve existing outputs.");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        using var parent=new PcContent(previous,intermediateFormat:23);using var old=ZipFile.OpenRead(previous);using var json=old.GetEntry("game.json")!.Open();
        var game=JsonSerializer.Deserialize<PcGameData>(json)!;if(old.Entries.Count!=game.Images.Count+1)throw new InvalidDataException("Unexpected parent content entries.");
        var preserved=game.Images.Count;game.Format="lotss-pc-content-24";game.PreviousContentIdentities=game.PreviousContentIdentities.Append(parent.Identity).Distinct(StringComparer.Ordinal).ToArray();
        try
        {
            using(var archive=ZipFile.Open(destination+".partial",ZipArchiveMode.Create))
            {
                void Write(string name,byte[] bytes){using var stream=archive.CreateEntry(name,CompressionLevel.Fastest).Open();stream.Write(bytes);}
                foreach(var image in game.Images)Write(image.Entry,parent.Pixels(image.Id));
                using var movie=ZipFile.OpenRead(media);using var manifest=movie.GetEntry("manifest.json")?.Open()??throw new InvalidDataException("Missing attack media manifest.");
                var scenes=JsonSerializer.Deserialize<Dictionary<string,string[]>>(manifest)??throw new InvalidDataException("Missing scene frames.");
                if(scenes.Count!=1||!scenes.TryGetValue("attack",out var frames)||frames.Length!=746)throw new InvalidDataException("Incomplete scripted attack.");
                var ids=frames.ToHashSet(StringComparer.Ordinal);
                if(movie.Entries.Count!=ids.Count+1||movie.Entries.Select(e=>e.FullName).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=movie.Entries.Count)throw new InvalidDataException("Unexpected attack media entries.");
                foreach(var id in ids.Order(StringComparer.Ordinal))
                {
                    const string prefix="story/namek/vegeta-attack/";
                    if(!id.StartsWith(prefix,StringComparison.Ordinal)||id.Length!=prefix.Length+64||game.Images.Any(i=>i.Id==id))throw new InvalidDataException("Invalid attack image identity.");
                    using var stream=movie.GetEntry("images/"+id+".rgba")?.Open()??throw new InvalidDataException("Missing scene image.");using var buffer=new MemoryStream();stream.CopyTo(buffer);var rgba=buffer.ToArray();
                    if(rgba.Length!=256*224*4||Convert.ToHexString(SHA256.HashData(rgba))!=id[prefix.Length..])throw new InvalidDataException("Invalid attack image hash or dimensions.");
                    var entry="images/"+id+".rgba";game.Images.Add(new(id,entry,256,224,0,0,id[prefix.Length..]));Write(entry,rgba);
                }
                game.NamekCutaway.AttackFrames=frames;Write("game.json",JsonSerializer.SerializeToUtf8Bytes(game));
            }
            using(var verified=new PcContent(destination+".partial",intermediateFormat:24))Console.WriteLine($"Validated{game.Images.Count} images,{preserved} preserved,746 fixed scripted attack frames.");
            File.Move(destination+".partial",destination);
            File.WriteAllText(destination+".conversion.json",JsonSerializer.Serialize(new{game.Format,Images=game.Images.Count,PreservedImages=preserved,Frames=746,CpuExecuted=false,CopiesCartridge=false,ParentSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(previous))),MediaSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(media))),OutputSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(destination)))},new JsonSerializerOptions{WriteIndented=true}));
        }
        catch{if(File.Exists(destination+".partial"))File.Delete(destination+".partial");throw;}
    }
}
