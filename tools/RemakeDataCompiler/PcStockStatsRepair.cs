using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;

internal static class PcStockStatsRepair
{
    private static readonly int[] CurveOffsets=[0x14155,0x14365,0x14575,0x14785,0x14995,0x14BA5,0x14DB5,0x14FC5,0x135F0,0x135FE,0x1360C,0x151D5];
    internal static void Run(string source,string previous,string destination)
    {
        var partial=destination+".partial";var report=destination+".stock-stats.json";
        if(File.Exists(destination)||File.Exists(partial)||File.Exists(report))throw new IOException("Preserve prior HP/Ki/EXP evidence.");
        var rom=File.ReadAllBytes(source);var hash=Convert.ToHexString(SHA256.HashData(rom));
        if(hash!="180F1FE270CC8709F768680F9C9F25B680983A9F254672F25D8487DA0166663E")throw new InvalidDataException("Use the identified original Japanese V1.1 source.");
        int Read(int at,int size)=>size==2?rom[at+512]|rom[at+513]<<8:rom[at+512]|rom[at+513]<<8|rom[at+514]<<16;
        using var parent=new PcContent(previous,validateImagePixels:false,deferAnimations:true);
        JsonNode doc;using(var z=ZipFile.OpenRead(previous))using(var stream=z.GetEntry("game.json")!.Open())doc=JsonNode.Parse(stream)!;
        var changes=new List<object>();var hpKi=0;var xp=0;var growth=0;
        foreach(var a in doc["Actors"]!.AsArray())foreach(var (field,offset,size) in new[]{("Hp",2,2),("Ki",7,2),("Experience",11,3)})
        {
            var id=a!["Id"]!.GetValue<int>();var stock=Read(0x13214+id*14+offset,size);var old=a[field]!.GetValue<int>();
            if(old==stock)continue;a[field]=stock;if(field=="Experience")xp++;else hpKi++;changes.Add(new{Path=$"Actors[{id}].{field}",Before=old,After=stock});
        }
        foreach(var c in doc["Curves"]!.AsArray())foreach(var row in c!["Levels"]!.AsArray())foreach(var (field,offset,size) in new[]{("Hp",6,2),("Ki",8,2),("Experience",3,3)})
        {
            var id=c["Id"]!.GetValue<int>();var level=row!["Level"]!.GetValue<int>();if(row[field]!.GetValue<int>()!=Read(CurveOffsets[id]+(level-1)*11+offset,size))growth++;
        }
        if(hpKi!=0||xp!=19||growth!=0)throw new InvalidDataException("Unexpected source/parent HP,Ki or EXP differences.");
        foreach(var list in new[]{doc["PreviousContentIdentities"]!.AsArray(),doc["Opening"]!["CompatibleParentIdentities"]!.AsArray()})if(!list.Any(v=>v!.GetValue<string>()==parent.Identity))list.Add(parent.Identity);
        doc["StockExperienceLegacyContentIdentities"]=JsonSerializer.SerializeToNode(parent.Data.PreviousContentIdentities.Append(parent.Identity).Distinct().ToArray());
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);File.Copy(previous,partial);
        using(var z=ZipFile.Open(partial,ZipArchiveMode.Update)){z.GetEntry("game.json")!.Delete();using var output=z.CreateEntry("game.json",CompressionLevel.Fastest).Open();JsonSerializer.Serialize(output,doc);}
        var retained=0;using(var a=ZipFile.OpenRead(previous))using(var b=ZipFile.OpenRead(partial))
        {
            if(a.Entries.Count!=b.Entries.Count)throw new InvalidDataException("EXP repair changed payload count.");
            foreach(var e in a.Entries.Where(e=>e.FullName!="game.json")){var other=b.GetEntry(e.FullName)??throw new InvalidDataException("Missing retained media.");if(e.Length!=other.Length||e.CompressedLength!=other.CompressedLength)throw new InvalidDataException("Unrelated packed payload size changed.");retained++;}
        }
        string identity;using(var check=new PcContent(partial,validateImagePixels:false,deferAnimations:true))identity=check.Identity;
        File.Move(partial,destination);File.WriteAllText(report,JsonSerializer.Serialize(new{Passed=true,SourceSha256=hash,ActorExperienceChanges=xp,ActorHpKiChanges=hpKi,GrowthChanges=growth,Changes=changes,ParentIdentity=parent.Identity,Identity=identity,RetainedPackedPayloadSizes=retained,CompressedPayloadHashVerificationRequired=true,RuntimeRequiresRom=false},new JsonSerializerOptions{WriteIndented=true}));Console.WriteLine($"Restored {xp} EXP rewards; HP,Ki and growth fields already match. Verify {retained} retained compressed payload hashes.");
    }
}
