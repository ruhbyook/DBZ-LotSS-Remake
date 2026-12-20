using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;
internal static class PcGuruDepartureRepair
{
    internal static void Run(string previous,string destination)
    {
        var partial=destination+".partial";var report=destination+".nail-departure.json";
        if(File.Exists(destination)||File.Exists(partial)||File.Exists(report))throw new IOException("Preserve prior Nail departure evidence.");
        using var parent=new PcContent(previous,validateImagePixels:false,deferAnimations:true);
        JsonNode doc;using(var z=ZipFile.OpenRead(previous))using(var stream=z.GetEntry("game.json")!.Open())doc=JsonNode.Parse(stream)!;
        var message=doc["Messages"]!.AsArray().Single(m=>m!["Id"]!.GetValue<int>()==354)!;
        var operation=message["Operations"]!.AsArray().Single(o=>o!["Kind"]!.GetValue<string>()=="text"&&o["Value"]!.GetValue<int>()==103)!;
        var pages=operation["Pages"]!.AsArray();
        if(pages.Count!=1||pages[0]!["Text"]!.GetValue<string>()!="{source} and {target}  \nleave the\ngroup.")throw new InvalidDataException("Expected the two-name Nail departure notice.");
        pages[0]!["Text"]="{source} leaves the\ngroup.";
        doc["GuruDepartureLegacyContentIdentities"]=JsonSerializer.SerializeToNode(parent.Data.PreviousContentIdentities.Append(parent.Identity).Distinct().ToArray());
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
        {if(check.Data.Messages.Single(m=>m.Id==354).Operations.Single(o=>o.Kind=="text"&&o.Value==103).Pages![0].Text!="{source} leaves the\ngroup.")throw new InvalidDataException("Nail notice did not load.");identity=check.Identity;}
        File.Move(partial,destination);File.WriteAllText(report,JsonSerializer.Serialize(new{Passed=true,ParentIdentity=parent.Identity,Identity=identity,CorrectedScript=354,CorrectedTextId=103,RetainedPackedEntries=retained,OtherDialogueWordingUnchanged=true,RuntimeRequiresRom=false},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine($"Corrected Nail departure notice; retained {retained} payloads.");
    }
}
