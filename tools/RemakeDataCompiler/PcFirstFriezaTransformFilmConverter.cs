using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;
internal static class PcFirstFriezaTransformFilmConverter
{
    internal static void Upgrade(string previous,string preparedPath,string destination)
    {
        if(File.Exists(destination)||File.Exists(destination+".conversion.json"))throw new IOException("Preserve previous transformation content.");
        using var parent=new PcContent(previous,validateImagePixels:false,deferAnimations:true);
        using var prepared=JsonDocument.Parse(File.ReadAllBytes(preparedPath));var input=prepared.RootElement;
        if(input.GetProperty("RomSha256").GetString()!="f5226e5174e8eee85ff4700a99be8e35759f41419c97295c73dd33b3cd16010c"||
            input.GetProperty("NativeCoreSha256").GetString()!="ef64641eff824c8ca772b6e71ad144689d4d146f991da850bfa1eeb465125ab2")throw new InvalidDataException("Unqualified original transformation capture.");
        foreach(var item in input.GetProperty("OriginalReports").EnumerateArray())
        {
            var bytes=File.ReadAllBytes(item.GetProperty("Path").GetString()!);
            if(!Convert.ToHexString(SHA256.HashData(bytes)).Equals(item.GetProperty("Sha256").GetString(),StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Changed transformation report.");
            using var report=JsonDocument.Parse(bytes);
            if(!report.RootElement.GetProperty("passed").GetBoolean()||report.RootElement.GetProperty("romSha256").GetString()!=input.GetProperty("RomSha256").GetString()||report.RootElement.GetProperty("nativeCoreSha256").GetString()!=input.GetProperty("NativeCoreSha256").GetString())throw new InvalidDataException("Invalid original transformation identity.");
        }
        var visuals=parent.Data.Transformations!.Tracks.Where(t=>t.From==53).Select(t=>parent.Data.BattleArtwork!.Skills!.Clips[t.Clip])
            .Select(c=>Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new{c.Effects,c.Visuals})))).Distinct().ToArray();
        if(visuals.Length!=1||visuals[0]!=input.GetProperty("ContextSignature").GetString())throw new InvalidDataException("First-form transformation graphics vary by finishing actor.");
        var film=JsonSerializer.Deserialize<PcFirstFriezaTransformFilmData>(input.GetProperty("Data"))!;film.Validate();
        using var old=ZipFile.OpenRead(previous);using var stream=old.GetEntry("game.json")!.Open();var game=JsonNode.Parse(stream)!.AsObject();
        if(game["FirstFrieza"]!["TransformationFilm"] is not null)throw new InvalidDataException("Transformation film already present.");
        game["FirstFrieza"]!["TransformationFilm"]=JsonNode.Parse(input.GetProperty("Data").GetRawText());
        foreach(var list in new[]{game["PreviousContentIdentities"]!.AsArray(),game["Opening"]!["CompatibleParentIdentities"]!.AsArray()})if(!list.Any(v=>v!.GetValue<string>()==parent.Identity))list.Add(parent.Identity);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);File.Copy(previous,destination);
        using(var updated=ZipFile.Open(destination,ZipArchiveMode.Update)){updated.GetEntry("game.json")!.Delete();using var output=updated.CreateEntry("game.json",CompressionLevel.Fastest).Open();JsonSerializer.Serialize(output,game);}
        using var check=new PcContent(destination,validateImagePixels:false,deferAnimations:true);
        File.WriteAllText(destination+".conversion.json",JsonSerializer.Serialize(new{Passed=true,ParentIdentity=parent.Identity,ContentIdentity=check.Identity,CompleteFrames=film.Frames.Length,UniquePictures=film.Pictures.Length,FinishingActors=parent.Data.Transformations.Tracks.Count(t=>t.From==53),ContextSignature=visuals[0],ExistingMediaUnchanged=true,RuntimeRequiresRomOrCore=false},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine("Imported complete first-form transformation, automatic captions and form2 return; existing media retained.");
    }
}
