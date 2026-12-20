using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;

// Offline projection of all ordinary initial-projectile owners. The PC
// executable receives resolved native motion, effects, textures and cue clocks.
public static class PcProjectileEntryConverter
{
    public static void Upgrade(string reference,string previous,string destination,int maximumNewContexts=0,int workers=4)
    {
        if(workers is <1 or >16)throw new ArgumentOutOfRangeException(nameof(workers));
        if(File.Exists(destination)||File.Exists(destination+".partial"))throw new IOException("Choose a fresh initial-projectile output.");
        using var parent=new PcContent(previous);var d=parent.Data;var art=d.BattleArtwork!;var bank=art.Skills!;
        if(d.Format!="lotss-pc-content-58")throw new InvalidDataException("Expected qualified format58 before projectile expansion.");
        var rom=File.ReadAllBytes(reference);var source=new OriginalEffectData(rom);var graphics=new OriginalBattleGraphics(rom);
        var clips=bank.Clips.ToList();var tracks=bank.Tracks.ToList();var oldClips=clips.Count;var oldImages=d.Images.Count;
        var knownImages=d.Images.Select(i=>i.Id).ToHashSet(StringComparer.Ordinal);var added=new Dictionary<string,byte[]>();var keys=new Dictionary<string,int>();
        var proofs=new Dictionary<int,Dictionary<int,string>>();var contexts=new List<object>();var sharedLayers=new Dictionary<string,string?>();
        if(bank.Tracks.Any(t=>t.Scene==9))
        {
            var parentProof=JsonDocument.Parse(File.ReadAllText(previous+".entries.json")).RootElement;
            proofs=parentProof.GetProperty("SourceFrameSamples").EnumerateObject().ToDictionary(p=>int.Parse(p.Name),p=>p.Value.EnumerateObject().ToDictionary(f=>int.Parse(f.Name),f=>f.Value.GetString()!));
            contexts=parentProof.GetProperty("Contexts").EnumerateArray().Select(c=>(object)c.Clone()).ToList();
        }
        var journal=new PcProjectileEntryJournal(destination,parent.Identity,Convert.ToHexString(SHA256.HashData(rom)));
        journal.Recover(d,clips,tracks,contexts,proofs,keys,knownImages,added);
        var retainedContexts=tracks.Where(t=>t.Scene==9).Select(t=>(t.Actor,t.Action,t.Enemy,t.Air,t.Flags,t.Result,t.Context)).ToHashSet();
        var recoveredContexts=contexts.Count;
        string Texture(byte[] pixels,int size,byte[]? depth)
        {
            using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);hash.AppendData(pixels);if(depth is not null)hash.AppendData(depth);var id="battle/projectiles/"+Convert.ToHexString(hash.GetHashAndReset());
            if(knownImages.Add(id)&&added.TryAdd(id,pixels))
            {var image=new PcImage(id,"images/"+id+".rgba",size,depth is null?size:128,0,0,Convert.ToHexString(SHA256.HashData(pixels)),depth);d.Images.Add(image);journal.AddTexture(image,pixels);}
            return id;
        }
        var owners=new HashSet<(int Actor,int Action)>();
        foreach(var actor in d.Actors.Where(a=>(art.LargeActors[a.Id]&128)==0))foreach(var slot in actor.Skills.Where(s=>s.Selector!=255))for(byte attack=0;attack<9;attack++)
        {var action=d.ResolveAction(actor.Id,slot.Slot,attack);if(action.ActionId is 23 or 24 or 50)owners.Add((actor.Id,action.ActionId));}
        var representatives=Enumerable.Range(0,105).Where(id=>(art.LargeActors[id]&128)==0).GroupBy(id=>PcProjectileEntryContext.Profile(art,id)).ToDictionary(g=>g.Key,g=>g.First());
        if(representatives.Count!=12)throw new InvalidDataException("Missing marker-family representative.");
        IEnumerable<PcProjectileEntryProjection.Request> Requests()
        {
            foreach(var owner in owners.OrderBy(o=>o.Actor).ThenBy(o=>o.Action))
            foreach(var profile in representatives.Keys.Order())foreach(var favorite in new[]{0,6})
            foreach(var flags in art.MapFlags.Distinct().Order())foreach(var air in new[]{false,true})foreach(var enemy in new[]{false,true})
            foreach(var result in Enumerable.Range(0,5))foreach(var rank in result==0?new[]{0,1,2,3}:new[]{result-1})foreach(var hitCount in result==0?new[]{0}:new[]{1,2,3,4})
            {
                var recipient=representatives[profile];var player=enemy?recipient:owner.Actor;var opponent=enemy?owner.Actor:recipient;
                var context=PcProjectileEntryContext.Create(art,recipient,favorite,hitCount,rank);
                if(!retainedContexts.Contains((owner.Actor,owner.Action,enemy,air,(int)flags,result,context)))
                    yield return new(owner.Actor,owner.Action,enemy,air,flags,result,rank,hitCount,favorite,player,opponent,context);
            }
        }
        var count=contexts.Count;var watch=System.Diagnostics.Stopwatch.StartNew();
        using var projector=new PcProjectileEntryProjection(source,graphics);
        Console.WriteLine($"Initial-projectile conversion uses {workers} bounded workers in one process; ordered recoverable commits.");
        var requests=Requests();if(maximumNewContexts>0)requests=requests.Take(maximumNewContexts);
        foreach(var batch in requests.Chunk(workers*4))
        {
            var projected=projector.Resolve(batch,workers);
            // Import all newly produced pixels before sealing the ordered rows.
            // A cached layer may have been first projected by another worker.
            foreach(var pixels in projector.Pixels.Where(p=>!knownImages.Contains(p.Id)).OrderBy(p=>p.Id,StringComparer.Ordinal))
                if(Texture(pixels.Rgba,pixels.Size,pixels.Depth)!=pixels.Id)throw new InvalidDataException("Parallel projectile texture key differs.");
            foreach(var item in projected)
            {
                var q=item.Request;var clip=item.Clip;var key=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(clip)));
                int? newIndex=null;PcSkillClip? newClip=null;Dictionary<int,string>? newSamples=null;
                if(!keys.TryGetValue(key,out var index))
                {
                    var frames=new Dictionary<int,string>();
                    var referenceClip=PcProjectileAnimationReference.Resolve(source,graphics,q.Player,q.Opponent,q.Enemy,q.Air,q.Flags,q.Result,q.Action,q.Count,0,q.Favorite,Texture,
                        (frame,pixels)=>frames.Add(frame,Convert.ToHexString(SHA256.HashData(pixels))),sharedLayers,frame=>frame==0||frame==clip.Motion.Frames.Length/2||frame==clip.Motion.Frames.Length-1,firstShot:true,firstRank:q.Rank);
                    if(JsonSerializer.Serialize(referenceClip)!=JsonSerializer.Serialize(clip))throw new InvalidDataException("Parallel/reference observation changed projectile records.");
                    index=clips.Count;clips.Add(clip);keys.Add(key,index);proofs.Add(index,frames);newIndex=index;newClip=clip;newSamples=frames;
                }
                var track=new PcSkillTrack(q.Actor,q.Action,q.Enemy,q.Air,q.Flags,q.Result,index){Scene=9,Context=q.Context};
                var row=new{q.Actor,q.Action,q.Flags,q.Air,q.Enemy,q.Result,q.Rank,q.Count,q.Context,MarkerFamily=PcProjectileEntryContext.Marker(q.Context),TargetPose=PcProjectileEntryContext.TargetPose(q.Context),q.Favorite,q.Player,q.Opponent,Clip=index};
                tracks.Add(track);contexts.Add(row);journal.Commit(track,row,newIndex,newClip,newSamples);count++;
                if(count%28==0)Console.WriteLine($"Projectile-entry contexts:{count}; clips:{keys.Count}; images:{added.Count}; elapsed:{watch.Elapsed.TotalSeconds:F0}s.");
            }
        }
        if(maximumNewContexts>0&&count-recoveredContexts>=maximumNewContexts){Console.WriteLine($"Sealed {count} recoverable contexts; full94080-context conversion remains incomplete.");return;}
        if(count!=94080)throw new InvalidDataException("Initial-projectile scope is incomplete.");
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
        File.WriteAllText(destination+".entries.json",JsonSerializer.Serialize(new{Passed=true,ReferenceSha256=Convert.ToHexString(SHA256.HashData(rom)),SourceContexts=count,UniqueClips=proofs.Count,NewClips=keys.Count,MarkerFamilies=8,TargetProfiles=12,OldClips=oldClips,OldImages=oldImages,NewImages=d.Images.Count-oldImages,OldAnimationBytesPreserved=true,Contexts=contexts,SourceFrameSamples=proofs,InitialHitCounts=new[]{0,1,2,3,4},OriginalCpuExecuted=false,RuntimeConnected=false,FullCampaignComplete=false},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine($"Projectile-entry conversion complete:{count} contexts/{keys.Count} clips; old{oldClips} clips/{oldImages} images retained.");
    }
}
