using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;
public static class PcFieldPresentationArtworkConverter
{
    public static void Upgrade(string rom,string previous,string destination,string report)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial")||File.Exists(report))throw new IOException("Choose fresh field portrait output/report paths.");
        var bytes=File.ReadAllBytes(rom);var sourceHash=Convert.ToHexString(SHA256.HashData(bytes));
        if(sourceHash!="F5226E5174E8EEE85FF4700A99BE8E35759F41419C97295C73DD33B3CD16010C")throw new InvalidDataException("Unexpected original field portrait source.");
        var source=new OriginalEffectData(bytes);
        if(source.ReadWord(0x02A3B4+0x93*3)!=0xE600||source.ReadByte(0x02A3B4+0x93*3+2)!=9||
            !Enumerable.Range(0,27).Select(i=>source.ReadByte(0x01D320+i)).SequenceEqual(new byte[]{0xAD,0xE7,1,0x4A,0x90,0x13,0xAD,0xA0,1,0xC9,0x30,0xD0,0x0C,0xAD,1,0x0D,0xC9,0x74,0xD0,5,0xA9,0x93,0x8D,1,0x0D,0x6B,0x5A}))
            throw new InvalidDataException("Unexpected dynamic Namek merchant portrait descriptor/condition.");
        byte[] document;using(var zip=ZipFile.OpenRead(previous))using(var stream=zip.GetEntry("game.json")!.Open())using(var buffer=new MemoryStream()){stream.CopyTo(buffer);document=buffer.ToArray();}
        var root=JsonNode.Parse(document)!.AsObject();var portraits=root["DialogueArtwork"]!["Portraits"]!.AsArray();
        if(portraits.Any(p=>p!["Id"]!.GetValue<int>()==0x93))throw new InvalidDataException("Dynamic merchant portrait already exists.");
        var before=portraits.DeepClone();var portrait=PcDialogueArtworkConverter.ResolvePortrait(source,0x93);
        if(portrait.Id!=0x93||portrait.Width!=32||portrait.Height!=32||portrait.Pixels.Length!=4096||!portrait.Pixels.Where((_,i)=>i%4==3).Any(a=>a!=0))throw new InvalidDataException("Invalid source merchant portrait geometry/pixels.");
        portraits.Add(JsonSerializer.SerializeToNode(portrait));
        if(!JsonNode.DeepEquals(before,new JsonArray(portraits.Take(portraits.Count-1).Select(n=>n!.DeepClone()).ToArray())))throw new InvalidDataException("Existing dialogue portraits changed.");
        var parent=Convert.ToHexString(SHA256.HashData(document));foreach(var list in new[]{root["PreviousContentIdentities"]!.AsArray(),root["Opening"]!["CompatibleParentIdentities"]!.AsArray()})if(!list.Any(n=>n!.GetValue<string>()==parent))list.Add(parent);
        var payloads=Payloads(previous);Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);var partial=destination+".partial";
        try
        {
            File.Copy(previous,partial);using(var zip=ZipFile.Open(partial,ZipArchiveMode.Update)){zip.GetEntry("game.json")!.Delete();using var stream=zip.CreateEntry("game.json",CompressionLevel.Fastest).Open();JsonSerializer.Serialize(stream,root);}
            var after=Payloads(partial);if(payloads.Count!=after.Count||payloads.Any(p=>!after.TryGetValue(p.Key,out var hash)||hash!=p.Value))throw new InvalidDataException("Field portrait upgrade changed existing media.");
            using(var check=new PcContent(partial,validateImagePixels:false,deferAnimations:true))
            {
                var actual=check.Data.DialogueArtwork!.Portraits.Single(p=>p.Id==0x93);
                if(JsonSerializer.Serialize(actual)!=JsonSerializer.Serialize(portrait)||!check.Data.PreviousContentIdentities.Contains(parent)||!check.Data.Opening.CompatibleParentIdentities.Contains(parent))throw new InvalidDataException("Field portrait failed strict loader/compatibility round trip.");
            }
            File.Move(partial,destination);
        }
        catch{if(File.Exists(partial))File.Delete(partial);throw;}
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(report))!);File.WriteAllText(report,JsonSerializer.Serialize(new{Passed=true,SourceSha256=sourceHash,ParentIdentity=parent,AddedPortrait=portrait.Id,Descriptor="09:E600",Rectangle=new{portrait.X,portrait.Y,portrait.Width,portrait.Height},PixelsSha256=Convert.ToHexString(SHA256.HashData(portrait.Pixels)),ExistingPortraits=portraits.Count-1,ExistingPortraitsUnchanged=true,AllNonDocumentPayloadHashesPreserved=true,Payloads=payloads.Count,RuntimeRomRequired=false,OriginalCpuExecuted=false},new JsonSerializerOptions{WriteIndented=true}));
    }
    private static Dictionary<string,string> Payloads(string path){using var zip=ZipFile.OpenRead(path);return zip.Entries.Where(e=>e.FullName!="game.json").ToDictionary(e=>e.FullName,e=>{using var s=e.Open();return Convert.ToHexString(SHA256.HashData(s));});}
}
