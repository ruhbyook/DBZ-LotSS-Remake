using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;
internal static class PcFriezaCombatConverter
{
    internal static void Upgrade(string reference,string previous,string destination)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial"))throw new IOException("Preserve existing packs.");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        using var parent=new PcContent(previous,intermediateFormat:41);using var old=ZipFile.OpenRead(previous);using var json=old.GetEntry("game.json")!.Open();var game=JsonSerializer.Deserialize<PcGameData>(json)!;
        var data=new OriginalEffectData(File.ReadAllBytes(reference));var world=new PcWorldConverter(data);
        if(data.ReadWord(0x05834E+0x16*2)!=0x9115||data.ReadWord(0x038A11+54*2)!=0x8C9E||data.ReadWord(0x05A4F6)!=0x1443)throw new InvalidDataException("Unexpected Frieza source rules.");
        foreach(var id in new[]{248,61,100})
        {var pages=world.Text(1,id);if(pages.Length==0)throw new InvalidDataException("Missing original battle text.");game.Messages.Add(new(65536+id,[new("text",id,pages)]));Console.WriteLine($"Battle text {id}: "+string.Join(" / ",pages.Select(p=>p.Text)));}
        game.Format="lotss-pc-content-42";game.PreviousContentIdentities=game.PreviousContentIdentities.Append(parent.Identity).Distinct(StringComparer.Ordinal).ToArray();
        try
        {
            using(var output=ZipFile.Open(destination+".partial",ZipArchiveMode.Create))
            {foreach(var image in game.Images){using var stream=output.CreateEntry(image.Entry,CompressionLevel.Fastest).Open();stream.Write(parent.Pixels(image.Id));}using var document=output.CreateEntry("game.json",CompressionLevel.Fastest).Open();document.Write(JsonSerializer.SerializeToUtf8Bytes(game));}
            using(var check=new PcContent(destination+".partial",42))Console.WriteLine($"Validated {game.Images.Count} preserved images and original Frieza battle text.");
            File.Move(destination+".partial",destination);File.WriteAllText(destination+".conversion.json",JsonSerializer.Serialize(new{game.Format,Images=game.Images.Count,PreservedImages=game.Images.Count,NewImages=0,NewBattleTexts=3,ConversionCpuExecuted=false,RuntimeCpuRequired=false,ParentSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(previous))),OutputSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(destination)))},new JsonSerializerOptions{WriteIndented=true}));
        }
        catch{if(File.Exists(destination+".partial"))File.Delete(destination+".partial");throw;}
    }
}
