using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;

// Correct only the display captions: retain the finite film, input gates,
// saved private graphics, existing assets and animation indices exactly.
public static class PcSuperSaiyanDialogueConverter
{
    public static void Upgrade(string rom,string previous,string destination,string report)
    {
        if(File.Exists(destination)||File.Exists(report))throw new IOException("Preserve previous caption candidates.");
        var raw=File.ReadAllBytes(rom);
        if(Convert.ToHexString(SHA256.HashData(raw))!="F5226E5174E8EEE85FF4700A99BE8E35759F41419C97295C73DD33B3CD16010C")throw new InvalidDataException("Use supported English V1.02 source.");
        using var parent=new PcContent(previous,validateImagePixels:false,deferAnimations:true);
        if(parent.Data.SuperSaiyan is not{} scene||scene.CaptionOverrides is not null)throw new InvalidDataException("Expected previous finite transformation captions.");
        var all=new Dictionary<string,PcSuperSaiyanCaptionImage>();var groups=scene.Tracks.GroupBy(t=>string.Join('|',t.Captions));var contexts=0;var frames=0;var rasters=0;var changed=0;
        foreach(var group in groups)
        {
            var track=group.First();var data=new OriginalEffectData(raw);var graphics=new OriginalBattleGraphics(raw);var caption=new PcSuperSaiyanCaptionReference(data);var observed=0;var gates=new List<PcSuperSaiyanGate>();
            string Texture(byte[] pixels,int size,byte[]? depth)
            {using var h=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);h.AppendData(pixels);if(depth is not null)h.AppendData(depth);return "battle/super-saiyan/"+Convert.ToHexString(h.GetHashAndReset());}
            var built=PcRaditzSceneReference.BuildSuperSaiyan(data,graphics,track.Player,56,false,1,Texture,(frame,m,v,drawing)=>
            {
                observed++;
                if(track.Captions[frame] is not{} id)return;
                var pixels=caption.Resolve(m);var image=new PcSuperSaiyanCaptionImage(Convert.ToHexString(SHA256.HashData(pixels)),pixels);
                if(all.TryGetValue(id,out var prior)&&!prior.Pixels.SequenceEqual(pixels))throw new InvalidDataException("A shared old caption needs conflicting repairs.");
                all[id]=image;if(!pixels.SequenceEqual(parent.Pixels(id)))changed++;
            },(byte)track.KnockoutMask,(frame,message)=>gates.Add(new(frame,message)),battleCaptionWindow:true).Clip;
            var old=parent.Data.BattleArtwork!.Skills!.Clips[track.Clip];
            if(!built.Motion.Frames.SequenceEqual(old.Motion.Frames)||!built.Motion.Cues.SequenceEqual(old.Motion.Cues)||
                JsonSerializer.Serialize(built.Effects)!=JsonSerializer.Serialize(old.Effects)||JsonSerializer.Serialize(built.Visuals)!=JsonSerializer.Serialize(old.Visuals)||!gates.SequenceEqual(track.Gates)||observed!=track.Captions.Length)
                throw new InvalidDataException("Transformation arena, audio or caption gates changed.");
            frames+=observed;rasters+=caption.ExactRasterComparisons;contexts++;Console.WriteLine("Caption context "+contexts+": "+track.Player+"/"+track.KnockoutMask);
        }
        var replacements=all.Where(pair=>!pair.Value.Pixels.SequenceEqual(parent.Pixels(pair.Key))).ToDictionary();
        if(replacements.Count==0)throw new InvalidDataException("Caption repair did not change anything.");
        JsonObject doc;using(var z=ZipFile.OpenRead(previous))using(var stream=z.GetEntry("game.json")!.Open())doc=JsonNode.Parse(stream)!.AsObject();
        doc["SuperSaiyan"]!["CaptionOverrides"]=JsonSerializer.SerializeToNode(replacements);
        foreach(var list in new[]{doc["PreviousContentIdentities"]!.AsArray(),doc["Opening"]!["CompatibleParentIdentities"]!.AsArray()})if(!list.Any(v=>v!.GetValue<string>()==parent.Identity))list.Add(parent.Identity);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);File.Copy(previous,destination);
        using(var z=ZipFile.Open(destination,ZipArchiveMode.Update)){z.GetEntry("game.json")!.Delete();using var output=z.CreateEntry("game.json",CompressionLevel.Fastest).Open();JsonSerializer.Serialize(output,doc);}
        using var check=new PcContent(destination,validateImagePixels:false,deferAnimations:true);
        var result=new{Passed=true,CaptionContexts=contexts,SourceFrames=frames,IndependentCaptionRasters=rasters,ChangedSourceFrames=changed,OldCaptionImages=all.Count,ReplacedCaptionImages=replacements.Count,ArenaAudioAndGatesExact=true,OnlyGameJsonChanged=true,OriginalCpuExecuted=false,RuntimeRomRequired=false};
        File.WriteAllText(report,JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true}));
    }
}
