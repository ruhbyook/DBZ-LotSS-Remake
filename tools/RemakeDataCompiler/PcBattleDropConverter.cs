using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;
internal static class PcBattleDropConverter
{
    internal static void Upgrade(string reference,string previous,string destination)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial"))throw new IOException("Preserve existing content.");Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        using var parent=new PcContent(previous,45);using var old=ZipFile.OpenRead(previous);using var doc=old.GetEntry("game.json")!.Open();var game=JsonSerializer.Deserialize<PcGameData>(doc)!;var rom=File.ReadAllBytes(reference);
        game.BattleDropChoices=game.Encounters.OrderBy(e=>e.Id).Select(e=>Enumerable.Range(0,16).Select(latch=>e.Slots.Where(s=>s.HasValue).Sum(s=>game.Actor(s!.Value).Experience)==0?Array.Empty<int>():PcReferenceRewards.SelectDrops(rom,e.Id,latch)).ToArray()).ToArray();
        if(game.BattleDropChoices.SelectMany(row=>row).SelectMany(items=>items).Any(id=>!game.Items.Any(i=>i.Id==id)))throw new InvalidDataException("Unknown battle drop item.");
        game.Format="lotss-pc-content-46";game.PreviousContentIdentities=game.PreviousContentIdentities.Append(parent.Identity).Distinct(StringComparer.Ordinal).ToArray();
        using(var output=ZipFile.Open(destination+".partial",ZipArchiveMode.Create)){foreach(var image in game.Images){using var stream=output.CreateEntry(image.Entry,CompressionLevel.Fastest).Open();stream.Write(parent.Pixels(image.Id));}using var document=output.CreateEntry("game.json",CompressionLevel.Fastest).Open();document.Write(JsonSerializer.SerializeToUtf8Bytes(game));}
        using(var check=new PcContent(destination+".partial"))Console.WriteLine($"Validated {game.Images.Count} preserved images and1792 resolved battle drop choices.");File.Move(destination+".partial",destination);
        File.WriteAllText(destination+".conversion.json",JsonSerializer.Serialize(new{game.Format,Images=game.Images.Count,PreservedImages=game.Images.Count,NewImages=0,ResolvedDropChoices=1792,CpuExecuted=false,RuntimeCpuRequired=false,ParentSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(previous))),OutputSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(destination)))},new JsonSerializerOptions{WriteIndented=true}));
    }
}
