using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;

// Offline native-graphics upgrade. Old letter frames and all preceding media
// are retained byte-for-byte; only one lazily decoded sprite/affine asset is new.
public static class PcGameOverEntranceArtworkConverter
{
    public static object Upgrade(string rom,string previous,string destination)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial"))throw new IOException("Choose a fresh GameOver entrance destination.");
        using var parent=new PcContent(previous,validateImagePixels:false,deferAnimations:true);
        var prior=parent.Data.GameOver??throw new InvalidDataException("Original terminal GameOver assets are required.");
        if(prior.Prelude is not null)throw new InvalidDataException("Native GameOver entrance already exists.");
        var decoded=PcGameOverPreludeDecoder.Decode(rom);
        PcGameOverSprite Sprite(PcGameOverPreludeDecoder.Sprite s)=>new(s.Pieces.Select(p=>new PcGameOverPiece(p.X,p.Y,p.Size,p.Rgba)).ToArray());
        var source=new OriginalEffectData(File.ReadAllBytes(rom));var portraits=new PcGameOverPortraitArtwork[6];var letters=new byte[6][];
        for(var selector=0;selector<6;selector++)
        {
            var layers=PcGameOverLayerDecoder.Decode(rom,selector);var memory=new EffectVmMemory(new byte[0x20000]);
            new PcOpeningMapReference(source,memory).LoadMap(layers.Map);memory.WriteWord(0x200,0);
            portraits[selector]=new(memory.Bytes.Slice(0x10000,65536).ToArray(),memory.Bytes.Slice(0x200,512).ToArray(),layers.Portrait);
            // Each map/portrait retains its own Mode7 VRAM residency; equal
            // settled lettering does not imply identical underlying bytes.
            letters[selector]=layers.LetterTexture;
            for(var frame=0;frame<44;frame++)
                if(!parent.GameOverPixels(selector,frame).SequenceEqual(layers.Letters[frame]))
                    throw new InvalidDataException("Existing qualified GameOver terminal pixels changed.");
        }
        var artwork=new PcGameOverEntranceArtwork(decoded.Actors.Select(a=>new PcGameOverActorArtwork(a.Identity,Sprite(a.Pose2),Sprite(a.Pose9))).ToArray(),
            decoded.EarlyParticles.Select(Sprite).ToArray(),decoded.RadialParticles.Select(Sprite).ToArray(),decoded.Sine,portraits,letters);
        artwork.Validate();var bytes=JsonSerializer.SerializeToUtf8Bytes(artwork);const string added="gameover/entrance/v1/artwork.json";
        var manifest=new PcGameOverPreludeReference(added,Hash(bytes),bytes.Length);
        using var zip=ZipFile.OpenRead(previous);using var document=zip.GetEntry("game.json")!.Open();var root=JsonNode.Parse(document)!.AsObject();
        var payloads=zip.Entries.Where(e=>e.FullName!="game.json").ToDictionary(e=>e.FullName,e=>{using var input=e.Open();return Hash(input);});
        if(payloads.ContainsKey(added))throw new InvalidDataException("Undeclared native GameOver entrance payload already exists.");
        root["GameOver"]=JsonSerializer.SerializeToNode(prior with{Prelude=manifest,PreludeQualified=true});
        foreach(var list in new[]{root["PreviousContentIdentities"]!.AsArray(),root["Opening"]!["CompatibleParentIdentities"]!.AsArray()})
            if(!list.Any(v=>v!.GetValue<string>()==parent.Identity))list.Add(parent.Identity);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);File.Copy(previous,destination+".partial");
        using(var update=ZipFile.Open(destination+".partial",ZipArchiveMode.Update))
        {
            update.GetEntry("game.json")!.Delete();using(var stream=update.CreateEntry("game.json",CompressionLevel.Fastest).Open())JsonSerializer.Serialize(stream,root);
            using var asset=update.CreateEntry(added,CompressionLevel.Fastest).Open();asset.Write(bytes);
        }
        using(var check=ZipFile.OpenRead(destination+".partial"))foreach(var pair in payloads)
        {using var stream=check.GetEntry(pair.Key)!.Open();if(Hash(stream)!=pair.Value)throw new InvalidDataException("Retained GameOver parent payload changed.");}
        using(var check=new PcContent(destination+".partial",validateImagePixels:false,deferAnimations:true))
        {var fresh=check.GameOverEntranceArtwork();if(JsonSerializer.SerializeToUtf8Bytes(fresh).AsSpan().SequenceEqual(bytes)==false)throw new InvalidDataException("Native GameOver entrance asset failed exact round-trip.");}
        File.Move(destination+".partial",destination);
        var report=new{Passed=true,ParentIdentity=parent.Identity,PreservedPayloads=payloads.Count,AllOldPayloadHashesPreserved=true,
            PreservedLetterFrames=264,NewAssets=1,AssetBytes=bytes.Length,AssetSha256=manifest.Sha256,ActorSelectors=6,EarlyLayouts=16,RadialLayouts=12,
            SourcePreludeFrames=641,RuntimeRequiresRom=false,OriginalCpuExecuted=false,RuntimeOwnerQualifiedByProducer=false};
        File.WriteAllText(destination+".gameover-entrance.json",JsonSerializer.Serialize(report,new JsonSerializerOptions{WriteIndented=true}));return report;
    }
    private static string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes));
    private static string Hash(Stream stream)=>Convert.ToHexString(SHA256.HashData(stream));
}
