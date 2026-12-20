using System.Collections.Concurrent;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;

// Offline native-media conversion. Includes the explicit demonstrated zero-rank
// wait correction, not an assertion that corrected frames ran on the original.
public static class PcGiantDiscConverter
{
    private sealed record Request(int Giant,bool Enemy,bool Air,int Flags,int Hits,int Rank,int Favorite,int Scene,int Result,int Context);
    private sealed record Pixel(string Id,byte[] Rgba,int Size,byte[]? Depth);
    public static void Upgrade(string reference,string previous,string destination,int maximumNewContexts=0,int workers=4)
    {
        const int expected=6720;
        if(workers is <1 or >16)throw new ArgumentOutOfRangeException(nameof(workers));
        if(File.Exists(destination)||File.Exists(destination+".partial"))throw new IOException("Choose a fresh giant-disc output.");
        using var parent=new PcContent(previous);var d=parent.Data;var art=d.BattleArtwork!;var bank=art.Skills!;
        if(d.Format!="lotss-pc-content-58"||bank.Tracks.Any(t=>t.Scene is 10 or 11))throw new InvalidDataException("Expected qualified format58 before giant-disc expansion.");
        var rom=File.ReadAllBytes(reference);var romHash=Convert.ToHexString(SHA256.HashData(rom));var source=new OriginalEffectData(rom);var graphics=new OriginalBattleGraphics(rom);
        var clips=bank.Clips.ToList();var tracks=bank.Tracks.ToList();var oldClips=clips.Count;var oldImages=d.Images.Count;
        var known=d.Images.Select(i=>i.Id).ToHashSet(StringComparer.Ordinal);var added=new Dictionary<string,byte[]>();var keys=new Dictionary<string,int>();
        var contexts=new List<object>();var samples=new Dictionary<int,Dictionary<int,string>>();
        var journal=new PcProjectileEntryJournal(destination,parent.Identity,romHash,"giant-disc-pc-wait-1",expected,10,11);
        journal.Recover(d,clips,tracks,contexts,samples,keys,known,added);var recovered=contexts.Count;
        var retained=tracks.Where(t=>t.Scene is 10 or 11).Select(t=>(t.Enemy,t.Air,t.Flags,t.Result,t.Context,t.Scene)).ToHashSet();
        var pixels=new ConcurrentDictionary<string,Pixel>(StringComparer.Ordinal);
        string Texture(byte[] rgba,int size,byte[]? depth)
        {
            using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);hash.AppendData(rgba);if(depth is not null)hash.AppendData(depth);
            var id="battle/projectiles/"+Convert.ToHexString(hash.GetHashAndReset());pixels.TryAdd(id,new(id,rgba,size,depth));return id;
        }
        void ImportPixels()
        {
            foreach(var p in pixels.Values.Where(p=>!known.Contains(p.Id)).OrderBy(p=>p.Id,StringComparer.Ordinal))
            {
                var image=new PcImage(p.Id,"images/"+p.Id+".rgba",p.Size,p.Depth is null?p.Size:128,0,0,Convert.ToHexString(SHA256.HashData(p.Rgba)),p.Depth);
                known.Add(p.Id);d.Images.Add(image);added.Add(p.Id,p.Rgba);journal.AddTexture(image,p.Rgba);
            }
        }
        IEnumerable<Request> Requests()
        {
            foreach(var giant in new[]{16,17,77})foreach(var favorite in new[]{0,6})foreach(var flags in art.MapFlags.Distinct().Order())
            foreach(var air in new[]{false,true})foreach(var enemy in new[]{false,true})foreach(var hits in Enumerable.Range(0,5))foreach(var rank in Enumerable.Range(0,4))foreach(var scene in new[]{10,11})
            {
                var result=scene==10&&hits==0?0:1+rank;var context=PcGiantDiscContext.Create(giant,hits,rank,favorite);
                if(!retained.Contains((enemy,air,(int)flags,result,context,scene)))yield return new(giant,enemy,air,flags,hits,rank,favorite,scene,result,context);
            }
        }
        PcSkillClip Resolve(Request q,Action<int,DbzLotss.RemakeCore.Content.Effects.EffectVmMemory,OriginalVideoMemory,PcSkillLayerReference>? observe=null)
            =>PcRaditzSceneReference.BuildGiantDisc(source,graphics,q.Giant,q.Enemy,q.Air,q.Flags,q.Hits,q.Rank,q.Scene==11,Texture,observe,
                repairZeroRankWait:true,favorite:q.Favorite).Clip;
        var requests=Requests();if(maximumNewContexts>0)requests=requests.Take(maximumNewContexts);var count=contexts.Count;var watch=System.Diagnostics.Stopwatch.StartNew();
        foreach(var batch in requests.Chunk(workers*4))
        {
            var resolved=new PcSkillClip[batch.Length];Parallel.For(0,batch.Length,new ParallelOptions{MaxDegreeOfParallelism=workers},i=>resolved[i]=Resolve(batch[i]));
            ImportPixels();
            for(var at=0;at<batch.Length;at++)
            {
                var q=batch[at];var clip=resolved[at];var hash=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(clip)));
                int? createdIndex=null;PcSkillClip? createdClip=null;Dictionary<int,string>? createdSamples=null;
                if(!keys.TryGetValue(hash,out var index))
                {
                    var frames=new Dictionary<int,string>();
                    var observed=Resolve(q,(frame,m,v,layers)=>
                    {
                        if(frame==0||frame==clip.Motion.Frames.Length/2||frame==clip.Motion.Frames.Length-1)
                            frames.Add(frame,Convert.ToHexString(SHA256.HashData(layers.Reference(m,v,actors:true,fill:layers.Flashed||layers.TerrainMask(m)==0))));
                    });
                    if(JsonSerializer.Serialize(observed)!=JsonSerializer.Serialize(clip))throw new InvalidDataException("Parallel and direct giant-disc records differ.");
                    ImportPixels();index=clips.Count;clips.Add(clip);keys.Add(hash,index);samples.Add(index,frames);createdIndex=index;createdClip=clip;createdSamples=frames;
                }
                var track=new PcSkillTrack(56,50,q.Enemy,q.Air,q.Flags,q.Result,index){Scene=q.Scene,Context=q.Context};
                var row=new{Actor=56,Action=50,q.Giant,q.Enemy,q.Air,q.Flags,OriginHits=q.Hits,OriginRank=q.Rank,q.Favorite,q.Scene,q.Result,q.Context,Player=q.Enemy?q.Giant:56,Opponent=q.Enemy?56:q.Giant,Clip=index,
                    PcWaitCorrection=q.Rank==0&&(q.Hits>0||q.Scene==11)};
                tracks.Add(track);contexts.Add(row);journal.Commit(track,row,createdIndex,createdClip,createdSamples);count++;
            }
            Console.WriteLine($"Giant-disc contexts:{count}/{expected}; clips:{keys.Count}; images:{added.Count}; elapsed:{watch.Elapsed.TotalSeconds:F0}s.");
        }
        if(maximumNewContexts>0&&count-recovered>=maximumNewContexts){Console.WriteLine($"Sealed {count} giant-disc contexts; full{expected} conversion remains incomplete.");return;}
        if(count!=expected)throw new InvalidDataException("Giant-disc scope is incomplete.");
        bank.Clips=clips.ToArray();bank.Tracks=tracks.ToArray();d.PreviousContentIdentities=d.PreviousContentIdentities.Append(parent.Identity).Distinct().ToArray();
        var native=PcSkillBankCodec.Write(bank.Clips,d.Images);byte[] oldNative;
        using(var zip=ZipFile.OpenRead(previous)){using var input=zip.GetEntry(PcSkillBankCodec.Entry)!.Open();using var memory=new MemoryStream();input.CopyTo(memory);oldNative=memory.ToArray();}
        if(!oldNative.AsSpan(18).SequenceEqual(native.AsSpan(18,oldNative.Length-18)))throw new InvalidDataException("Prior animation bytes changed during giant-disc expansion.");
        bank.BinaryBank=new(PcSkillBankCodec.Entry,Convert.ToHexString(SHA256.HashData(native)),clips.Count,clips.Select(c=>new PcSkillAudioClock(c.Motion.Frames.Length,c.Motion.Cues)).ToArray());
        var masks=PcImageMaskCodec.Write(d.Images);d.ImageMasks=new(PcImageMaskCodec.Entry,Convert.ToHexString(SHA256.HashData(masks)),d.Images.Count);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        using(var zip=ZipFile.Open(destination+".partial",ZipArchiveMode.Create))
        {
            foreach(var image in d.Images){using var bytes=zip.CreateEntry(image.Entry,CompressionLevel.Fastest).Open();bytes.Write(added.TryGetValue(image.Id,out var rgba)?rgba:parent.Pixels(image.Id));}
            using(var bytes=zip.CreateEntry(PcSkillBankCodec.Entry,CompressionLevel.Fastest).Open())bytes.Write(native);
            using(var bytes=zip.CreateEntry(PcImageMaskCodec.Entry,CompressionLevel.Fastest).Open())bytes.Write(masks);
            var retainedClips=bank.Clips;var retainedImages=d.Images;bank.Clips=[];d.Images=retainedImages.Select(i=>i with{Priority=null,Columns=null}).ToList();
            try{using var output=zip.CreateEntry("game.json",CompressionLevel.Fastest).Open();JsonSerializer.Serialize(output,d);}finally{bank.Clips=retainedClips;d.Images=retainedImages;}
        }
        File.Move(destination+".partial",destination);
        File.WriteAllText(destination+".giant-discs.json",JsonSerializer.Serialize(new{Passed=true,ReferenceSha256=romHash,SourceContexts=count,UniqueClips=samples.Count,NewClips=keys.Count,OldClips=oldClips,OldImages=oldImages,NewImages=d.Images.Count-oldImages,
            OldAnimationBytesPreserved=true,Contexts=contexts,SourceFrameSamples=samples,PcZeroRankWaitCorrection=true,CorrectedFramesAreNotOriginalEquivalence=true,OriginalCpuExecuted=false,RuntimeConnected=false,FullCampaignComplete=false},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine($"Giant-disc conversion complete:{count} mappings/{keys.Count} clips; prior{oldClips} clips/{oldImages} images retained.");
    }
}
