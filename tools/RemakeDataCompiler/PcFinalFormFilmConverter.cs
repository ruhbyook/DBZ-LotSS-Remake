using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;
internal static class PcFinalFormFilmConverter
{
    internal static void Upgrade(string previous,string preparedPath,string destination)
    {
        if(File.Exists(destination)||File.Exists(destination+".conversion.json"))throw new IOException("Preserve earlier final-form content.");
        using var parent=new PcContent(previous,validateImagePixels:false,deferAnimations:true);
        using var prepared=JsonDocument.Parse(File.ReadAllBytes(preparedPath));var input=prepared.RootElement;
        if(input.GetProperty("RomSha256").GetString()!="f5226e5174e8eee85ff4700a99be8e35759f41419c97295c73dd33b3cd16010c"||
            input.GetProperty("NativeCoreSha256").GetString()!="ef64641eff824c8ca772b6e71ad144689d4d146f991da850bfa1eeb465125ab2"||
            input.GetProperty("SourceStart").GetInt32()!=1089||input.GetProperty("SourceEnd").GetInt32()!=1945)
            throw new InvalidDataException("Unqualified original final-form scene.");
        foreach(var item in input.GetProperty("OriginalReports").EnumerateArray())
        {
            var bytes=File.ReadAllBytes(item.GetProperty("Path").GetString()!);
            if(!Convert.ToHexString(SHA256.HashData(bytes)).Equals(item.GetProperty("Sha256").GetString(),StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Changed final-form source report.");
            using var report=JsonDocument.Parse(bytes);var r=report.RootElement;
            if(!r.GetProperty("passed").GetBoolean()||r.GetProperty("romSha256").GetString()!=input.GetProperty("RomSha256").GetString()||
                r.GetProperty("nativeCoreSha256").GetString()!=input.GetProperty("NativeCoreSha256").GetString())throw new InvalidDataException("Invalid final-form source identity.");
        }
        var tracks=parent.Data.Transformations!.Tracks.Where(t=>t.From==55).ToArray();
        foreach(var track in tracks.GroupBy(t=>t.Clip).Select(g=>g.First()))
        {
            var clip=parent.Data.BattleArtwork!.Skills!.Clips[track.Clip];
            string Signature(object value)=>Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(value)));
            if(Signature(clip.Effects)!=input.GetProperty("EffectSignature").GetString()||
                Signature(clip.Visuals)!=input.GetProperty("VisualSignature").GetString())
                throw new InvalidDataException("Final-form graphics vary by finishing actor.");
        }
        var film=JsonSerializer.Deserialize<PcFinalFormFilmData>(input.GetProperty("Data"))!;film.Validate();
        using var old=ZipFile.OpenRead(previous);using var stream=old.GetEntry("game.json")!.Open();var game=JsonNode.Parse(stream)!.AsObject();
        if(game["Transformations"]!["FinalFormFilm"] is not null)throw new InvalidDataException("Final-form film already present.");
        game["Transformations"]!["FinalFormFilm"]=JsonNode.Parse(input.GetProperty("Data").GetRawText());
        foreach(var list in new[]{game["PreviousContentIdentities"]!.AsArray(),game["Opening"]!["CompatibleParentIdentities"]!.AsArray()})
            if(!list.Any(v=>v!.GetValue<string>()==parent.Identity))list.Add(parent.Identity);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);File.Copy(previous,destination);
        using(var updated=ZipFile.Open(destination,ZipArchiveMode.Update))
        {
            updated.GetEntry("game.json")!.Delete();using var output=updated.CreateEntry("game.json",CompressionLevel.Fastest).Open();JsonSerializer.Serialize(output,game);
        }
        using var check=new PcContent(destination,validateImagePixels:false,deferAnimations:true);
        File.WriteAllText(destination+".conversion.json",JsonSerializer.Serialize(new{Passed=true,ParentIdentity=parent.Identity,ContentIdentity=check.Identity,
            CompleteFrames=film.Frames.Length,UniquePictures=film.Pictures.Length,FinishingActors=tracks.Length,ExistingMediaUnchanged=true,RuntimeRequiresRomOrCore=false},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine("Imported complete final-form scene and battle dialogue; existing media retained.");
    }
}
