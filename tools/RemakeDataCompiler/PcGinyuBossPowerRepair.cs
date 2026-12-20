using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;

// Offline, explicit stock-SNES stat correction. Translation/art/audio stay intact.
internal static class PcGinyuBossPowerRepair
{
    internal static void Run(string stockRom,string previous,string destination)
    {
        var partial=destination+".partial";var report=destination+".ginyu-power.json";
        if(File.Exists(destination)||File.Exists(partial)||File.Exists(report))throw new IOException("Preserve previous Ginyu evidence.");
        var rom=File.ReadAllBytes(stockRom);var header=rom.Length%32768;
        if(rom.Length-header!=1048576)throw new InvalidDataException("Expected original V1.1 source size.");
        var changes=new Dictionary<int,(long Edited,long Original)>{{37,(15500,13500)},{40,(85000,65000)},{43,(92500,62500)},{46,(74000,64000)},{49,(150000,120000)}};
        foreach(var (id,power) in changes)
        {
            var offset=header+0x13214+id*14;var bp=rom[offset+4]|rom[offset+5]<<8|rom[offset+6]<<16;
            if(bp!=power.Original)throw new InvalidDataException("Expected original Ginyu Force BP table.");
        }
        using var parent=new PcContent(previous,validateImagePixels:false,deferAnimations:true);
        JsonNode doc;using(var z=ZipFile.OpenRead(previous))using(var stream=z.GetEntry("game.json")!.Open())doc=JsonNode.Parse(stream)!;
        foreach(var (id,power) in changes)
        {
            var actor=doc["Actors"]!.AsArray().Single(n=>n!["Id"]!.GetValue<int>()==id)!;
            if(actor["Bp"]!.GetValue<long>()!=power.Edited)throw new InvalidDataException("Expected the identified edited Ginyu boss data.");
            actor["Bp"]=power.Original;
        }
        foreach(var list in new[]{doc["PreviousContentIdentities"]!.AsArray(),doc["Opening"]!["CompatibleParentIdentities"]!.AsArray()})
            if(!list.Any(v=>v!.GetValue<string>()==parent.Identity))list.Add(parent.Identity);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);File.Copy(previous,partial);
        using(var z=ZipFile.Open(partial,ZipArchiveMode.Update)){z.GetEntry("game.json")!.Delete();using var output=z.CreateEntry("game.json",CompressionLevel.Fastest).Open();JsonSerializer.Serialize(output,doc);}
        var retained=0;using(var old=ZipFile.OpenRead(previous))using(var next=ZipFile.OpenRead(partial))
        {
            if(old.Entries.Count!=next.Entries.Count)throw new InvalidDataException("Ginyu BP repair changed payload count.");
            foreach(var entry in old.Entries.Where(e=>e.FullName!="game.json"))
            {using var a=entry.Open();using var b=next.GetEntry(entry.FullName)!.Open();if(!SHA256.HashData(a).SequenceEqual(SHA256.HashData(b)))throw new InvalidDataException("Unrelated payload changed.");retained++;}
        }
        string identity;using(var check=new PcContent(partial,validateImagePixels:false,deferAnimations:true))
        {if(changes.Any(c=>check.Data.Actor(c.Key).Bp!=c.Value.Original))throw new InvalidDataException("Ginyu repair did not load.");identity=check.Identity;}
        File.Move(partial,destination);
        File.WriteAllText(report,JsonSerializer.Serialize(new{Passed=true,SourceSha256=Convert.ToHexString(SHA256.HashData(rom)),SourceRecordBasePcOffset=0x13214,Changes=changes.Select(c=>new{Id=c.Key,EditedBp=c.Value.Edited,OriginalBp=c.Value.Original}).ToArray(),ParentIdentity=parent.Identity,Identity=identity,RetainedPackedEntries=retained,RuntimeRequiresRom=false},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine($"Restored five original Ginyu boss BP values; {retained} unchanged payloads.");
    }
}
