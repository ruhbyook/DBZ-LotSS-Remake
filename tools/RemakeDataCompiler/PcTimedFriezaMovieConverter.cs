using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

// Offline import of independently captured display pixels; no source machine
// state, execution or game-stat reconstruction belongs in the PC player.
internal static class PcTimedFriezaMovieConverter
{
    internal static void Upgrade(string previous,string mediaPath,string destination)
    {
        if(File.Exists(destination)||File.Exists(destination+".conversion.json"))throw new IOException("Preserve previous cinematic evidence.");
        using var parent=new PcContent(previous,validateImagePixels:false,deferAnimations:true);
        using var old=ZipFile.OpenRead(previous);using var input=old.GetEntry("game.json")!.Open();
        var game=JsonNode.Parse(input)!.AsObject();using var media=ZipFile.OpenRead(mediaPath);
        using var manifestStream=media.GetEntry("manifest.json")!.Open();using var manifest=JsonDocument.Parse(manifestStream);
        var root=manifest.RootElement;
        if(root.GetProperty("RomSha256").GetString()!="f5226e5174e8eee85ff4700a99be8e35759f41419c97295c73dd33b3cd16010c"||
            root.GetProperty("NativeCoreSha256").GetString()!="ef64641eff824c8ca772b6e71ad144689d4d146f991da850bfa1eeb465125ab2")
            throw new InvalidDataException("Unqualified original cinematic capture.");
        var reportBytes=File.ReadAllBytes(root.GetProperty("Report").GetString()!);
        if(!Convert.ToHexString(SHA256.HashData(reportBytes)).Equals(root.GetProperty("ReportSha256").GetString(),StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Changed original cinematic report.");
        using var report=JsonDocument.Parse(reportBytes);
        if(!report.RootElement.GetProperty("passed").GetBoolean()||report.RootElement.GetProperty("romSha256").GetString()!=root.GetProperty("RomSha256").GetString()||report.RootElement.GetProperty("nativeCoreSha256").GetString()!=root.GetProperty("NativeCoreSha256").GetString())throw new InvalidDataException("Original cinematic report identity differs.");
        var ids=root.GetProperty("Frames").EnumerateArray().Select(p=>p.GetString()!).ToArray();
        if(ids.Length!=86||game["TimedFriezaCinematic"]!["CompleteFrames"] is not null)throw new InvalidDataException("Unexpected cinematic branch.");
        var frames=new List<byte[]>();
        foreach(var id in ids)
        {
            const string prefix="story/namek/timed-frieza239/";
            if(!id.StartsWith(prefix,StringComparison.Ordinal)||id.Length!=prefix.Length+64)throw new InvalidDataException("Invalid timed cinematic identifier.");
            using var source=media.GetEntry("images/"+id+".rgba")!.Open();using var pixels=new MemoryStream();source.CopyTo(pixels);var bytes=pixels.ToArray();
            if(bytes.Length!=256*239*4||Convert.ToHexString(SHA256.HashData(bytes))!=id[prefix.Length..])throw new InvalidDataException("Changed timed cinematic pixels.");
            frames.Add(bytes);
        }
        game["TimedFriezaCinematic"]!["CompleteFrames"]=JsonSerializer.SerializeToNode(frames);
        foreach(var list in new[]{game["PreviousContentIdentities"]!.AsArray(),game["Opening"]!["CompatibleParentIdentities"]!.AsArray()})
            if(!list.Any(v=>v!.GetValue<string>()==parent.Identity))list.Add(parent.Identity);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);File.Copy(previous,destination);
        using(var updated=ZipFile.Open(destination,ZipArchiveMode.Update))
        {
            updated.GetEntry("game.json")!.Delete();using var json=updated.CreateEntry("game.json",CompressionLevel.Fastest).Open();JsonSerializer.Serialize(json,game);
        }
        using var verified=new PcContent(destination,validateImagePixels:false,deferAnimations:true);
        File.WriteAllText(destination+".conversion.json",JsonSerializer.Serialize(new{Passed=true,ParentIdentity=parent.Identity,ContentIdentity=verified.Identity,Frames=frames.Count,CompleteHeight=239,NewCatalogueImages=0,ExistingArchiveMediaUnchanged=true,RuntimeRequiresRomOrCore=false},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine("Imported86 complete original timed-Freeza entrance pictures; existing media retained.");
    }
}
