using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;
internal static class PcGuruDialogueRepair
{
    internal static void Run(string previous,string destination)
    {
        var partial=destination+".partial";var report=destination+".guru-dialogue.json";
        if(File.Exists(destination)||File.Exists(partial)||File.Exists(report))throw new IOException("Preserve prior Guru evidence.");
        using var parent=new PcContent(previous,validateImagePixels:false,deferAnimations:true);
        JsonNode doc;using(var z=ZipFile.OpenRead(previous))using(var stream=z.GetEntry("game.json")!.Open())doc=JsonNode.Parse(stream)!;
        var names=doc["ActorTextNames"]!;
        if(names["34"]!.GetValue<string>()!="Chiaotzu"||names["84"]!.GetValue<string>()!="lbTsumuri aDende  JBa")throw new InvalidDataException("Expected the identified Guru name fragments.");
        names["34"]=parent.Data.Actor(34).Name;names["84"]=parent.Data.Actor(84).Name;
        var legacy=parent.Data.PreviousContentIdentities.Append(parent.Identity).Distinct().ToArray();
        doc["GuruNameLegacyContentIdentities"]=JsonSerializer.SerializeToNode(legacy);
        foreach(var list in new[]{doc["PreviousContentIdentities"]!.AsArray(),doc["Opening"]!["CompatibleParentIdentities"]!.AsArray()})
            if(!list.Any(v=>v!.GetValue<string>()==parent.Identity))list.Add(parent.Identity);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);File.Copy(previous,partial);
        using(var z=ZipFile.Open(partial,ZipArchiveMode.Update)){z.GetEntry("game.json")!.Delete();using var output=z.CreateEntry("game.json",CompressionLevel.Fastest).Open();JsonSerializer.Serialize(output,doc);}
        var retained=0;using(var old=ZipFile.OpenRead(previous))using(var next=ZipFile.OpenRead(partial))
        {
            if(old.Entries.Count!=next.Entries.Count)throw new InvalidDataException("Guru repair changed payload count.");
            foreach(var entry in old.Entries.Where(e=>e.FullName!="game.json"))
            {using var a=entry.Open();using var b=next.GetEntry(entry.FullName)!.Open();if(!SHA256.HashData(a).SequenceEqual(SHA256.HashData(b)))throw new InvalidDataException("Unrelated Guru payload changed.");retained++;}
        }
        string identity;using(var check=new PcContent(partial,validateImagePixels:false,deferAnimations:true))
        {if(check.Data.ActorTextNames[34]!="Nail"||check.Data.ActorTextNames[84]!="Emi")throw new InvalidDataException("Guru aliases did not load.");identity=check.Identity;}
        File.Move(partial,destination);File.WriteAllText(report,JsonSerializer.Serialize(new{Passed=true,ParentIdentity=parent.Identity,Identity=identity,CorrectedNameIds=new[]{34,84},RetainedPackedEntries=retained,DialogueWordingUnchanged=true,RuntimeRequiresRom=false},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine($"Corrected two inserted Guru names; retained {retained} payloads.");
    }
}
