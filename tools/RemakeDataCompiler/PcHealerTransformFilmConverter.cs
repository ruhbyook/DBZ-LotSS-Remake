using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;
internal static class PcHealerTransformFilmConverter
{
    internal static void Upgrade(string previous,string prepared,string destination)
    {
        if(File.Exists(destination))throw new IOException("Preserve earlier healer-route content.");
        using var parent=new PcContent(previous,validateImagePixels:false,deferAnimations:true);
        using var input=JsonDocument.Parse(File.ReadAllBytes(prepared));var r=input.RootElement;
        var source=File.ReadAllBytes(r.GetProperty("OriginalReport").GetString()!);
        if(!Convert.ToHexString(SHA256.HashData(source)).Equals(r.GetProperty("OriginalReportSha256").GetString(),StringComparison.OrdinalIgnoreCase)||
            r.GetProperty("RomSha256").GetString()!="f5226e5174e8eee85ff4700a99be8e35759f41419c97295c73dd33b3cd16010c"||
            r.GetProperty("NativeCoreSha256").GetString()!="ef64641eff824c8ca772b6e71ad144689d4d146f991da850bfa1eeb465125ab2"||
            r.GetProperty("SourceStart").GetInt32()!=2049||r.GetProperty("SourceEnd").GetInt32()!=2886)
            throw new InvalidDataException("Unqualified original healer-route transformation.");
        using var report=JsonDocument.Parse(source);
        if(!report.RootElement.GetProperty("passed").GetBoolean()||report.RootElement.GetProperty("romSha256").GetString()!=r.GetProperty("RomSha256").GetString()||
            report.RootElement.GetProperty("nativeCoreSha256").GetString()!=r.GetProperty("NativeCoreSha256").GetString())throw new InvalidDataException("Changed healer-route source.");
        var film=JsonSerializer.Deserialize<PcHealerTransformFilmData>(r.GetProperty("Data"))!;film.Validate();
        using var old=ZipFile.OpenRead(previous);using var stream=old.GetEntry("game.json")!.Open();var game=JsonNode.Parse(stream)!.AsObject();
        if(game["Transformations"]!["FinalFormFilm"] is null||game["Transformations"]!["FinalFormFilm"]!["Healer"] is not null)throw new InvalidDataException("Unexpected healer-route parent.");
        game["Transformations"]!["FinalFormFilm"]!["Healer"]=JsonNode.Parse(r.GetProperty("Data").GetRawText());
        foreach(var list in new[]{game["PreviousContentIdentities"]!.AsArray(),game["Opening"]!["CompatibleParentIdentities"]!.AsArray()})
            if(!list.Any(v=>v!.GetValue<string>()==parent.Identity))list.Add(parent.Identity);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);File.Copy(previous,destination);
        using(var updated=ZipFile.Open(destination,ZipArchiveMode.Update))
        {
            updated.GetEntry("game.json")!.Delete();using var output=updated.CreateEntry("game.json",CompressionLevel.Fastest).Open();JsonSerializer.Serialize(output,game);
        }
        using var check=new PcContent(destination,validateImagePixels:false,deferAnimations:true);
        File.WriteAllText(destination+".conversion.json",JsonSerializer.Serialize(new{Passed=true,ParentIdentity=parent.Identity,ContentIdentity=check.Identity,
            CompleteFrames=film.Frames.Length,UniquePictures=film.Pictures.Length,ExistingMediaUnchanged=true,RuntimeRequiresRomOrCore=false},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine("Imported the complete healer-route transformation; existing media retained.");
    }
}
