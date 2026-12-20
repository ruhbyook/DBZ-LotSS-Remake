using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

// Import ordinary RGBA cutscene media,not a reference assembly,checkpoint or ROM.
internal static class PcVillageSceneConverter
{
    internal static void Populate(PcGameData game,string media,Action<string,int,int,byte[],int,int> image)
    {
        using var input=ZipFile.OpenRead(media);
        using var json=input.GetEntry("manifest.json")?.Open()??throw new InvalidDataException("Missing scene media manifest.");
        var scenes=JsonSerializer.Deserialize<Dictionary<string,string[]>>(json)??throw new InvalidDataException("Missing scene media.");
        if(scenes.Count!=2||!scenes.TryGetValue("first",out var first)||first.Length!=487||!scenes.TryGetValue("second",out var second)||second.Length!=243)
            throw new InvalidDataException("Incomplete fixed village scenes.");
        var ids=first.Concat(second).ToHashSet(StringComparer.Ordinal);
        if(input.Entries.Count!=ids.Count+1||input.Entries.Select(e=>e.FullName).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=input.Entries.Count)
            throw new InvalidDataException("Unexpected or duplicate scene media.");
        foreach(var id in ids.Order(StringComparer.Ordinal))
        {
            const string prefix="story/namek/village-movie/";
            if(!id.StartsWith(prefix,StringComparison.Ordinal)||id.Length!=prefix.Length+64)throw new InvalidDataException("Invalid scene image identity.");
            using var stream=input.GetEntry("images/"+id+".rgba")?.Open()??throw new InvalidDataException("Missing scene image.");
            using var buffer=new MemoryStream();stream.CopyTo(buffer);var rgba=buffer.ToArray();
            if(rgba.Length!=256*224*4||Convert.ToHexString(SHA256.HashData(rgba))!=id[prefix.Length..])throw new InvalidDataException("Invalid scene image hash/dimensions.");
            image(id,256,224,rgba,0,0);
        }
        game.NamekVillage.FirstBattleFrames=first;game.NamekVillage.SecondBattleFrames=second;
    }
    internal static void Upgrade(string previous,string media,string destination)
    {
        destination=Path.GetFullPath(destination);
        if(File.Exists(destination)||File.Exists(destination+".partial"))throw new IOException("Choose a fresh content output.");
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        using var old=ZipFile.OpenRead(previous);using var json=old.GetEntry("game.json")!.Open();
        var game=JsonSerializer.Deserialize<PcGameData>(json)??throw new InvalidDataException("Missing parent data.");
        if(game.Format!="lotss-pc-content-14"||game.NamekVillage.FirstBattleFrames.Length!=0||game.NamekVillage.SecondBattleFrames.Length!=0||old.Entries.Count!=game.Images.Count+1)
            throw new InvalidDataException("Expected the preserved village-prelude package.");
        var preserved=game.Images.Count;game.Format="lotss-pc-content-15";
        try
        {
            using(var output=ZipFile.Open(destination+".partial",ZipArchiveMode.Create))
            {
                void Write(string name,byte[] bytes){using var target=output.CreateEntry(name,CompressionLevel.Fastest).Open();target.Write(bytes);}
                foreach(var image in game.Images)
                {
                    using var source=old.GetEntry(image.Entry)?.Open()??throw new InvalidDataException("Missing parent image.");
                    using var buffer=new MemoryStream();source.CopyTo(buffer);var rgba=buffer.ToArray();
                    if(rgba.Length!=image.Width*image.Height*4||Convert.ToHexString(SHA256.HashData(rgba))!=image.Sha256)throw new InvalidDataException("Parent image hash differs.");
                    Write(image.Entry,rgba);
                }
                Populate(game,media,(id,w,h,rgba,x,y)=>{var entry="images/"+id+".rgba";game.Images.Add(new(id,entry,w,h,x,y,Convert.ToHexString(SHA256.HashData(rgba))));Write(entry,rgba);});
                Write("game.json",JsonSerializer.SerializeToUtf8Bytes(game));
            }
            using(var checkedContent=new PcContent(destination+".partial",intermediateFormat:15))Console.WriteLine($"Validated {game.Images.Count} images,{preserved} preserved,and730 fixed cinematic frames.");
            File.Move(destination+".partial",destination);
            File.WriteAllText(destination+".conversion.json",JsonSerializer.Serialize(new{game.Format,Images=game.Images.Count,PreservedImages=preserved,Parent=Path.GetFullPath(previous),ParentSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(previous))),MediaSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(media))),CpuExecuted=false,CopiesCartridge=false,OutputSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(destination)))},new JsonSerializerOptions{WriteIndented=true}));
        }
        catch{if(File.Exists(destination+".partial"))File.Delete(destination+".partial");throw;}
    }
}
