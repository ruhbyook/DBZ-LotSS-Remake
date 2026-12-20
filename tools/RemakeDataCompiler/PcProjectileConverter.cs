using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;

// Offline projection of all ordinary returning-projectile owners. The PC
// executable receives resolved native motion, effects, textures and cue clocks.
public static class PcProjectileConverter
{
    public static void Upgrade(string reference,string previous,string destination)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial"))throw new IOException("Choose a fresh projectile output.");
        using var parent=new PcContent(previous);var d=parent.Data;var art=d.BattleArtwork!;var bank=art.Skills!;
        if(d.Format!="lotss-pc-content-58")throw new InvalidDataException("Expected qualified format58 before projectile expansion.");
        var rom=File.ReadAllBytes(reference);var source=new OriginalEffectData(rom);var graphics=new OriginalBattleGraphics(rom);
        var clips=bank.Clips.ToList();var tracks=bank.Tracks.ToList();var oldClips=clips.Count;var oldImages=d.Images.Count;
        var knownImages=d.Images.Select(i=>i.Id).ToHashSet(StringComparer.Ordinal);var added=new Dictionary<string,byte[]>();var keys=new Dictionary<string,int>();
        var proofs=new Dictionary<int,Dictionary<int,string>>();var contexts=new List<object>();var sharedLayers=new Dictionary<string,string?>();
        if(bank.Tracks.Any(t=>t.Scene==8))
        {
            var parentProof=JsonDocument.Parse(File.ReadAllText(previous+".projectiles.json")).RootElement;
            proofs=parentProof.GetProperty("SourceFrameSamples").EnumerateObject().ToDictionary(p=>int.Parse(p.Name),p=>p.Value.EnumerateObject().ToDictionary(f=>int.Parse(f.Name),f=>f.Value.GetString()!));
            contexts=parentProof.GetProperty("Contexts").EnumerateArray().Select(c=>(object)c.Clone()).ToList();
        }
        var retainedContexts=bank.Tracks.Where(t=>t.Scene==8).Select(t=>(t.Actor,t.Action,t.Enemy,t.Air,t.Flags,t.Result,t.Context)).ToHashSet();
        string Texture(byte[] pixels,int size,byte[]? depth)
        {
            using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);hash.AppendData(pixels);if(depth is not null)hash.AppendData(depth);var id="battle/projectiles/"+Convert.ToHexString(hash.GetHashAndReset());
            if(knownImages.Add(id)&&added.TryAdd(id,pixels))d.Images.Add(new(id,"images/"+id+".rgba",size,depth is null?size:128,0,0,Convert.ToHexString(SHA256.HashData(pixels)),depth));
            return id;
        }
        var owners=new Dictionary<(int Actor,int Action),HashSet<int>>();
        foreach(var actor in d.Actors.Where(a=>(art.LargeActors[a.Id]&128)==0))foreach(var slot in actor.Skills.Where(s=>s.Selector!=255))for(byte attack=0;attack<9;attack++)
        {
            var action=d.ResolveAction(actor.Id,slot.Slot,attack);if(action.ActionId is not(23 or 24 or 50))continue;
            var key=(actor.Id,(int)action.ActionId);if(!owners.TryGetValue(key,out var counts))owners.Add(key,counts=[]);counts.Add(action.ActionId!=50&&action.Metadata==255?2:1);
        }
        var representatives=Enumerable.Range(0,105).Where(id=>(art.LargeActors[id]&128)==0).GroupBy(id=>PcContinuationVisualContext.Family(art,id)).ToDictionary(g=>g.Key,g=>g.First());
        if(representatives.Count!=8)throw new InvalidDataException("Missing marker-family representative.");
        var count=contexts.Count;var watch=System.Diagnostics.Stopwatch.StartNew();
        foreach(var owner in owners.OrderBy(o=>o.Key.Actor).ThenBy(o=>o.Key.Action))
        foreach(var markerFamily in Enumerable.Range(0,8))foreach(var favorite in new[]{0,6})
        foreach(var flags in art.MapFlags.Distinct().Order())foreach(var air in new[]{false,true})foreach(var enemy in new[]{false,true})
        foreach(var hitCount in owner.Value.Order())foreach(var origin in owner.Key.Action==50?new[]{0,2,3,4}:new[]{0})
        foreach(var result in owner.Key.Action==50?origin==0?new[]{1,2,3,4}:new[]{origin}:new[]{2,3,4})
        {
            var recipient=representatives[markerFamily];var player=enemy?recipient:owner.Key.Actor;var opponent=enemy?owner.Key.Actor:recipient;
            var context=PcProjectileVisualContext.Create(art,recipient,favorite,origin,hitCount);
            if(retainedContexts.Contains((owner.Key.Actor,owner.Key.Action,enemy,air,(int)flags,result,context)))continue;
            var clip=PcProjectileAnimationReference.Resolve(source,graphics,player,opponent,enemy,air,flags,result,owner.Key.Action,hitCount,origin,favorite,Texture,sharedLayers:sharedLayers);
            var key=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(clip)));
            if(!keys.TryGetValue(key,out var index))
            {
                var frames=new Dictionary<int,string>();
                var referenceClip=PcProjectileAnimationReference.Resolve(source,graphics,player,opponent,enemy,air,flags,result,owner.Key.Action,hitCount,origin,favorite,Texture,
                    (frame,pixels)=>frames.Add(frame,Convert.ToHexString(SHA256.HashData(pixels))),sharedLayers,frame=>frame==0||frame==clip.Motion.Frames.Length/2||frame==clip.Motion.Frames.Length-1);
                if(JsonSerializer.Serialize(referenceClip)!=JsonSerializer.Serialize(clip))throw new InvalidDataException("Reference observation changed projectile records.");
                index=clips.Count;clips.Add(clip);keys.Add(key,index);proofs.Add(index,frames);
            }
            tracks.Add(new(owner.Key.Actor,owner.Key.Action,enemy,air,flags,result,index){Scene=8,Context=context});
            contexts.Add(new{Actor=owner.Key.Actor,Action=owner.Key.Action,Flags=flags,Air=air,Enemy=enemy,Result=result,Origin=origin,Count=hitCount,Context=context,MarkerFamily=markerFamily,Favorite=favorite,Player=player,Opponent=opponent,Clip=index});count++;
            if(count%28==0)Console.WriteLine($"Projectile contexts:{count}; clips:{keys.Count}; images:{added.Count}; elapsed:{watch.Elapsed.TotalSeconds:F0}s.");
        }
        bank.Clips=clips.ToArray();bank.Tracks=tracks.ToArray();d.PreviousContentIdentities=d.PreviousContentIdentities.Append(parent.Identity).Distinct().ToArray();
        var native=PcSkillBankCodec.Write(bank.Clips,d.Images);byte[] oldNative;
        using(var zip=ZipFile.OpenRead(previous)){using var input=zip.GetEntry(PcSkillBankCodec.Entry)!.Open();using var memory=new MemoryStream();input.CopyTo(memory);oldNative=memory.ToArray();}
        if(!oldNative.AsSpan(18).SequenceEqual(native.AsSpan(18,oldNative.Length-18)))throw new InvalidDataException("Prior resolved animation bytes changed.");
        bank.BinaryBank=new(PcSkillBankCodec.Entry,Convert.ToHexString(SHA256.HashData(native)),clips.Count,clips.Select(c=>new PcSkillAudioClock(c.Motion.Frames.Length,c.Motion.Cues)).ToArray());
        var masks=PcImageMaskCodec.Write(d.Images);d.ImageMasks=new(PcImageMaskCodec.Entry,Convert.ToHexString(SHA256.HashData(masks)),d.Images.Count);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        using(var zip=ZipFile.Open(destination+".partial",ZipArchiveMode.Create))
        {
            foreach(var image in d.Images){using var bytes=zip.CreateEntry(image.Entry,CompressionLevel.Fastest).Open();bytes.Write(added.TryGetValue(image.Id,out var pixels)?pixels:parent.Pixels(image.Id));}
            using(var bytes=zip.CreateEntry(PcSkillBankCodec.Entry,CompressionLevel.Fastest).Open())bytes.Write(native);
            using(var bytes=zip.CreateEntry(PcImageMaskCodec.Entry,CompressionLevel.Fastest).Open())bytes.Write(masks);
            var retained=bank.Clips;var images=d.Images;bank.Clips=[];d.Images=images.Select(i=>i with{Priority=null,Columns=null}).ToList();
            try{using var output=zip.CreateEntry("game.json",CompressionLevel.Fastest).Open();JsonSerializer.Serialize(output,d);}finally{bank.Clips=retained;d.Images=images;}
        }
        File.Move(destination+".partial",destination);
        File.WriteAllText(destination+".projectiles.json",JsonSerializer.Serialize(new{Passed=true,ReferenceSha256=Convert.ToHexString(SHA256.HashData(rom)),SourceContexts=count,UniqueClips=proofs.Count,NewClips=keys.Count,MarkerFamilies=8,OldClips=oldClips,OldImages=oldImages,NewImages=d.Images.Count-oldImages,OldAnimationBytesPreserved=true,Contexts=contexts,SourceFrameSamples=proofs,OriginalCpuExecuted=false,RuntimeConnected=false,FullCampaignComplete=false},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine($"Projectile conversion complete:{count} contexts/{keys.Count} clips; old{oldClips} clips/{oldImages} images retained.");
    }
}
