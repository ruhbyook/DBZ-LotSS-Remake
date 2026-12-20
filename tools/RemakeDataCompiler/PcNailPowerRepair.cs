using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;

// Offline, explicit stock-SNES stat correction. Translation/art/audio stay intact.
internal static class PcNailPowerRepair
{
    internal static void Run(string stockRom,string previous,string destination)
    {
        var partial=destination+".partial";var report=destination+".nail-power.json";
        if(File.Exists(destination)||File.Exists(partial)||File.Exists(report))throw new IOException("Preserve previous Nail evidence.");
        var rom=File.ReadAllBytes(stockRom);var header=rom.Length%32768;var offset=header+0x13214+34*14;
        if(rom.Length-header!=1048576||rom[offset]!=3||rom[offset+1]!=25||BitConverter.ToUInt16(rom,offset+2)!=375||
            BitConverter.ToUInt16(rom,offset+7)!=100||rom[offset+9]!=30||rom[offset+10]!=4||
            (rom[offset+4]|rom[offset+5]<<8|rom[offset+6]<<16)!=42000)
            throw new InvalidDataException("Expected original V1.1 Nail record (42,000 BP).");
        using var parent=new PcContent(previous,validateImagePixels:false,deferAnimations:true);
        JsonNode doc;using(var z=ZipFile.OpenRead(previous))using(var stream=z.GetEntry("game.json")!.Open())doc=JsonNode.Parse(stream)!;
        var actor=doc["Actors"]!.AsArray().Single(n=>n!["Id"]!.GetValue<int>()==34)!;
        var nail=doc["Guru"]!["Nail"]!;
        if(actor["Bp"]!.GetValue<long>()!=952000||nail["Bp"]!.GetValue<long>()!=952000||nail["Id"]!.GetValue<int>()!=34||nail["Curve"]!.GetValue<int>()!=8)
            throw new InvalidDataException("Expected the identified edited Nail data.");
        actor["Bp"]=42000;nail["Bp"]=42000;
        foreach(var list in new[]{doc["PreviousContentIdentities"]!.AsArray(),doc["Opening"]!["CompatibleParentIdentities"]!.AsArray()})
            if(!list.Any(v=>v!.GetValue<string>()==parent.Identity))list.Add(parent.Identity);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);File.Copy(previous,partial);
        using(var z=ZipFile.Open(partial,ZipArchiveMode.Update)){z.GetEntry("game.json")!.Delete();using var output=z.CreateEntry("game.json",CompressionLevel.Fastest).Open();JsonSerializer.Serialize(output,doc);}
        var retained=0;using(var old=ZipFile.OpenRead(previous))using(var next=ZipFile.OpenRead(partial))
        {
            if(old.Entries.Count!=next.Entries.Count)throw new InvalidDataException("Nail repair changed payload count.");
            foreach(var entry in old.Entries.Where(e=>e.FullName!="game.json"))
            {using var a=entry.Open();using var b=next.GetEntry(entry.FullName)!.Open();if(!SHA256.HashData(a).SequenceEqual(SHA256.HashData(b)))throw new InvalidDataException("Unrelated payload changed.");retained++;}
        }
        string identity;using(var check=new PcContent(partial,validateImagePixels:false,deferAnimations:true))
        {if(check.Data.Actor(34).Bp!=42000||check.Data.Guru.Nail?.Bp!=42000)throw new InvalidDataException("Nail repair did not load.");identity=check.Identity;}
        File.Move(partial,destination);
        File.WriteAllText(report,JsonSerializer.Serialize(new{Passed=true,SourceSha256=Convert.ToHexString(SHA256.HashData(rom)),SourceRecordPcOffset=0x13214+34*14,OriginalBp=42000,EditedBp=952000,ParentIdentity=parent.Identity,Identity=identity,RetainedPackedEntries=retained,RuntimeRequiresRom=false},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine($"Nail: 952000 -> 42000 BP; {retained} unchanged payloads.");
    }
}
