using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;

public static class PcDodoriaShipUpgrade
{
    public static void Run(string rom,string previous,string destination)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial"))throw new IOException("Choose a fresh Dodoria ship package.");
        using var parent=new PcContent(previous,validateImagePixels:false,deferAnimations:true);
        using var original=ZipFile.OpenRead(previous);
        var source=new OriginalEffectData(File.ReadAllBytes(rom));var art=new PcFieldArtConverter(source);var resources=art.Resources(1,11,false);
        var table=0x020000|source.ReadWord(0x02806C+53*2);
        var frames=Enumerable.Range(0,4).Select(n=>art.Layout(0x020000|source.ReadWord(table+n*2),resources.Vram,resources.Palette,1)).ToArray();
        if(frames.Any(p=>!p.Pixels.Where((_,i)=>(i&3)==3).Any(a=>a!=0)))throw new InvalidDataException("Empty original explosion graphics.");
        var added=frames.Select((p,n)=>new PcImage($"field/dodoria-explosion/{n}",$"images/field/dodoria-explosion/{n}.rgba",p.Width,p.Height,p.X,p.Y,Hash(p.Pixels)){Priority=p.Priority}).ToArray();
        var images=parent.Data.Images.Concat(added).ToList();
        using var input=original.GetEntry("game.json")!.Open();var root=JsonNode.Parse(input)!;
        root["PreviousContentIdentities"]=JsonSerializer.SerializeToNode(parent.Data.PreviousContentIdentities.Append(parent.Identity).Distinct().ToArray());
        foreach(var image in added)root["Images"]!.AsArray().Add(JsonSerializer.SerializeToNode(image with{Priority=null,Columns=null}));
        var changed=added.Select((p,n)=>(p.Entry,frames[n].Pixels)).ToDictionary(p=>p.Entry,p=>p.Pixels);
        foreach(var name in new[]{"BinaryBank","PaletteBank"})
        {
            var descriptor=root["BattleArtwork"]!["Skills"]![name]!.AsObject();var entry=descriptor["Entry"]!.GetValue<string>();
            using var stream=original.GetEntry(entry)!.Open();using var buffer=new MemoryStream();stream.CopyTo(buffer);var bytes=buffer.ToArray();
            if(System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(14))!=parent.Data.Images.Count)throw new InvalidDataException("Image ancestry differs.");
            System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(14),images.Count);descriptor["Sha256"]=Hash(bytes);if(name=="PaletteBank")descriptor["CatalogueCount"]=images.Count;changed[entry]=bytes;
        }
        var masks=PcImageMaskCodec.Write(images);root["ImageMasks"]=JsonSerializer.SerializeToNode(new PcImageMaskBankAsset(PcImageMaskCodec.Entry,Hash(masks),images.Count));changed[PcImageMaskCodec.Entry]=masks;
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        using(var output=ZipFile.Open(destination+".partial",ZipArchiveMode.Create))
        {
        foreach(var entry in original.Entries){using var target=output.CreateEntry(entry.FullName,CompressionLevel.Fastest).Open();if(entry.FullName=="game.json")JsonSerializer.Serialize(target,root);else if(changed.TryGetValue(entry.FullName,out var bytes))target.Write(bytes);else{using var s=entry.Open();s.CopyTo(target);}}
        foreach(var image in added){using var target=output.CreateEntry(image.Entry,CompressionLevel.Fastest).Open();target.Write(changed[image.Entry]);}
        }
        using var check=new PcContent(destination+".partial",validateImagePixels:false,deferAnimations:true);using var result=ZipFile.OpenRead(destination+".partial");var retained=0;
        foreach(var entry in original.Entries.Where(e=>e.FullName!="game.json"&&!changed.ContainsKey(e.FullName))){using var a=entry.Open();using var b=result.GetEntry(entry.FullName)!.Open();if(!SHA256.HashData(a).SequenceEqual(SHA256.HashData(b)))throw new InvalidDataException("Unrelated Dodoria ship package entry differs.");retained++;}
        var identity=check.Identity;check.Dispose();result.Dispose();File.Move(destination+".partial",destination);
        File.WriteAllText(destination+".upgrade.json",JsonSerializer.Serialize(new{Passed=true,ParentIdentity=parent.Identity,ContentIdentity=identity,RetainedEntries=retained,ReplacedImages=0,AddedImages=4,OutputSha256=Hash(File.ReadAllBytes(destination))}));
    }
    private static string Hash(byte[] a)=>Convert.ToHexString(SHA256.HashData(a));
}
