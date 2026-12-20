using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;
public static class PcOptionalTrainingArtworkConverter
{
    public static object Upgrade(string rom,string previous,string destination)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial"))throw new IOException("Choose a fresh native optional-training package.");
        var source=new OriginalEffectData(File.ReadAllBytes(rom));
        if(source.ReadWord(0x02E226)!=0x0414||source.ReadWord(0x02E228)!=0x008C||
            source.ReadWord(0x03A47D)!=0x05CA||source.ReadWord(0x03A48D)!=0x06EA||
            source.ReadByte(0x03A3F3)!=0xA2||source.ReadWord(0x03A3F4)!=0x05DC)
            throw new InvalidDataException("Unexpected original optional-training source.");
        using var parent=new PcContent(previous,validateImagePixels:false,deferAnimations:true);
        using var archive=ZipFile.OpenRead(previous);using var document=archive.GetEntry("game.json")!.Open();var root=JsonNode.Parse(document)!.AsObject();
        var art=root["FieldMenuArtwork"]!.Deserialize<PcFieldMenuArtwork>()!;
        if(art.OptionalTraining is not null||art.Windows.ContainsKey(0x4D)||art.Windows.ContainsKey(9))throw new InvalidDataException("Native optional-training metadata already installed.");
        var positions=Enumerable.Range(0,9).Select(i=>(int)source.ReadWord(0x03A47D+i*2)).ToArray();
        foreach(var kind in new[]{9,0x4D})
        {
            var dimensions=source.ReadWord(0x02E0F2+kind*4);
            art.Windows.Add(kind,new(source.ReadWord(0x02E0F4+kind*4),dimensions&255,dimensions>>8,source.ReadWord(0x02E233+kind*3)));
        }
        art.OptionalTraining=new(positions,source.ReadWord(0x03A3F4));root["FieldMenuArtwork"]=JsonSerializer.SerializeToNode(art);
        foreach(var list in new[]{root["PreviousContentIdentities"]!.AsArray(),root["Opening"]!["CompatibleParentIdentities"]!.AsArray()})
            if(!list.Any(v=>v!.GetValue<string>()==parent.Identity))list.Add(parent.Identity);
        var hashes=archive.Entries.Where(e=>e.FullName!="game.json").ToDictionary(e=>e.FullName,e=>{using var s=e.Open();return Convert.ToHexString(SHA256.HashData(s));});
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);var partial=destination+".partial";File.Copy(previous,partial);
        try
        {
            using(var zip=ZipFile.Open(partial,ZipArchiveMode.Update)){zip.GetEntry("game.json")!.Delete();using var s=zip.CreateEntry("game.json",CompressionLevel.Fastest).Open();JsonSerializer.Serialize(s,root);}
            using(var check=new PcContent(partial,validateImagePixels:false,deferAnimations:true))if(check.Data.FieldMenuArtwork!.OptionalTraining is null)throw new InvalidDataException("Native optional-training metadata did not reload.");
            using(var zip=ZipFile.OpenRead(partial))foreach(var pair in hashes){using var s=zip.GetEntry(pair.Key)!.Open();if(Convert.ToHexString(SHA256.HashData(s))!=pair.Value)throw new InvalidDataException("Existing native asset payload changed.");}
            File.Move(partial,destination);
        }
        catch{if(File.Exists(partial))File.Delete(partial);throw;}
        var report=new{Passed=true,ParentIdentity=parent.Identity,Windows=new[]{9,0x4D},Positions=positions,RootCursor=0x5DC,OldPayloadsPreserved=hashes.Count,AllOldPayloadHashesIdentical=true,NewPayloadEntries=0,OriginalCpuExecuted=false,RuntimeRomRequired=false};
        File.WriteAllText(destination+".native-training-menu.json",JsonSerializer.Serialize(report,new JsonSerializerOptions{WriteIndented=true}));return report;
    }
}
