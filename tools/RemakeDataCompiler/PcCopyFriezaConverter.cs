using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeGame;
namespace DbzLotss.RemakeDataCompiler;
internal static class PcCopyFriezaConverter
{
    internal static void Upgrade(string reference,string previous,string destination)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial"))throw new IOException("Preserve existing content.");Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        using var parent=new PcContent(previous,intermediateFormat:36);using var old=ZipFile.OpenRead(previous);using var json=old.GetEntry("game.json")!.Open();var game=JsonSerializer.Deserialize<PcGameData>(json)!;
        var rom=File.ReadAllBytes(reference);var source=new OriginalEffectData(rom);if(source.ReadWord(0x06D109+51*2)!=0xD9E3||source.ReadWord(0x03B6FE)!=0xC232||source.ReadWord(0x03B700)!=0xC24B)throw new InvalidDataException("Unexpected cave story source.");
        var initialPoses=0;
        foreach(var map in game.Maps)map.Npcs=map.Npcs.Select(n=>
        {
            if(source.ReadByte(0x02EB67+(n.Id-48)*5)<128)return n;
            if(n.Type!=4)throw new InvalidDataException("Unexpected original NPC initial pose2.");
            initialPoses++;return n with{Image=PcCopyFriezaArtIds.Ball};
        }).ToArray();
        if(initialPoses!=8)throw new InvalidDataException("Unexpected Dragon Ball NPC count.");
        var preserved=game.Images.Count;game.Format="lotss-pc-content-37";game.PreviousContentIdentities=game.PreviousContentIdentities.Append(parent.Identity).Distinct(StringComparer.Ordinal).ToArray();
        try
        {
            using(var output=ZipFile.Open(destination+".partial",ZipArchiveMode.Create))
            {
                void Write(string path,byte[] bytes){using var stream=output.CreateEntry(path,CompressionLevel.Fastest).Open();stream.Write(bytes);}
                void Image(string id,PcCopyFriezaArtReference.Image d){var path="images/"+id+".rgba";game.Images.Add(new(id,path,d.Width,d.Height,d.X,d.Y,Convert.ToHexString(SHA256.HashData(d.Pixels)),d.Priority));Write(path,d.Pixels);}
                foreach(var image in game.Images)Write(image.Entry,parent.Pixels(image.Id));
                foreach(var stage in new[]{"frieza-out","puff-in","puff-out"})for(var f=0;f<15;f++)for(var p=0;p<2;p++)Image(PcCopyFriezaArtIds.Field(stage,f,p),PcCopyFriezaArtReference.Field(rom,stage,f,p));
                Image(PcCopyFriezaArtIds.Ball,PcCopyFriezaArtReference.Field(rom,"ball-full",0,2));
                for(var p=0;p<2;p++)Image(PcCopyFriezaArtIds.Puff(p),PcCopyFriezaArtReference.Field(rom,"puff-full",0,p));
                foreach(var stage in new[]{"frieza-out","imite-in"})for(var f=0;f<15;f++)Image(PcCopyFriezaArtIds.Battle(stage,f),PcCopyFriezaArtReference.Battle(rom,stage=="frieza-out",f));
                Write("game.json",JsonSerializer.SerializeToUtf8Bytes(game));
            }
            using(var verified=new PcContent(destination+".partial",intermediateFormat:37))Console.WriteLine($"Validated{game.Images.Count} ordinary images,{preserved} preserved,123 cave reveal images.");
            File.Move(destination+".partial",destination);File.WriteAllText(destination+".conversion.json",JsonSerializer.Serialize(new{game.Format,Images=game.Images.Count,PreservedImages=preserved,NewImages=123,CpuExecuted=false,CopiesCartridge=false,ParentSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(previous))),OutputSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(destination)))},new JsonSerializerOptions{WriteIndented=true}));
        }
        catch{if(File.Exists(destination+".partial"))File.Delete(destination+".partial");throw;}
    }
}
