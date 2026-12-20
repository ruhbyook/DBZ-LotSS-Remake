using System.Collections.Concurrent;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;

public static class PcTransformationConverter
{
    private sealed record TextureData(byte[] Pixels,int Size,byte[]? Depth);
    public static void Upgrade(string reference,string previous,string destination)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial"))throw new IOException("Choose a new transformation pack.");
        using var parent=new PcContent(previous);var d=parent.Data;
        if(d.Format!="lotss-pc-content-55"||d.Transformations is not null)throw new InvalidDataException("Expected retained format55 parent without transformations.");
        var bytes=File.ReadAllBytes(reference);var source=new OriginalEffectData(bytes);var graphics=new OriginalBattleGraphics(bytes);
        // Exact new selector entries; the rest of both shared handlers stays retained.
        byte[] burst=Convert.FromHexString("AD4615C98AB033A20000C220BF0EE4058500E220A9058502");
        if(!Enumerable.Range(0,burst.Length).All(i=>source.ReadByte(0x05E38E+i)==burst[i])||source.ReadByte(0x05F6FE)!=0xA2||source.ReadWord(0x05F6FF)!=0x112)throw new InvalidDataException("Unexpected transformation handler source.");
        var bank=d.BattleArtwork!.Skills!;var oldClips=bank.Clips.Length;var oldImages=d.Images.Count;var oldTracks=bank.Tracks.Length;
        var known=d.Images.Select(i=>i.Id).ToHashSet(StringComparer.Ordinal);var added=new ConcurrentDictionary<string,TextureData>(StringComparer.Ordinal);
        string Texture(byte[] rgba,int size,byte[]? depth)
        {
            using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);hash.AppendData(rgba);if(depth is not null)hash.AppendData(depth);var id="battle/skills/"+Convert.ToHexString(hash.GetHashAndReset());
            if(!known.Contains(id))added.TryAdd(id,new(rgba,size,depth));return id;
        }
        string ClipHash(PcSkillClip clip)=>Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(clip)));
        var clips=bank.Clips.ToList();var tracks=new List<PcTransformationTrack>();var sourceHashes=new Dictionary<int,string[]>();var canonical=new Dictionary<int,string>();var proofs=new List<object>();
        foreach(var form in new[]{53,55})
        {
            var frames=new List<string>();var identities=new HashSet<int>();
            var (clip,proof)=PcRaditzSceneReference.BuildTransformation(source,graphics,0,form,Texture,(frame,m,v,layers)=>
            {identities.Add(m.ReadByte(0x1460));frames.Add(Convert.ToHexString(SHA256.HashData(layers.Reference(m,v,actors:true,fill:layers.Flashed||layers.TerrainMask(m)==0))));});
            var next=form==53?54:56;if(!identities.SetEquals(new[]{form,next}))throw new InvalidDataException("Transformation didnot show its original two identities.");
            canonical.Add(form,ClipHash(clip));sourceHashes.Add(clips.Count,frames.ToArray());tracks.Add(new(form,next,0,clips.Count));clips.Add(clip);
            proofs.Add(new{From=form,To=next,Proof=proof,ClipSha256=canonical[form],Cues=clip.Motion.Cues});
            Console.WriteLine($"Resolved transformation{form}->{next}:{clip.Motion.Frames.Length} frames; verifying all converted player contexts.");
        }
        var players=Enumerable.Range(0,105).Where(p=>p==83||graphics.HasIdentity(p)&&(graphics.PoseCount(p)>5||(source.ReadByte(0x0D8200+p)&128)!=0)).ToArray();var variants=new (PcSkillClip Clip,PcRaditzSceneReference.Evidence Proof,string Hash)[players.Length*2];var owners=new object[variants.Length];var jobs=(from form in new[]{53,55} from player in players select (Form:form,Player:player)).ToArray();var completed=0;
        using(var workers=new ThreadLocal<(OriginalEffectData Source,OriginalBattleGraphics Graphics)>(()=>(new(bytes),new(bytes))))
        Parallel.For(0,jobs.Length,new ParallelOptions{MaxDegreeOfParallelism=Math.Min(8,Math.Max(1,Environment.ProcessorCount/2))},i=>
        {
            var job=jobs[i];var w=workers.Value;PcSkillClip clip;PcRaditzSceneReference.Evidence proof;try{(clip,proof)=PcRaditzSceneReference.BuildTransformation(w.Source,w.Graphics,job.Player,job.Form,Texture);}catch(Exception ex){throw new InvalidDataException(JsonSerializer.Serialize(new{job.Form,job.Player})+ex.Message,ex);}var hash=ClipHash(clip);
            variants[i]=(clip,proof,hash);
            owners[i]=new{job.Form,job.Player,ClipSha256=hash,Frames=proof.Frames};var count=Interlocked.Increment(ref completed);if(count%30==0||count==jobs.Length)Console.WriteLine($"Resolved transformation source contexts {count}/{jobs.Length}.");
        });
        var indices=canonical.Select((p,i)=>(p.Value,Clip:oldClips+i)).ToDictionary(p=>p.Value,p=>p.Clip,StringComparer.Ordinal);
        for(var i=0;i<jobs.Length;i++)
        {
            var job=jobs[i];if(job.Player==0)continue;var result=variants[i];
            if(!indices.TryGetValue(result.Hash,out var index))
            {
                var hashes=new List<string>();var (checkedClip,_)=PcRaditzSceneReference.BuildTransformation(source,graphics,job.Player,job.Form,Texture,
                    (frame,m,v,layers)=>hashes.Add(Convert.ToHexString(SHA256.HashData(layers.Reference(m,v,actors:true,fill:layers.Flashed||layers.TerrainMask(m)==0)))));
                if(ClipHash(checkedClip)!=result.Hash)throw new InvalidDataException("Transformation variant source changed on repeat.");
                index=clips.Count;indices.Add(result.Hash,index);sourceHashes.Add(index,hashes.ToArray());clips.Add(checkedClip);
                Console.WriteLine($"Retained exact player{job.Player}/form{job.Form} variant asclip{index}.");
            }
            tracks.Add(new(job.Form,job.Form==53?54:56,job.Player,index));
        }
        tracks=tracks.OrderBy(t=>t.From).ThenBy(t=>t.Player).ToList();
        foreach(var p in added.OrderBy(p=>p.Key,StringComparer.Ordinal)){var t=p.Value;var entry="images/"+p.Key+".rgba";d.Images.Add(new(p.Key,entry,t.Size,t.Depth is null?t.Size:128,0,0,Convert.ToHexString(SHA256.HashData(t.Pixels)),t.Depth));}
        d.Transformations=new(){Players=players,Tracks=tracks.ToArray()};bank.Clips=clips.ToArray();d.Format="lotss-pc-content-56";d.PreviousContentIdentities=d.PreviousContentIdentities.Append(parent.Identity).Distinct().ToArray();
        var native=PcSkillBankCodec.Write(bank.Clips,d.Images);bank.BinaryBank=new(PcSkillBankCodec.Entry,Convert.ToHexString(SHA256.HashData(native)),bank.Clips.Length,bank.Clips.Select(c=>new PcSkillAudioClock(c.Motion.Frames.Length,c.Motion.Cues)).ToArray());
        var masks=PcImageMaskCodec.Write(d.Images);d.ImageMasks=new(PcImageMaskCodec.Entry,Convert.ToHexString(SHA256.HashData(masks)),d.Images.Count);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        using(var zip=ZipFile.Open(destination+".partial",ZipArchiveMode.Create))
        {
            foreach(var image in d.Images){using var output=zip.CreateEntry(image.Entry,CompressionLevel.Fastest).Open();output.Write(added.TryGetValue(image.Id,out var texture)?texture.Pixels:parent.Pixels(image.Id));}
            using(var output=zip.CreateEntry(PcSkillBankCodec.Entry,CompressionLevel.Fastest).Open())output.Write(native);
            using(var output=zip.CreateEntry(PcImageMaskCodec.Entry,CompressionLevel.Fastest).Open())output.Write(masks);
            var retained=bank.Clips;var images=d.Images;bank.Clips=[];d.Images=images.Select(i=>i with{Priority=null,Columns=null}).ToList();
            try{using var output=zip.CreateEntry("game.json",CompressionLevel.Fastest).Open();JsonSerializer.Serialize(output,d);}finally{bank.Clips=retained;d.Images=images;}
        }
        File.Move(destination+".partial",destination);
        var rasters=0;
        using(var loaded=new PcContent(destination))
        {
            foreach(var track in loaded.Data.Transformations!.Tracks.GroupBy(t=>t.Clip).Select(g=>g.First()))
            {
                var c=loaded.Data.BattleArtwork!.Skills!.Clips[track.Clip];
                for(var frame=0;frame<c.Motion.Frames.Length;frame++)
                {
                    var rendered=PcTransformationRenderer.RenderArena(loaded,c,frame,includeTerrain:false);var hash=Convert.ToHexString(SHA256.HashData(rendered));
                    if(hash!=sourceHashes[track.Clip][frame])throw new InvalidDataException($"Native transformation raster differs at{track.From}/frame{frame}.");rasters++;
                    if(frame is 0 or 118 or 246||frame==c.Motion.Frames.Length-1)File.WriteAllBytes(destination+$".{track.From}-{frame}.rgba",rendered);
                }
            }
            if(loaded.Data.Images.Take(oldImages).Select(i=>(i.Id,i.Sha256)).SequenceEqual(parent.Data.Images.Take(oldImages).Select(i=>(i.Id,i.Sha256))))Console.WriteLine($"Retained all {oldImages} qualified image identities/digests and {oldClips} original clips.");else throw new InvalidDataException("A prior image identity/digest changed.");
        }
        File.WriteAllText(destination+".transformation.json",JsonSerializer.Serialize(new{Passed=true,NativeRasterQualified=true,SourceContexts=owners,Scenes=proofs,ExactNativeRasters=rasters,OldImages=oldImages,NewImages=d.Images.Count-oldImages,OldClips=oldClips,NewClips=clips.Count-oldClips,TransformationTracks=tracks.Count,Players=players,ExcludedNonBattleGraphicsSlots=Enumerable.Range(0,105).Except(players).ToArray(),TracksPreserved=oldTracks,OldContentIdentity=parent.Identity,NewContentFormat=d.Format,OriginalCpuExecuted=false,RuntimePlaybackConnected=false,AudioQualified=false,CampaignComplete=false},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine($"Native transformations converted:{clips.Count-oldClips} exact variants,{rasters} exact source-compared rasters,{d.Images.Count-oldImages} new textures. Story ownership/audio remain pending.");
    }
}
