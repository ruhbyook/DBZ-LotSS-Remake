using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;

public static class PcLateGokuFieldArtworkConverter
{
    public static void Upgrade(string rom,string previous,string destination,string report)
    {
        if(File.Exists(destination)||File.Exists(report))throw new IOException("Preserve prior field artwork and reports.");
        var raw=File.ReadAllBytes(rom);var sourceHash=Convert.ToHexString(SHA256.HashData(raw));
        if(sourceHash!="F5226E5174E8EEE85FF4700A99BE8E35759F41419C97295C73DD33B3CD16010C")throw new InvalidDataException("Use the supported English V1.02 source.");
        using var parent=new PcContent(previous,validateImagePixels:false,deferAnimations:true);
        if(parent.Data.LateGoku?.FieldArtwork is not null)throw new InvalidDataException("Field artwork already qualified.");
        var src=new OriginalEffectData(raw);var converter=new PcFieldArtConverter(src);var resources=converter.Resources(0,22,false);var images=new Dictionary<string,PcFieldFlightImage>();
        foreach(var id in PcLateGokuFieldArtwork.Required(parent.Data))
        {
            var parts=id.Split('/');var player=parts[1]=="player";var obj=parts[1]=="object";var type=int.Parse(parts[4]);
            var pointer=obj?src.ReadWord(0x02802e+type*2):src.ReadWord((0x020000|src.ReadWord(player?0x028000:0x02806c+type*2))+(player?type:int.Parse(parts[5]))*2);
            var image=converter.Layout(0x020000|pointer,resources.Vram,resources.Palette,player?0:1);
            images.Add(id,new(new PcImage(id,"",image.Width,image.Height,image.X,image.Y,Convert.ToHexString(SHA256.HashData(image.Pixels)),image.Priority),image.Pixels));
        }
        JsonObject doc;using(var z=ZipFile.OpenRead(previous))using(var stream=z.GetEntry("game.json")!.Open())doc=JsonNode.Parse(stream)!.AsObject();
        doc["LateGoku"]!["FieldArtwork"]=JsonSerializer.SerializeToNode(new PcLateGokuFieldArtwork{Images=images});
        PcLateGokuFlightArtworkConverter.Add(doc,src);
        PcCompleteFieldContextsConverter.Add(doc,src);
        foreach(var list in new[]{doc["PreviousContentIdentities"]!.AsArray(),doc["Opening"]!["CompatibleParentIdentities"]!.AsArray()})
            if(!list.Any(v=>v!.GetValue<string>()==parent.Identity))list.Add(parent.Identity);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);File.Copy(previous,destination);
        using(var z=ZipFile.Open(destination,ZipArchiveMode.Update)){z.GetEntry("game.json")!.Delete();using var output=z.CreateEntry("game.json",CompressionLevel.Fastest).Open();JsonSerializer.Serialize(output,doc);}
        using var check=new PcContent(destination,validateImagePixels:false,deferAnimations:true);
        if(check.Data.Images.Count!=parent.Data.Images.Count||check.Data.LateGoku!.FieldArtwork!.Images.Count!=images.Count)throw new InvalidDataException("Global battle catalogue changed.");
        File.WriteAllText(report,JsonSerializer.Serialize(new{Passed=true,SourceSha256=sourceHash,ParentIdentity=parent.Identity,ContentIdentity=check.Identity,EmbeddedSprites=images.Count,SourcePlayerGroup=0,SourceObjectGroup=22,ExistingImageCatalogueUnchanged=true,CompressedPayloadHashVerificationRequired=true,RuntimeRomRequired=false,OriginalCpuExecuted=false},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine("Imported "+images.Count+" late Goku field sprites; global image/animation indices unchanged.");
    }
}
