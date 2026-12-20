using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;
public static class PcNamekHealingCardArtworkConverter
{
    public static object Upgrade(string rom,string previous,string destination)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial"))throw new IOException("Choose a fresh native healing-menu package.");
        var source=new OriginalEffectData(File.ReadAllBytes(rom));
        if(source.ReadWord(0x02E1DE)!=0x0814||source.ReadWord(0x02E1E0)!=0x008C||source.ReadByte(0x01D54C)!=0xA2||source.ReadWord(0x01D54D)!=0x0668)
            throw new InvalidDataException("Unexpected original Namek selector source.");
        using var parent=new PcContent(previous,validateImagePixels:false,deferAnimations:true);
        using var archive=ZipFile.OpenRead(previous);using var document=archive.GetEntry("game.json")!.Open();var root=JsonNode.Parse(document)!.AsObject();
        var art=root["FieldMenuArtwork"]!.Deserialize<PcFieldMenuArtwork>()!;
        if(art.NamekHealingCards is not null||art.Windows.ContainsKey(0x3B))throw new InvalidDataException("Native Namek selector already installed.");
        var positions=Enumerable.Range(0,6).Select(i=>(int)source.ReadWord(0x01B317+i*2)).ToArray();
        art.Windows.Add(0x3B,new(0x008C,20,8,source.ReadWord(0x02E2E4)));
        art.NamekHealingCards=new(positions,source.ReadWord(0x01D54D));root["FieldMenuArtwork"]=JsonSerializer.SerializeToNode(art);
        foreach(var list in new[]{root["PreviousContentIdentities"]!.AsArray(),root["Opening"]!["CompatibleParentIdentities"]!.AsArray()})
            if(!list.Any(v=>v!.GetValue<string>()==parent.Identity))list.Add(parent.Identity);
        var hashes=archive.Entries.Where(e=>e.FullName!="game.json").ToDictionary(e=>e.FullName,e=>{using var s=e.Open();return Convert.ToHexString(SHA256.HashData(s));});
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);var partial=destination+".partial";File.Copy(previous,partial);
        try
        {
            using(var zip=ZipFile.Open(partial,ZipArchiveMode.Update)){zip.GetEntry("game.json")!.Delete();using var s=zip.CreateEntry("game.json",CompressionLevel.Fastest).Open();JsonSerializer.Serialize(s,root);}
            using(var check=new PcContent(partial,validateImagePixels:false,deferAnimations:true))if(check.Data.FieldMenuArtwork!.NamekHealingCards is null)throw new InvalidDataException("Native Namek menu metadata did not reload.");
            using(var zip=ZipFile.OpenRead(partial))foreach(var pair in hashes){using var s=zip.GetEntry(pair.Key)!.Open();if(Convert.ToHexString(SHA256.HashData(s))!=pair.Value)throw new InvalidDataException("Existing native asset payload changed.");}
            File.Move(partial,destination);
        }
        catch{if(File.Exists(partial))File.Delete(partial);throw;}
        var report=new{Passed=true,ParentIdentity=parent.Identity,Window=0x3B,Positions=positions,LowerCursor=0x668,OldPayloadsPreserved=hashes.Count,AllOldPayloadHashesIdentical=true,NewPayloadEntries=0,OriginalCpuExecuted=false,RuntimeRomRequired=false};
        File.WriteAllText(destination+".native-healing-menu.json",JsonSerializer.Serialize(report,new JsonSerializerOptions{WriteIndented=true}));return report;
    }
}
