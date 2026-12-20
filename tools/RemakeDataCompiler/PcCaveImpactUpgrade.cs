using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;

public static class PcCaveImpactUpgrade
{
    public static void Run(string rom,string previous,string destination)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial"))throw new IOException("Choose a fresh cave package.");
        using var parent=new PcContent(previous,validateImagePixels:false,deferAnimations:true);
        using var original=ZipFile.OpenRead(previous);
        var source=new OriginalEffectData(File.ReadAllBytes(rom));var art=new PcFieldArtConverter(source);var resources=art.Resources(1,12,false);
        var table=0x020000|source.ReadWord(0x02806C+57*2);
        // Actor B9 pose40 uses OBJ bank zero and no X flip in 03:B588.
        var frames=Enumerable.Range(0,2).Select(n=>art.Layout(0x020000|source.ReadWord(table+n*2),resources.Vram,resources.Palette,0)).ToArray();
        const string id="field/cave-impact";var old=parent.Image(id);var p=frames[0];var next=frames[1];
        var replacement=old with{Width=p.Width,Height=p.Height,OriginX=p.X,OriginY=p.Y,Sha256=Hash(p.Pixels),Priority=p.Priority};
        var added=new PcImage(id+"/1","images/field/cave-impact/1.rgba",next.Width,next.Height,next.X,next.Y,Hash(next.Pixels)){Priority=next.Priority};
        var images=parent.Data.Images.Select(i=>i.Id==id?replacement:i).Append(added).ToList();
        using var input=original.GetEntry("game.json")!.Open();var root=JsonNode.Parse(input)!;
        root["PreviousContentIdentities"]=JsonSerializer.SerializeToNode(parent.Data.PreviousContentIdentities.Append(parent.Identity).Distinct().ToArray());
        var index=parent.Data.Images.FindIndex(i=>i.Id==id);root["Images"]!.AsArray()[index]=JsonSerializer.SerializeToNode(replacement with{Priority=null,Columns=null});
        root["Images"]!.AsArray().Add(JsonSerializer.SerializeToNode(added with{Priority=null,Columns=null}));
        var changed=new Dictionary<string,byte[]>{{old.Entry,p.Pixels},{added.Entry,next.Pixels}};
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
        using(var target=output.CreateEntry(added.Entry,CompressionLevel.Fastest).Open())target.Write(next.Pixels);
        }
        using var check=new PcContent(destination+".partial",validateImagePixels:false,deferAnimations:true);using var result=ZipFile.OpenRead(destination+".partial");var retained=0;
        foreach(var entry in original.Entries.Where(e=>e.FullName!="game.json"&&!changed.ContainsKey(e.FullName))){using var a=entry.Open();using var b=result.GetEntry(entry.FullName)!.Open();if(!SHA256.HashData(a).SequenceEqual(SHA256.HashData(b)))throw new InvalidDataException("Unrelated cave package entry differs.");retained++;}
        var identity=check.Identity;check.Dispose();result.Dispose();File.Move(destination+".partial",destination);
        File.WriteAllText(destination+".upgrade.json",JsonSerializer.Serialize(new{Passed=true,ParentIdentity=parent.Identity,ContentIdentity=identity,RetainedEntries=retained,ReplacedImages=1,AddedImages=1,OutputSha256=Hash(File.ReadAllBytes(destination))}));
    }
    private static string Hash(byte[] a)=>Convert.ToHexString(SHA256.HashData(a));
}
