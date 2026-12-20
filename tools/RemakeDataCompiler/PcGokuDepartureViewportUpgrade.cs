using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;

public static class PcGokuDepartureViewportUpgrade
{
    public static void Run(string rom,string previous,string destination)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial"))throw new IOException("Choose a fresh Goku ship package.");
        using var parent=new PcContent(previous,validateImagePixels:false,deferAnimations:true);
        using var original=ZipFile.OpenRead(previous);
        var scene=new PcGokuDepartureReference.Scene(new OriginalEffectData(File.ReadAllBytes(rom)));
        var pixels=scene.Render(true);
        var added=new List<PcImage>{new("story/goku-ship/viewport","images/story/goku-ship/viewport.rgba",256,224,0,0,Hash(pixels),scene.OverlayPriority())};
        var changed=new Dictionary<string,byte[]>{{added[0].Entry,pixels}};
        for(var step=1;step<=8;step++)
        {
            scene.BlendGround();var groundPixels=scene.GroundPixels();
            var id=$"story/goku-ship/ascent-{step}";var entry="images/"+id+".rgba";
            added.Add(new(id,entry,512,256,0,0,Hash(groundPixels)));changed.Add(entry,groundPixels);
        }
        var starScene=new PcGokuDepartureReference.Scene(new OriginalEffectData(File.ReadAllBytes(rom)));starScene.StartFlight();
        for(var frame=0;frame<=96;frame++)starScene.Advance(frame);
        var starIds=new[]{new List<string>(),new List<string>()};
        for(var step=0;step<=16;step++)
        {
            for(var layer=0;layer<2;layer++)
            {
                var plane=starScene.SpacePlane(layer);var id=$"story/goku-ship/space-{layer}-{step}";var entry="images/"+id+".rgba";
                added.Add(new(id,entry,256,256,0,0,Hash(plane.Pixels),plane.Priority));changed.Add(entry,plane.Pixels);starIds[layer].Add(id);
            }
            if(step<16)starScene.BlendSpace();
        }
        var images=parent.Data.Images.Concat(added).ToList();
        using var input=original.GetEntry("game.json")!.Open();var root=JsonNode.Parse(input)!;
        root["PreviousContentIdentities"]=JsonSerializer.SerializeToNode(parent.Data.PreviousContentIdentities.Append(parent.Identity).Distinct().ToArray());
        root["GokuShip"]!["ViewportImage"]=added[0].Id;root["GokuShip"]!["AscentGroundImages"]=JsonSerializer.SerializeToNode(added.Skip(1).Take(8).Select(i=>i.Id).ToArray());
        root["GokuShip"]!["SpaceNearImages"]=JsonSerializer.SerializeToNode(starIds[0]);
        root["GokuShip"]!["SpaceFarImages"]=JsonSerializer.SerializeToNode(starIds[1]);
        foreach(var im in added)root["Images"]!.AsArray().Add(JsonSerializer.SerializeToNode(im with{Priority=null,Columns=null}));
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
        foreach(var entry in original.Entries.Where(e=>e.FullName!="game.json"&&!changed.ContainsKey(e.FullName))){using var a=entry.Open();using var b=result.GetEntry(entry.FullName)!.Open();if(!SHA256.HashData(a).SequenceEqual(SHA256.HashData(b)))throw new InvalidDataException("Unrelated Goku ship package entry differs.");retained++;}
        var identity=check.Identity;check.Dispose();result.Dispose();File.Move(destination+".partial",destination);
        File.WriteAllText(destination+".upgrade.json",JsonSerializer.Serialize(new{Passed=true,ParentIdentity=parent.Identity,ContentIdentity=identity,RetainedEntries=retained,ReplacedImages=0,AddedImages=43,OutputSha256=Hash(File.ReadAllBytes(destination))}));
    }
    private static string Hash(byte[] a)=>Convert.ToHexString(SHA256.HashData(a));
}
