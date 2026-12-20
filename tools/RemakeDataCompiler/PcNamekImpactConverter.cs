using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;

internal static class PcNamekImpactConverter
{
    private sealed record ReturnClip(string[] Frames,PcNamekReturnPause[] Pauses);
    internal static void Upgrade(string previous,string impactMedia,string returnMedia,string destination)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial"))throw new IOException("Preserve existing content.");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        using var parent=new PcContent(previous,intermediateFormat:24);using var old=ZipFile.OpenRead(previous);using var json=old.GetEntry("game.json")!.Open();
        var game=JsonSerializer.Deserialize<PcGameData>(json)!;if(old.Entries.Count!=game.Images.Count+1)throw new InvalidDataException("Unexpected parent entries.");
        var preserved=game.Images.Count;game.Format="lotss-pc-content-25";game.PreviousContentIdentities=game.PreviousContentIdentities.Append(parent.Identity).Distinct(StringComparer.Ordinal).ToArray();
        try
        {
            using(var archive=ZipFile.Open(destination+".partial",ZipArchiveMode.Create))
            {
                void Write(string name,byte[] bytes){using var stream=archive.CreateEntry(name,CompressionLevel.Fastest).Open();stream.Write(bytes);}
                foreach(var image in game.Images)Write(image.Entry,parent.Pixels(image.Id));
                string[] Clip(string path,string kind,int count)
                {
                    using var movie=ZipFile.OpenRead(path);using var manifest=movie.GetEntry("manifest.json")?.Open()??throw new InvalidDataException("Missing scene manifest.");
                    string[] frames;
                    if(kind=="impact")
                    {
                        var scenes=JsonSerializer.Deserialize<Dictionary<string,string[]>>(manifest)!;
                        if(scenes.Count!=1||!scenes.TryGetValue(kind,out frames!))throw new InvalidDataException("Wrong impact scene.");
                    }
                    else
                    {
                        var returned=JsonSerializer.Deserialize<ReturnClip>(manifest)??throw new InvalidDataException("Missing returned action.");
                        frames=returned.Frames;game.NamekCutaway.ReturnPauses=returned.Pauses;
                    }
                    if(frames.Length!=count)throw new InvalidDataException("Wrong scene duration.");
                    var ids=frames.ToHashSet(StringComparer.Ordinal);if(movie.Entries.Count!=ids.Count+1||movie.Entries.Select(e=>e.FullName).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=movie.Entries.Count)throw new InvalidDataException("Unexpected media entries.");
                    foreach(var id in ids.Order(StringComparer.Ordinal))
                    {
                        var prefix="story/namek/vegeta-"+kind+"/";if(!id.StartsWith(prefix,StringComparison.Ordinal)||id.Length!=prefix.Length+64||game.Images.Any(i=>i.Id==id))throw new InvalidDataException("Invalid scene image identity.");
                        using var stream=movie.GetEntry("images/"+id+".rgba")?.Open()??throw new InvalidDataException("Missing media image.");using var buffer=new MemoryStream();stream.CopyTo(buffer);var rgba=buffer.ToArray();var hash=Convert.ToHexString(SHA256.HashData(rgba));
                        if(rgba.Length!=256*224*4||hash!=id[prefix.Length..])throw new InvalidDataException("Invalid scene image hash/dimensions.");
                        var entry="images/"+id+".rgba";game.Images.Add(new(id,entry,256,224,0,0,hash));Write(entry,rgba);
                    }
                    return frames;
                }
                game.NamekCutaway.ImpactFrames=Clip(impactMedia,"impact",97);game.NamekCutaway.ReturnFrames=Clip(returnMedia,"return",562);
                Write("game.json",JsonSerializer.SerializeToUtf8Bytes(game));
            }
            using(var verified=new PcContent(destination+".partial",intermediateFormat:25))Console.WriteLine($"Validated{game.Images.Count} images,{preserved} preserved,97 impact frames and562 returned-action frames/two interactive pages.");
            File.Move(destination+".partial",destination);
            File.WriteAllText(destination+".conversion.json",JsonSerializer.Serialize(new{game.Format,Images=game.Images.Count,PreservedImages=preserved,ImpactFrames=97,ReturnFrames=562,InteractivePauses=game.NamekCutaway.ReturnPauses,CpuExecuted=false,CopiesCartridge=false,ParentSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(previous))),ImpactMediaSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(impactMedia))),ReturnMediaSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(returnMedia))),OutputSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(destination)))},new JsonSerializerOptions{WriteIndented=true}));
        }
        catch{if(File.Exists(destination+".partial"))File.Delete(destination+".partial");throw;}
    }
}
