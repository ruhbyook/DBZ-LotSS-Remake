using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;

internal static class PcStockBattlePowerRepair
{
    private static readonly int[] CurveOffsets=[0x14155,0x14365,0x14575,0x14785,0x14995,0x14BA5,0x14DB5,0x14FC5,0x135F0,0x135FE,0x1360C,0x151D5];
    internal static void Run(string source,string previous,string destination)
    {
        var partial=destination+".partial";var report=destination+".stock-bp.json";
        if(File.Exists(destination)||File.Exists(partial)||File.Exists(report))throw new IOException("Preserve prior stock BP evidence.");
        var rom=File.ReadAllBytes(source);var sourceHash=Convert.ToHexString(SHA256.HashData(rom));
        if(sourceHash!="180F1FE270CC8709F768680F9C9F25B680983A9F254672F25D8487DA0166663E")throw new InvalidDataException("Use the identified unmodified Japanese V1.1 source.");
        long Read(int at)=>rom[at+512]|rom[at+513]<<8|rom[at+514]<<16;
        using var parent=new PcContent(previous,validateImagePixels:false,deferAnimations:true);
        JsonNode doc;using(var z=ZipFile.OpenRead(previous))using(var stream=z.GetEntry("game.json")!.Open())doc=JsonNode.Parse(stream)!;
        var changes=new List<object>();var actors=0;var growth=0;
        foreach(var a in doc["Actors"]!.AsArray())
        {
            var id=a!["Id"]!.GetValue<int>();var stock=Read(0x13214+id*14+4);var old=a["Bp"]!.GetValue<long>();
            if(old==stock)continue;a["Bp"]=stock;actors++;changes.Add(new{Path=$"Actors[{id}].Bp",Before=old,After=stock});
        }
        foreach(var curve in doc["Curves"]!.AsArray())foreach(var row in curve!["Levels"]!.AsArray())
        {
            var id=curve["Id"]!.GetValue<int>();var level=row!["Level"]!.GetValue<int>();var stock=Read(CurveOffsets[id]+(level-1)*11);var old=row["Bp"]!.GetValue<long>();
            if(old==stock)continue;row["Bp"]=stock;growth++;changes.Add(new{Path=$"Curves[{id}].Levels[{level}].Bp",Before=old,After=stock});
        }
        if(actors!=38||growth!=6)throw new InvalidDataException("Unexpected source/parent BP differences.");
        foreach(var list in new[]{doc["PreviousContentIdentities"]!.AsArray(),doc["Opening"]!["CompatibleParentIdentities"]!.AsArray()})
            if(!list.Any(v=>v!.GetValue<string>()==parent.Identity))list.Add(parent.Identity);
        doc["StockPowerLegacyContentIdentities"]=JsonSerializer.SerializeToNode(parent.Data.PreviousContentIdentities.Append(parent.Identity).Distinct().ToArray());
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);File.Copy(previous,partial);
        using(var z=ZipFile.Open(partial,ZipArchiveMode.Update)){z.GetEntry("game.json")!.Delete();using var output=z.CreateEntry("game.json",CompressionLevel.Fastest).Open();JsonSerializer.Serialize(output,doc);}
        var retained=0;using(var old=ZipFile.OpenRead(previous))using(var next=ZipFile.OpenRead(partial))
        {
            if(old.Entries.Count!=next.Entries.Count)throw new InvalidDataException("Stock BP repair changed payload count.");
            foreach(var entry in old.Entries.Where(e=>e.FullName!="game.json"))
            {using var a=entry.Open();using var b=next.GetEntry(entry.FullName)!.Open();if(!SHA256.HashData(a).SequenceEqual(SHA256.HashData(b)))throw new InvalidDataException("Unrelated payload changed.");retained++;}
        }
        string identity;using(var check=new PcContent(partial,validateImagePixels:false,deferAnimations:true))identity=check.Identity;
        File.Move(partial,destination);File.WriteAllText(report,JsonSerializer.Serialize(new{Passed=true,SourceSha256=sourceHash,ActorChanges=actors,GrowthChanges=growth,Changes=changes,ParentIdentity=parent.Identity,Identity=identity,RetainedPackedEntries=retained,RuntimeRequiresRom=false},new JsonSerializerOptions{WriteIndented=true}));Console.WriteLine($"Restored {actors} actor BP records and {growth} growth rows; {retained} unchanged payloads.");
    }
}
