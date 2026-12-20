using System.Collections.Concurrent;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;

public static class PcSuperSaiyanQualification
{
    public static void Run(string reference,string previous,string candidate,string report)
    {
        if(File.Exists(report))throw new IOException("Choose a new qualification report.");
        using var content=new PcContent(candidate);using var parent=new PcContent(previous);var d=content.Data;var scenes=d.SuperSaiyan!;var bank=d.BattleArtwork!.Skills!;
        byte[] ReadEntry(string path,string name){using var z=ZipFile.OpenRead(path);using var input=z.GetEntry(name)!.Open();using var m=new MemoryStream();input.CopyTo(m);return m.ToArray();}
        var oldNative=ReadEntry(previous,PcSkillBankCodec.Entry);var native=ReadEntry(candidate,PcSkillBankCodec.Entry);
        if(!oldNative.AsSpan(18).SequenceEqual(native.AsSpan(18,oldNative.Length-18)))throw new InvalidDataException("Prior native animation bytes changed.");
        if(!d.PreviousContentIdentities.Contains(parent.Identity)||!d.Images.Take(parent.Data.Images.Count).Select(i=>(i.Id,i.Entry,i.Width,i.Height,i.OriginX,i.OriginY,i.Sha256)).SequenceEqual(parent.Data.Images.Select(i=>(i.Id,i.Entry,i.Width,i.Height,i.OriginX,i.OriginY,i.Sha256))))throw new InvalidDataException("Parent image catalogue changed.");
        foreach(var old in parent.Data.Images)
        {
            var retained=content.Image(old.Id);
            if(!(old.Priority??[]).SequenceEqual(retained.Priority??[])||!(old.Columns??[]).SequenceEqual(retained.Columns??[]))throw new InvalidDataException("Prior image masks changed.");
        }
        // Preload only new-scene references; the source workers then read a
        // stable pixel cache without concurrent archive/cache writes.
        var indices=scenes.Tracks.Select(t=>t.Clip).Distinct().ToArray();
        var ids=indices.SelectMany(i=>bank.Clips[i].Effects.SelectMany(f=>f.Front.Concat(f.Back)).Select(p=>p.Image).Concat(bank.Clips[i].Visuals.Frames.SelectMany(f=>f.Overlays).OfType<string>())).Concat(scenes.Tracks.SelectMany(t=>t.Captions).OfType<string>()).Distinct().ToArray();
        foreach(var id in ids)_=content.Pixels(id);
        var expected=new ConcurrentDictionary<int,string[]>();var expectedClip=new ConcurrentDictionary<int,string>();var captionComparisons=0;var textureComparisons=0;var contexts=0;
        var rom=File.ReadAllBytes(reference);
        Parallel.ForEach(scenes.Tracks,new ParallelOptions{MaxDegreeOfParallelism=4},track=>
        {
            var source=new OriginalEffectData(rom);var graphics=new OriginalBattleGraphics(rom);var caption=new PcSuperSaiyanCaptionReference(source);var frames=new List<string>();var captions=new List<string?>();var gates=new List<PcSuperSaiyanGate>();var images=0;
            string Texture(byte[] pixels,int size,byte[]? depth)
            {
                using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);hash.AppendData(pixels);if(depth is not null)hash.AppendData(depth);var id="battle/super-saiyan/"+Convert.ToHexString(hash.GetHashAndReset());
                var im=content.Image(id);if(!content.Pixels(id).AsSpan().SequenceEqual(pixels)||!(im.Priority??[]).SequenceEqual(depth??[]))throw new InvalidDataException("Source Super Saiyan texture differs.");images++;return id;
            }
            var (clip,proof)=PcRaditzSceneReference.BuildSuperSaiyan(source,graphics,track.Player,56,false,1,Texture,(frame,m,v,layers)=>
            {
                frames.Add(Convert.ToHexString(SHA256.HashData(layers.Reference(m,v,actors:true,fill:layers.Flashed||layers.TerrainMask(m)==0))));
                if(m.ReadWord(0x14E4)==0){captions.Add(null);return;}
                var pixels=caption.Resolve(m);var id="battle/super-saiyan/"+Convert.ToHexString(SHA256.HashData(pixels));
                if(!content.Pixels(id).AsSpan().SequenceEqual(pixels))throw new InvalidDataException("Resolved source caption pixels differ.");captions.Add(id);
            },(byte)track.KnockoutMask,(frame,message)=>gates.Add(new(frame,message)));
            var actualHash=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(bank.Clips[track.Clip])));var sourceHash=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(clip)));
            if(actualHash!=sourceHash||!captions.SequenceEqual(track.Captions)||!gates.SequenceEqual(track.Gates))throw new InvalidDataException("Native Super Saiyan records,caption timeline or input gates differ from source.");
            var retained=expected.GetOrAdd(track.Clip,frames.ToArray());if(!retained.SequenceEqual(frames))throw new InvalidDataException("Identical native clips have different source rasters.");expectedClip.TryAdd(track.Clip,sourceHash);
            Interlocked.Add(ref captionComparisons,caption.ExactRasterComparisons);Interlocked.Add(ref textureComparisons,images);var done=Interlocked.Increment(ref contexts);if(done%32==0||done==scenes.Tracks.Length)Console.WriteLine($"Qualified source contexts {done}/{scenes.Tracks.Length}.");
        });
        var rasters=0;
        foreach(var pair in expected.OrderBy(p=>p.Key))
        {
            var clip=bank.Clips[pair.Key];for(var frame=0;frame<clip.Motion.Frames.Length;frame++)
            {
                var pixels=PcTransformationRenderer.RenderArena(content,clip,frame,includeTerrain:false);
                if(Convert.ToHexString(SHA256.HashData(pixels))!=pair.Value[frame])throw new InvalidDataException("Connected native Super Saiyan raster differs.");rasters++;
            }
        }
        var digest=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(candidate)));
        File.WriteAllText(report,JsonSerializer.Serialize(new{Passed=true,CandidateSha256=digest,ContentIdentity=content.Identity,Format=d.Format,SourceContexts=contexts,UniqueArenaClips=indices.Length,ExactNativeArenaRasters=rasters,ExactCaptionRasters=captionComparisons,TextureComparisons=textureComparisons,ConfirmationGates=scenes.Tracks.Sum(t=>t.Gates.Length),OldImages=parent.Data.Images.Count,OldClips=parent.Data.BattleArtwork!.Skills!.Clips.Length,OldAnimationBytesPreserved=true,OldImageCatalogueAndMasksPreserved=true,NewImages=d.Images.Count-parent.Data.Images.Count,Players=scenes.Players,Frames=scenes.Tracks.Select(t=>t.Captions.Length).Distinct().Order(),ResolvedClips=expectedClip.OrderBy(p=>p.Key),OriginalCpuExecuted=false,RuntimePlaybackConnected=false,AudioQualified=false,CampaignComplete=false},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine($"Super Saiyan asset qualification passed:{contexts} contexts,{rasters} native arena frames,{captionComparisons} independent caption rasters. Existing candidate reused;no reconversion.");
    }
}
