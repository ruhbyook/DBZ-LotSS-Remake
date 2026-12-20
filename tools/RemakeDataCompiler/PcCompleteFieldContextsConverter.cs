using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;

public static class PcCompleteFieldContextsConverter
{
    internal static string[] Add(JsonObject doc,OriginalEffectData source)
    {
        var decoder=new PcFieldArtConverter(source);var images=doc["FieldFlightArtwork"]!["Images"]!.AsObject();var added=new List<string>();
        var contexts=doc["WorldFlight"]!["Contexts"]!.AsArray();
        foreach(var family in new[]{1,2})
        {
            var r=decoder.Resources(family,22,false);var table=0x020000|source.ReadWord(0x028000+family*2);
            for(var pose=0;pose<25;pose++)Image($"field/player/{family}/22/{pose}",pose,0);
            for(var facing=0;facing<4;facing++)foreach(var stopped in new[]{false,true})Image(PcWorldFlightData.Streak(family,22,facing,stopped),stopped?2:source.ReadByte(0x0183B8+facing),source.ReadByte(0x0183A4+facing));
            void Image(string id,int pose,int flags)
            {
                if(images.ContainsKey(id))return;
                var d=decoder.Layout(0x020000|source.ReadWord(table+pose*2),r.Vram,r.Palette,0,flags,(flags&64)!=0,(flags&128)!=0);
                images.Add(id,JsonSerializer.SerializeToNode(new PcFieldFlightImage(new(id,"",d.Width,d.Height,d.X,d.Y,Convert.ToHexString(SHA256.HashData(d.Pixels)),d.Priority),d.Pixels)));added.Add(id);
            }
            if(!contexts.Any(c=>c!["Family"]!.GetValue<int>()==family&&c["Group"]!.GetValue<int>()==22))contexts.Add(JsonSerializer.SerializeToNode(new PcWorldFlightContext(family,22)));
        }
        return added.ToArray();
    }
    public static void Upgrade(string rom,string previous,string destination,string report)
    {
        if(File.Exists(destination)||File.Exists(report))throw new IOException("Preserve prior turbo artwork and reports.");
        var raw=File.ReadAllBytes(rom);var sourceHash=Convert.ToHexString(SHA256.HashData(raw));
        if(sourceHash!="F5226E5174E8EEE85FF4700A99BE8E35759F41419C97295C73DD33B3CD16010C")throw new InvalidDataException("Use supported English V1.02 source.");
        using var parent=new PcContent(previous,validateImagePixels:false,deferAnimations:true);
        if(parent.Data.LateGoku?.FieldArtwork is null)throw new InvalidDataException("Late Goku field artwork required.");
        JsonObject doc;using(var z=ZipFile.OpenRead(previous))using(var stream=z.GetEntry("game.json")!.Open())doc=JsonNode.Parse(stream)!.AsObject();
        var retained=doc.DeepClone();var added=Add(doc,new OriginalEffectData(raw));if(added.Length!=66)throw new InvalidDataException("Expected 66 missing field context images.");
        foreach(var list in new[]{doc["PreviousContentIdentities"]!.AsArray(),doc["Opening"]!["CompatibleParentIdentities"]!.AsArray()})
            if(!list.Any(v=>v!.GetValue<string>()==parent.Identity))list.Add(parent.Identity);
        var compared=doc.DeepClone();foreach(var id in added)compared["FieldFlightArtwork"]!["Images"]!.AsObject().Remove(id);
        foreach(var key in new[]{"PreviousContentIdentities"})compared[key]=retained[key]!.DeepClone();
        compared["Opening"]!["CompatibleParentIdentities"]=retained["Opening"]!["CompatibleParentIdentities"]!.DeepClone();
        compared["WorldFlight"]!["Contexts"]=retained["WorldFlight"]!["Contexts"]!.DeepClone();
        if(!JsonNode.DeepEquals(retained,compared))throw new InvalidDataException("Unrelated document data changed.");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);File.Copy(previous,destination);
        using(var z=ZipFile.Open(destination,ZipArchiveMode.Update)){z.GetEntry("game.json")!.Delete();using var output=z.CreateEntry("game.json",CompressionLevel.Fastest).Open();JsonSerializer.Serialize(output,doc);}
        var payloads=0;using(var old=ZipFile.OpenRead(previous))using(var fresh=ZipFile.OpenRead(destination))
        {
            if(old.Entries.Count!=fresh.Entries.Count)throw new InvalidDataException("Payload catalogue changed.");
            foreach(var item in old.Entries.Where(e=>e.FullName!="game.json")){using var a=item.Open();using var b=(fresh.GetEntry(item.FullName)??throw new InvalidDataException("Lost payload.")).Open();if(!SHA256.HashData(a).SequenceEqual(SHA256.HashData(b)))throw new InvalidDataException("Changed payload "+item.FullName);payloads++;}
        }
        using var check=new PcContent(destination,validateImagePixels:false,deferAnimations:true);
        File.WriteAllText(report,JsonSerializer.Serialize(new{Passed=true,SourceSha256=sourceHash,ParentIdentity=parent.Identity,ContentIdentity=check.Identity,AddedImages=added,AddedContexts=new[]{new PcWorldFlightContext(1,22),new PcWorldFlightContext(2,22)},RetainedPayloads=payloads,AllNonDocumentPayloadsUnchanged=true,UnrelatedDocumentDataUnchanged=true,RuntimeRomRequired=false,OriginalCpuExecuted=false},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine("Completed 66 source-decoded field context images.");
    }
}
