using System.Collections.Concurrent;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;

public static class PcSuperSaiyanConverter
{
    private sealed record TextureData(byte[] Pixels,int Width,int Height,byte[]? Depth);
    private sealed record Scene(int Player,int Mask,PcSkillClip Clip,string Hash,string[] SourceFrames,string?[] Captions,PcSuperSaiyanGate[] Gates,int CaptionComparisons);
    public static void Upgrade(string reference,string previous,string destination)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial"))throw new IOException("Choose new Super Saiyan outputs.");
        using var parent=new PcContent(previous);var d=parent.Data;
        if(d.Format!="lotss-pc-content-57"||d.SuperSaiyan is not null)throw new InvalidDataException("Expected qualified format57 without Super Saiyan assets.");
        var rom=File.ReadAllBytes(reference);var known=d.Images.Select(i=>i.Id).ToHashSet(StringComparer.Ordinal);var added=new ConcurrentDictionary<string,TextureData>(StringComparer.Ordinal);
        string Add(byte[] rgba,int width,int height,byte[]? depth=null)
        {
            using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);hash.AppendData(rgba);if(depth is not null)hash.AppendData(depth);var id="battle/super-saiyan/"+Convert.ToHexString(hash.GetHashAndReset());
            if(!known.Contains(id))added.TryAdd(id,new(rgba,width,height,depth));return id;
        }
        string Texture(byte[] rgba,int size,byte[]? depth)=>Add(rgba,size,depth is null?size:128,depth);
        var players=new[]{0,57,58};var jobs=(from player in players from mask in Enumerable.Range(1,127) select(Player:player,Mask:mask)).ToArray();
        var results=new ConcurrentDictionary<(int,int),Scene>();var completed=0;
        Parallel.ForEach(jobs,new ParallelOptions{MaxDegreeOfParallelism=4},job=>
        {
            var source=new OriginalEffectData(rom);var graphics=new OriginalBattleGraphics(rom);var caption=new PcSuperSaiyanCaptionReference(source);
            var frames=new List<string>();var captions=new List<string?>();var gates=new List<PcSuperSaiyanGate>();
            var (clip,proof)=PcRaditzSceneReference.BuildSuperSaiyan(source,graphics,job.Player,56,false,1,Texture,(frame,m,v,layers)=>
            {
                frames.Add(Convert.ToHexString(SHA256.HashData(layers.Reference(m,v,actors:true,fill:layers.Flashed||layers.TerrainMask(m)==0))));
                captions.Add(m.ReadWord(0x14E4)==0?null:Add(caption.Resolve(m),144,48));
            },(byte)job.Mask,(frame,message)=>gates.Add(new(frame,message)));
            if(gates.Count==0||frames.Count!=clip.Motion.Frames.Length)throw new InvalidDataException("Missing Super Saiyan captions or frames.");
            var key=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(clip)));
            results.TryAdd((job.Player,job.Mask),new(job.Player,job.Mask,clip,key,frames.ToArray(),captions.ToArray(),gates.ToArray(),caption.ExactRasterComparisons));
            var done=Interlocked.Increment(ref completed);if(done%32==0||done==jobs.Length)Console.WriteLine($"Resolved Super Saiyan contexts {done}/{jobs.Length}.");
        });
        var bank=d.BattleArtwork!.Skills!;var oldClips=bank.Clips.Length;var oldImages=d.Images.Count;var clips=bank.Clips.ToList();var indices=new Dictionary<string,int>();var tracks=new List<PcSuperSaiyanTrack>();var proofFrames=new Dictionary<int,string[]>();
        foreach(var job in jobs)
        {
            var result=results[(job.Player,job.Mask)];
            if(!indices.TryGetValue(result.Hash,out var index)){index=clips.Count;indices.Add(result.Hash,index);clips.Add(result.Clip);proofFrames.Add(index,result.SourceFrames);}
            else if(!proofFrames[index].SequenceEqual(result.SourceFrames))throw new InvalidDataException("Same resolved Super Saiyan records changed source rasters.");
            tracks.Add(new(job.Player,job.Mask,index,result.Captions,result.Gates));
        }
        foreach(var item in added.OrderBy(p=>p.Key,StringComparer.Ordinal))
        {
            var t=item.Value;d.Images.Add(new(item.Key,"images/"+item.Key+".rgba",t.Width,t.Height,0,0,Convert.ToHexString(SHA256.HashData(t.Pixels)),t.Depth));
        }
        bank.Clips=clips.ToArray();d.SuperSaiyan=new(){Players=players,Tracks=tracks.ToArray()};d.Format="lotss-pc-content-58";d.PreviousContentIdentities=d.PreviousContentIdentities.Append(parent.Identity).Distinct().ToArray();
        var native=PcSkillBankCodec.Write(bank.Clips,d.Images);byte[] oldNative;
        using(var oldZip=ZipFile.OpenRead(previous)){using var input=oldZip.GetEntry(PcSkillBankCodec.Entry)!.Open();using var mem=new MemoryStream();input.CopyTo(mem);oldNative=mem.ToArray();}
        if(!oldNative.AsSpan(18).SequenceEqual(native.AsSpan(18,oldNative.Length-18)))throw new InvalidDataException("Prior resolved animation bytes changed.");
        bank.BinaryBank=new(PcSkillBankCodec.Entry,Convert.ToHexString(SHA256.HashData(native)),bank.Clips.Length,bank.Clips.Select(c=>new PcSkillAudioClock(c.Motion.Frames.Length,c.Motion.Cues)).ToArray());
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
            foreach(var pair in proofFrames)
            {
                var clip=loaded.Data.BattleArtwork!.Skills!.Clips[pair.Key];
                for(var frame=0;frame<clip.Motion.Frames.Length;frame++)
                {
                    var pixels=PcTransformationRenderer.RenderArena(loaded,clip,frame,includeTerrain:false);
                    if(Convert.ToHexString(SHA256.HashData(pixels))!=pair.Value[frame])throw new InvalidDataException($"Super Saiyan native raster differs clip{pair.Key},frame{frame}.");rasters++;
                }
            }
            foreach(var image in parent.Data.Images.Take(oldImages))if(!loaded.Pixels(image.Id).AsSpan().SequenceEqual(parent.Pixels(image.Id)))throw new InvalidDataException("Prior image pixels changed.");
        }
        var captionsCompared=results.Values.Sum(s=>s.CaptionComparisons);var gateCount=tracks.Sum(t=>t.Gates.Length);
        File.WriteAllText(destination+".super-saiyan.json",JsonSerializer.Serialize(new{Passed=true,SourceContexts=jobs.Length,UniqueArenaClips=indices.Count,ExactNativeArenaRasters=rasters,ExactCaptionRasters=captionsCompared,ConfirmationGates=gateCount,OldImages=oldImages,OldClips=oldClips,OldAnimationBytesPreserved=true,NewImages=d.Images.Count-oldImages,SourceFrames=results.Values.Sum(s=>s.Clip.Motion.Frames.Length),Players=players,OldContentIdentity=parent.Identity,NewContentFormat=d.Format,OriginalCpuExecuted=false,RuntimePlaybackConnected=false,AudioQualified=false,CampaignComplete=false},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine($"Super Saiyan assets qualified:{jobs.Length} contexts,{indices.Count} arena clips,{rasters} native arena frames,{captionsCompared} independent caption rasters,{gateCount} confirmation gates. Runtime and PCM remain pending.");
    }
}
