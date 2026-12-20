using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

public static class PcPorungaFooterConverter
{
    public static void Upgrade(string previous,string footerPath,string destination)
    {
        if(File.Exists(destination)||File.Exists(destination+".conversion.json"))throw new IOException("Choose fresh Porunga content outputs.");
        using var parent=new PcContent(previous,validateImagePixels:false,deferAnimations:true);
        using var old=ZipFile.OpenRead(previous);using var input=old.GetEntry("game.json")!.Open();
        var game=JsonNode.Parse(input)!.AsObject();var footerBytes=File.ReadAllBytes(footerPath);
        var prepared=JsonNode.Parse(footerBytes)!.AsObject();var dende=game["Dende"]!.AsObject();
        if(dende["MovieFooters"] is not null)throw new InvalidDataException("Porunga movie footers are already present.");
        dende["MovieFooters"]=prepared["MovieFooters"]!.DeepClone();
        dende["SettledPages"]=prepared["SettledPages"]!.DeepClone();
        void Bind(JsonArray clips,JsonArray rows)
        {
            if(clips.Count!=rows.Count)throw new InvalidDataException("Incorrect footer branch count.");
            for(var i=0;i<clips.Count;i++)
            {
                if(clips[i]!["Frames"]!.AsArray().Count!=rows[i]!.AsArray().Count)throw new InvalidDataException("Incorrect movie footer length.");
                clips[i]!["FooterFrames"]=rows[i]!.DeepClone();
            }
        }
        Bind(dende["Variants"]!.AsArray(),prepared["DefaultFrames"]!.AsArray());
        Bind(dende["Rewards"]!["MoonVariants"]!.AsArray(),prepared["MoonFrames"]!.AsArray());
        foreach(var list in new[]{game["PreviousContentIdentities"]!.AsArray(),game["Opening"]!["CompatibleParentIdentities"]!.AsArray()})
            if(!list.Any(v=>v!.GetValue<string>()==parent.Identity))list.Add(parent.Identity);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);File.Copy(previous,destination);
        using(var updated=ZipFile.Open(destination,ZipArchiveMode.Update))
        {updated.GetEntry("game.json")!.Delete();using var output=updated.CreateEntry("game.json",CompressionLevel.Fastest).Open();JsonSerializer.Serialize(output,game);}
        using var verified=new PcContent(destination,validateImagePixels:false,deferAnimations:true);
        if(verified.Data.Dende.MovieFooters is not{Length:>0 and <=512})throw new InvalidDataException("Unexpected qualified Porunga footer bank.");
        File.WriteAllText(destination+".conversion.json",JsonSerializer.Serialize(new{Passed=true,ParentIdentity=parent.Identity,ContentIdentity=verified.Identity,FooterCount=verified.Data.Dende.MovieFooters!.Length,FooterSha256=Convert.ToHexString(SHA256.HashData(footerBytes)),ExistingArchiveMediaUnchanged=true,RuntimeRequiresRomOrCore=false},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine("Converted the six existing Porunga movies to complete239-row presentation without changing prior media or timing.");
    }
}
