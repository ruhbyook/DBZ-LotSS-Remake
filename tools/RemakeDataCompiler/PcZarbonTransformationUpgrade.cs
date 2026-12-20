using System.Buffers.Binary;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;
public static class PcZarbonTransformationUpgrade
{
    public static void Run(string reference,string previous,string destination,string report)
    {
        if(File.Exists(destination)||File.Exists(report))throw new IOException("Preserve existing content/evidence.");
        using var parent=new PcContent(previous);using var archive=ZipFile.OpenRead(previous);var d=parent.Data;
        var source=new OriginalEffectData(File.ReadAllBytes(reference));var graphics=new OriginalBattleGraphics(File.ReadAllBytes(reference));
        var old=d.BattleArtwork!.Skills!.BinaryBank!;var images=d.Images.ToList();var imageIds=images.ToDictionary(i=>i.Id);
        var added=new Dictionary<string,byte[]>();var clips=new List<PcSkillClip>();var hashes=new Dictionary<string,int>();var tracks=d.Transformations!.Tracks.ToList();var expected=new Dictionary<int,List<string>>();var frames=0;
        string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes));
        string Texture(byte[] rgba,int size,byte[]? depth)
        {
            var key="battle/skills/"+Hash(rgba.Concat(depth??[]).ToArray());
            if(imageIds.TryGetValue(key,out var existing))
            {if(existing.Width!=size||!(added.TryGetValue(existing.Entry,out var fresh)?fresh:parent.Pixels(key)).SequenceEqual(rgba)||!(existing.Priority??[]).SequenceEqual(depth??[]))throw new InvalidDataException("Texture collision.");return key;}
            var image=new PcImage(key,"images/"+key+".rgba",size,depth is null?size:128,0,0,Hash(rgba),depth);
            images.Add(image);imageIds.Add(key,image);added.Add(image.Entry,rgba);return key;
        }
        foreach(var player in d.Transformations.Players)
        {
            var (clip,proof)=PcRaditzSceneReference.BuildTransformation(source,graphics,player,30,Texture);frames+=proof.Frames;
            var hash=Hash(JsonSerializer.SerializeToUtf8Bytes(clip));
            if(!hashes.TryGetValue(hash,out var index))
            {
                index=old.ClipCount+clips.Count;var pictures=new List<string>();
                var (again,_)=PcRaditzSceneReference.BuildTransformation(source,graphics,player,30,Texture,(f,m,v,l)=>pictures.Add(Hash(l.Reference(m,v,actors:true,fill:l.Flashed||l.TerrainMask(m)==0))));
                if(Hash(JsonSerializer.SerializeToUtf8Bytes(again))!=hash)throw new InvalidDataException("Source changed on repeat.");
                clips.Add(clip);hashes.Add(hash,index);expected.Add(index,pictures);
            }
            tracks.Add(new(30,31,player,index));
            Console.WriteLine($"Zarbon source display {player}: {proof.Frames} frames -> clip{index}.");
        }
        byte[] Entry(string name){using var s=archive.GetEntry(name)!.Open();using var b=new MemoryStream();s.CopyTo(b);return b.ToArray();}
        var previousBank=Entry(old.Entry);var suffix=PcSkillBankCodec.Write(clips.ToArray(),images);const int header=18;
        // LOTSSPCSK1 is ten bytes, followed by two little-endian int32s.
        var binary=new byte[previousBank.Length+suffix.Length-header];previousBank.CopyTo(binary,0);suffix.AsSpan(header).CopyTo(binary.AsSpan(previousBank.Length));
        BinaryPrimitives.WriteInt32LittleEndian(binary.AsSpan(10),old.ClipCount+clips.Count);BinaryPrimitives.WriteInt32LittleEndian(binary.AsSpan(14),images.Count);
        if(!binary.AsSpan(header,previousBank.Length-header).SequenceEqual(previousBank.AsSpan(header)))throw new InvalidDataException("Retained animation payload changed.");
        var descriptor=new PcSkillBankAsset(old.Entry,Hash(binary),old.ClipCount+clips.Count,old.Audio.Concat(clips.Select(c=>new PcSkillAudioClock(c.Motion.Frames.Length,c.Motion.Cues))).ToArray());
        var palettes=Entry(PcSkillPaletteBankCodec.Entry);
        BinaryPrimitives.WriteInt32LittleEndian(palettes.AsSpan(14),images.Count);
        var paletteDescriptor=d.BattleArtwork.Skills.PaletteBank! with{CatalogueCount=images.Count,Sha256=Hash(palettes)};
        var masks=PcImageMaskCodec.Write(images);var maskDescriptor=new PcImageMaskBankAsset(PcImageMaskCodec.Entry,Hash(masks),images.Count);
        using var input=archive.GetEntry("game.json")!.Open();var doc=JsonNode.Parse(input)!;
        doc["Transformations"]=JsonSerializer.SerializeToNode(new PcTransformationData{Players=d.Transformations.Players,Tracks=tracks.OrderBy(t=>t.From).ThenBy(t=>t.Player).ToArray()});
        doc["BattleArtwork"]!["Skills"]!["BinaryBank"]=JsonSerializer.SerializeToNode(descriptor);
        doc["BattleArtwork"]!["Skills"]!["PaletteBank"]=JsonSerializer.SerializeToNode(paletteDescriptor);
        doc["ImageMasks"]=JsonSerializer.SerializeToNode(maskDescriptor);
        foreach(var image in images.Skip(d.Images.Count))doc["Images"]!.AsArray().Add(JsonSerializer.SerializeToNode(image with{Priority=null,Columns=null}));
        var world=new PcWorldConverter(source);
        foreach(var message in new[]{314,257})
            if(!d.Messages.Any(m=>m.Id==65536+message))doc["Messages"]!.AsArray().Add(JsonSerializer.SerializeToNode(new PcMessageScript(65536+message,[new("text",message,world.Text(1,message))])));
        doc["PreviousContentIdentities"]=JsonSerializer.SerializeToNode(d.PreviousContentIdentities.Append(parent.Identity).Distinct().ToArray());
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        using(var output=ZipFile.Open(destination,ZipArchiveMode.Create))
        {
            foreach(var entry in archive.Entries)
            {
                using var target=output.CreateEntry(entry.FullName,CompressionLevel.Fastest).Open();
                if(entry.FullName=="game.json"){using var writer=new Utf8JsonWriter(target);doc.WriteTo(writer);}
                else if(entry.FullName==old.Entry)target.Write(binary);
                else if(entry.FullName==PcImageMaskCodec.Entry)target.Write(masks);
                else if(entry.FullName==PcSkillPaletteBankCodec.Entry)target.Write(palettes);
                else{using var stream=entry.Open();stream.CopyTo(target);}
            }
            foreach(var a in added){using var target=output.CreateEntry(a.Key,CompressionLevel.Fastest).Open();target.Write(a.Value);}
        }
        using var result=new PcContent(destination);var rasters=0;
        foreach(var (clip,pictures) in expected)for(var frame=0;frame<pictures.Count;frame++)
        {if(Hash(PcTransformationRenderer.RenderArena(result,result.Data.BattleArtwork!.Skills!.Clips[clip],frame,includeTerrain:false))!=pictures[frame])throw new InvalidDataException("Zarbon source/native raster differs.");rasters++;}
        using(var output=ZipFile.OpenRead(destination))foreach(var entry in archive.Entries.Where(e=>e.FullName is not("game.json" or "battle/skills.pcanim" or "images/masks.pcmasks" or "battle/skill-palettes.bin")))
        {using var a=entry.Open();using var b=output.GetEntry(entry.FullName)!.Open();if(!SHA256.HashData(a).SequenceEqual(SHA256.HashData(b)))throw new InvalidDataException("Existing content entry changed.");}
        File.WriteAllText(report,JsonSerializer.Serialize(new{Passed=true,SourceContexts=d.Transformations.Players.Length,SourceFrames=frames,ExactSourceRasters=rasters,AddedClips=clips.Count,AddedTextures=added.Count,RetainedAnimationPayloadExact=true,RetainedMediaEntriesExact=true,ParentIdentity=parent.Identity,ContentIdentity=result.Identity,OutputSha256=Hash(File.ReadAllBytes(destination))}));
    }
}
