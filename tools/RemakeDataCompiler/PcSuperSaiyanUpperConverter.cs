using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;

public static class PcSuperSaiyanUpperConverter
{
    public static void Upgrade(string rom,string previous,string destination,string report)
    {
        if(File.Exists(destination)||File.Exists(report))throw new IOException("Preserve prior Super Saiyan upper artwork.");
        var raw=File.ReadAllBytes(rom);var sourceHash=Convert.ToHexString(SHA256.HashData(raw));
        if(sourceHash!="F5226E5174E8EEE85FF4700A99BE8E35759F41419C97295C73DD33B3CD16010C")throw new InvalidDataException("Use supported English V1.02 source.");
        using var parent=new PcContent(previous,validateImagePixels:false,deferAnimations:true);var skills=parent.Data.BattleArtwork!.Skills!;var inherited=skills.FixedSceneUpper!;
        if(inherited.SuperSaiyan)throw new InvalidDataException("Upper scene already qualified.");
        var bindings=new Dictionary<int,string?[]>(inherited.Clips);var layers=new Dictionary<string,PcFixedSceneUpperLayer>(inherited.Layers);var cache=new Dictionary<string,string?>();var contexts=0;var frames=0;
        foreach(var group in parent.Data.SuperSaiyan!.Tracks.GroupBy(x=>x.Clip))
        {
            var track=group.First();var src=new OriginalEffectData(raw);var graphics=new OriginalBattleGraphics(raw);var upper=new List<string?>();
            string Texture(byte[] pixels,int size,byte[]? depth)
            {using var h=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);h.AppendData(pixels);if(depth is not null)h.AppendData(depth);return "battle/super-saiyan/"+Convert.ToHexString(h.GetHashAndReset());}
            var built=PcRaditzSceneReference.BuildSuperSaiyan(src,graphics,track.Player,56,false,1,Texture,(frame,m,v,drawing)=>
            {
                var sourceKey=drawing.UpperKey(m,v);
                if(!cache.TryGetValue(sourceKey,out var key))
                {
                    var (pixels,depth)=drawing.UpperOverlay(m,v);
                    if(!pixels.SequenceEqual(drawing.UpperBackground(m,v)))throw new InvalidDataException("Upper independent source raster differs.");
                    if(depth.Any(x=>x!=0)){var layer=new PcFixedSceneUpperLayer(pixels,depth);key=layer.Identity();layers.TryAdd(key,layer);}else key=null;
                    cache.Add(sourceKey,key);
                }
                upper.Add(key);
            },(byte)track.KnockoutMask).Clip;
            var old=skills.Clips[track.Clip];
            if(!built.Motion.Frames.SequenceEqual(old.Motion.Frames)||!built.Motion.Cues.SequenceEqual(old.Motion.Cues)||
                JsonSerializer.Serialize(built.Effects)!=JsonSerializer.Serialize(old.Effects)||JsonSerializer.Serialize(built.Visuals)!=JsonSerializer.Serialize(old.Visuals))
                throw new InvalidDataException("Existing transformation arena records changed at clip"+track.Clip);
            if(upper.Count!=old.Motion.Frames.Length)throw new InvalidDataException("Upper frame count differs.");
            bindings.Add(track.Clip,upper.ToArray());contexts++;frames+=upper.Count;Console.WriteLine("Resolved upper clip"+track.Clip+" ("+contexts+")");
        }
        JsonObject doc;using(var z=ZipFile.OpenRead(previous))using(var stream=z.GetEntry("game.json")!.Open())doc=JsonNode.Parse(stream)!.AsObject();
        doc["BattleArtwork"]!["Skills"]!["FixedSceneUpper"]=JsonSerializer.SerializeToNode(new PcFixedSceneUpperData{SuperSaiyan=true,AdditionalScenes=inherited.AdditionalScenes,Clips=bindings,Layers=layers});
        foreach(var list in new[]{doc["PreviousContentIdentities"]!.AsArray(),doc["Opening"]!["CompatibleParentIdentities"]!.AsArray()})if(!list.Any(v=>v!.GetValue<string>()==parent.Identity))list.Add(parent.Identity);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);File.Copy(previous,destination);
        using(var z=ZipFile.Open(destination,ZipArchiveMode.Update)){z.GetEntry("game.json")!.Delete();using var output=z.CreateEntry("game.json",CompressionLevel.Fastest).Open();JsonSerializer.Serialize(output,doc);}
        using var check=new PcContent(destination,validateImagePixels:false,deferAnimations:true);
        File.WriteAllText(report,JsonSerializer.Serialize(new{Passed=true,SourceSha256=sourceHash,Contexts=contexts,SourceFrames=frames,NewUpperLayers=layers.Count-inherited.Layers.Count,SourceBackgroundStates=cache.Count,LowerAnimationAndEffectsExact=true,ExistingArchivePayloadHashVerificationRequired=true,RuntimeRomRequired=false,OriginalCpuExecuted=false},new JsonSerializerOptions{WriteIndented=true}));
    }
}
