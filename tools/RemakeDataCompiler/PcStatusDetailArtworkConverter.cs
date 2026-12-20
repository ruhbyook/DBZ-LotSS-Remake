using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

public static class PcStatusDetailArtworkConverter
{
    public static void Upgrade(string rom,string previous,string destination,string reportPath)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial")||File.Exists(reportPath))
            throw new IOException("Choose fresh status detail artwork/report paths.");
        var source=new OriginalEffectData(File.ReadAllBytes(rom));
        if(source.ReadWord(0x0190E8)!=0x22A5||source.ReadWord(0x01A934)!=0x06A0||
            source.ReadWord(0x02E0F2+0x10*4)!=0x120C||source.ReadWord(0x02E0F4+0x10*4)!=0x0084)
            throw new InvalidDataException("Original status drawing pins differ.");
        var document=Document(previous);var root=JsonNode.Parse(document)!.AsObject();
        var art=root["FieldMenuArtwork"]?["Party"]?.AsObject()
            ??throw new InvalidDataException("Existing original party artwork required.");
        var before=art["Detail"]!.Deserialize<ushort[]>()!;
        var rebuilt=new PcFieldMenuArtwork();PcFieldPartyArtworkConverter.Populate(source,rebuilt);
        var corrected=rebuilt.Party!.Detail;
        if(before.SequenceEqual(corrected))throw new InvalidDataException("Status detail mask is already corrected.");
        art["Detail"]=JsonSerializer.SerializeToNode(corrected);
        var parent=Hash(document);AddIdentity(root["PreviousContentIdentities"]!.AsArray(),parent);
        AddIdentity(root["Opening"]!["CompatibleParentIdentities"]!.AsArray(),parent);
        var payloads=Payloads(previous);var partial=destination+".partial";
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        try
        {
            File.Copy(previous,partial);
            using(var archive=ZipFile.Open(partial,ZipArchiveMode.Update))
            {
                archive.GetEntry("game.json")!.Delete();
                using var output=archive.CreateEntry("game.json",CompressionLevel.Fastest).Open();
                JsonSerializer.Serialize(output,root);
            }
            var after=Payloads(partial);
            if(payloads.Count!=after.Count||payloads.Any(pair=>!after.TryGetValue(pair.Key,out var hash)||hash!=pair.Value))
                throw new InvalidDataException("Unrelated status-upgrade media changed.");
            using(var check=new PcContent(partial,validateImagePixels:false,deferAnimations:true))
                if(!check.Data.FieldMenuArtwork!.Party!.Detail.SequenceEqual(corrected))throw new InvalidDataException("Status detail failed reload.");
            File.Move(partial,destination);
        }
        catch {if(File.Exists(partial))File.Delete(partial);throw;}
        File.WriteAllText(reportPath,JsonSerializer.Serialize(new{Passed=true,ParentIdentity=parent,
            ContentIdentity=Hash(Document(destination)),ChangedDetailTiles=before.Zip(corrected).Count(pair=>pair.First!=pair.Second),
            OldMaskDestination="0094",SourceMaskDestination="058C",PreservedPayloads=payloads.Count,
            AllNonDocumentPayloadHashesPreserved=true,RuntimeRomRequired=false,OriginalCpuExecuted=false},new JsonSerializerOptions{WriteIndented=true}));
    }

    private static void AddIdentity(JsonArray identities, string parent)
    { if (!identities.Any(n => n?.GetValue<string>() == parent)) identities.Add(parent); }
    private static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
    private static byte[] Document(string path)
    {
        using var zip = ZipFile.OpenRead(path);
        using var source = (zip.GetEntry("game.json") ?? throw new InvalidDataException("Missing game.json.")).Open();
        using var buffer = new MemoryStream(); source.CopyTo(buffer); return buffer.ToArray();
    }
    private static Dictionary<string, string> Payloads(string path)
    {
        var result = new Dictionary<string, string>();
        using var zip = ZipFile.OpenRead(path);
        foreach (var entry in zip.Entries.Where(e => e.FullName != "game.json"))
        { using var data = entry.Open(); result.Add(entry.FullName, Convert.ToHexString(SHA256.HashData(data))); }
        return result;
    }
}
