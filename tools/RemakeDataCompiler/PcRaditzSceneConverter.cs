using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;

public static class PcRaditzSceneConverter
{
    public static void Upgrade(string rom,string previous,string destination)=>Upgrade(rom,previous,destination,false);
    public static void UpgradeSupport(string rom,string previous,string destination)=>Upgrade(rom,previous,destination,true);
    public static void UpgradeYajirobe(string rom,string previous,string destination)=>Upgrade(rom,previous,destination,false,true);
    private static void Upgrade(string rom,string previous,string destination,bool support,bool yajirobe=false)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial"))throw new IOException("Choose a fresh Raditz scene output.");
        using var parent=new PcContent(previous);var d=parent.Data;var art=d.BattleArtwork!;
        if(d.Format!="lotss-pc-content-55"||art.Skills is not{} bank)throw new InvalidDataException("Native skill/mask parent required.");
        if(bank.Tracks.Any(t=>yajirobe?t.Scene==4:support?t.Scene==3:t.Scene!=0))throw new InvalidDataException("Raditz scenes already present.");
        var bytes=File.ReadAllBytes(rom);var source=new OriginalEffectData(bytes);var graphics=new OriginalBattleGraphics(bytes);
        var added=new Dictionary<string,byte[]>();var textures=d.Images.Where(i=>i.Id.StartsWith("battle/skills/",StringComparison.Ordinal)).ToDictionary(i=>i.Id[14..],i=>i.Id);
        string Texture(byte[] pixels,int size,byte[]? depth)
        {
            using var h=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);h.AppendData(pixels);if(depth is not null)h.AppendData(depth);var key=Convert.ToHexString(h.GetHashAndReset());
            if(textures.TryGetValue(key,out var id))return id;id="battle/skills/"+key;var entry="images/"+id+".rgba";
            textures.Add(key,id);added.Add(entry,pixels);d.Images.Add(new(id,entry,size,depth is null?size:128,0,0,Convert.ToHexString(SHA256.HashData(pixels)),depth));return id;
        }
        var tracks=bank.Tracks.ToList();var clips=bank.Clips.ToList();var earlierTracks=tracks.Count;var earlierClips=clips.Count;var earlierImages=d.Images.Count;var rows=new List<object>();
        var keys=clips.Select((c,i)=>(Key:Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(c))),Index:i)).ToDictionary(p=>p.Key,p=>p.Index);
        var targets=Enumerable.Range(0,105).Where(id=>graphics.HasIdentity(id)&&graphics.PoseCount(id)>5).ToArray();
        foreach(var scene in yajirobe?new[]{4}:support?new[]{3}:new[]{1,2})foreach(var air in new[]{false,true})foreach(var flags in art.MapFlags.Distinct().Order())foreach(var favorite in scene!=2?new[]{0}:new[]{0,6})
        foreach(var target in scene==4?targets:new[]{2})foreach(var stage in scene==4&&target==2?new[]{0,2}:new[]{0})foreach(var result in scene==4?Enumerable.Range(0,5):new[]{4})
        {
            var actor=scene==4?83:scene==3?9:scene==1?0:1;var action=scene==4?0:scene==3?61:scene==1?60:9;var context=scene==4?stage:scene!=2?0:PcSkillAnimationData.ContextFor(art,2,favorite);
            var (clip,proof)=scene is 3 or 4?PcRaditzSceneReference.BuildSupport(source,graphics,actor,target,air,flags,result,stage,Texture):PcRaditzSceneReference.Build(source,graphics,action,air,flags,favorite,result,Texture);
            var key=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(clip)));
            if(!keys.TryGetValue(key,out var index)){index=clips.Count;clips.Add(clip);keys.Add(key,index);}
            tracks.Add(new(actor,action,false,air,flags,result,index){Scene=scene,Context=context,Target=scene==4?target:null});rows.Add(new{Scene=scene,Actor=actor,Action=action,Target=target,Result=result,Air=air,Flags=flags,Favorite=favorite,Context=context,Clip=index,Proof=proof});
            if(rows.Count%100==0)Console.WriteLine($"Resolved {rows.Count} support owners; {clips.Count-earlierClips} new clips.");
        }
        bank.Tracks=tracks.ToArray();bank.Clips=clips.ToArray();d.PreviousContentIdentities=d.PreviousContentIdentities.Append(parent.Identity).Distinct().ToArray();
        var native=PcSkillBankCodec.Write(bank.Clips,d.Images);bank.BinaryBank=new(PcSkillBankCodec.Entry,Convert.ToHexString(SHA256.HashData(native)),bank.Clips.Length,bank.Clips.Select(c=>new PcSkillAudioClock(c.Motion.Frames.Length,c.Motion.Cues)).ToArray());
        var masks=PcImageMaskCodec.Write(d.Images);d.ImageMasks=new(PcImageMaskCodec.Entry,Convert.ToHexString(SHA256.HashData(masks)),d.Images.Count);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        using(var zip=ZipFile.Open(destination+".partial",ZipArchiveMode.Create))
        {
            foreach(var image in d.Images){using var output=zip.CreateEntry(image.Entry,CompressionLevel.Fastest).Open();output.Write(added.TryGetValue(image.Entry,out var pixels)?pixels:parent.Pixels(image.Id));}
            using(var output=zip.CreateEntry(PcSkillBankCodec.Entry,CompressionLevel.Fastest).Open())output.Write(native);
            using(var output=zip.CreateEntry(PcImageMaskCodec.Entry,CompressionLevel.Fastest).Open())output.Write(masks);
            var stored=bank.Clips;var images=d.Images;bank.Clips=[];d.Images=images.Select(i=>i with {Priority=null,Columns=null}).ToList();
            try{using var output=zip.CreateEntry("game.json",CompressionLevel.Fastest).Open();JsonSerializer.Serialize(output,d);}
            finally{bank.Clips=stored;d.Images=images;}
        }
        File.Move(destination+".partial",destination);
        File.WriteAllText(destination+(yajirobe?".yajirobe.json":support?".support.json":".raditz.json"),JsonSerializer.Serialize(new{Passed=true,EarlierTracks=earlierTracks,EarlierClips=earlierClips,EarlierImages=earlierImages,Tracks=tracks.Count,Clips=clips.Count,Images=d.Images.Count,AddedImages=added.Count,Scenes=rows,OriginalCpuExecuted=false,RuntimeQualified=false,CampaignComplete=false},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine($"Converted fixed Raditz scenes: {rows.Count} owners, {clips.Count-earlierClips} clips, {added.Count} new textures. Runtime qualification remains separate.");
    }
}
