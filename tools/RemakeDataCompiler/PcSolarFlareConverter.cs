using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;

public static class PcSolarFlareConverter
{
    private static string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes));
    private static void Qualified(JsonElement proof,byte[] rom)
    {
        if(!proof.GetProperty("Passed").GetBoolean()||!proof.GetProperty("InitializedCommonBattleArt").GetBoolean()||!proof.GetProperty("OrdinarySelectedEntry894A").GetBoolean()||!proof.GetProperty("SetupNmiOutsideMovie").GetBoolean()||!proof.GetProperty("OriginalTrainingRendererWithHdma").GetBoolean()||!proof.GetProperty("DeterministicRepeat").GetBoolean()||proof.GetProperty("NativeLibraryCalls").GetInt32()!=0||proof.GetProperty("OriginalCpuExecuted").GetBoolean()||Hash(rom)!=proof.GetProperty("ReferenceSha256").GetString())throw new InvalidDataException("Expected initialized source Solar23 evidence.");
    }
    private static object[] Compare(OriginalEffectData source,OriginalBattleGraphics graphics,JsonElement proof,Func<byte[],int,byte[]?,string> texture,PcSolarFlareReference.Cache? cache=null)
    {
        var rows=new List<object>();
        foreach(var row in proof.GetProperty("Cases").EnumerateArray())
        {
            var actor=row.GetProperty("Actor").GetInt32();var recipient=row.GetProperty("Recipient").GetInt32();var enemy=row.GetProperty("Enemy").GetBoolean();var air=row.GetProperty("Air").GetBoolean();var flags=row.GetProperty("Flags").GetInt32();var favorite=row.GetProperty("Favorite").GetInt32();var result=row.GetProperty("Result").GetInt32();
            var actual=PcSolarFlareReference.Build(source,graphics,actor,recipient,enemy,air,flags,favorite,result,texture,cache);var expected=row.GetProperty("FrameHashes").EnumerateArray().Select(x=>x.GetString()!).ToArray();
            var first=Enumerable.Range(0,Math.Min(expected.Length,actual.Proof.FrameHashes.Length)).FirstOrDefault(i=>expected[i]!=actual.Proof.FrameHashes[i],-1);
            var sounds=JsonSerializer.Serialize(actual.Clip.Motion.Cues)==JsonSerializer.Serialize(row.GetProperty("Sounds"));
            var passed=expected.Length==actual.Proof.Frames&&first<0&&sounds&&actual.Proof.FlashFrames==row.GetProperty("FlashFrames").GetInt32();
            rows.Add(new{Actor=actor,Recipient=recipient,Enemy=enemy,Air=air,Flags=flags,Favorite=favorite,Result=result,Passed=passed,ClipSha256=Hash(JsonSerializer.SerializeToUtf8Bytes(actual.Clip)),ExpectedFrames=expected.Length,ActualFrames=actual.Proof.Frames,FirstDifferentFrame=first,ExpectedHash=first<0?null:expected[first],ActualHash=first<0?null:actual.Proof.FrameHashes[first],SoundMatch=sounds,actual.Proof.FlashFrames,actual.Proof.MaximumSprites});
        }
        return rows.ToArray();
    }
    public static void Probe(string reference,string sourceProof,string report)
    {
        if(File.Exists(report))throw new IOException("Preserve previous Solar comparison evidence.");
        var rom=File.ReadAllBytes(reference);using var proof=JsonDocument.Parse(File.ReadAllText(sourceProof));Qualified(proof.RootElement,rom);
        string Texture(byte[] pixels,int size,byte[]? depth)=>Hash(pixels)+(depth is null?"":Hash(depth));
        var source=new OriginalEffectData(rom);var graphics=new OriginalBattleGraphics(rom);var rows=Compare(source,graphics,proof.RootElement,Texture);var uncachedPassed=JsonSerializer.SerializeToElement(rows).EnumerateArray().All(r=>r.GetProperty("Passed").GetBoolean());var cache=new PcSolarFlareReference.Cache(Texture);var cachedRows=uncachedPassed?Compare(source,graphics,proof.RootElement,Texture,cache):[];
        var exact=uncachedPassed&&JsonSerializer.Serialize(rows)==JsonSerializer.Serialize(cachedRows);var passed=uncachedPassed&&exact;
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(report))!);File.WriteAllText(report,JsonSerializer.Serialize(new{Passed=passed,UncachedPassed=uncachedPassed,Comparisons=rows,ExactMemoMatches=exact,MemoHits=cache.Hits,MemoMisses=cache.Misses,Strict128RowComparison=true,OriginalCpuExecuted=false,RuntimeQualified=false},new JsonSerializerOptions{WriteIndented=true}));
        if(!passed)throw new InvalidDataException("Solar producer differs from independent source; inspect comparison evidence.");
    }
    public static void Upgrade(string reference,string previous,string sourceProof,string destination)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial")||File.Exists(destination+".solar-flare.json"))throw new IOException("Choose fresh Solar outputs.");
        var rom=File.ReadAllBytes(reference);using var proof=JsonDocument.Parse(File.ReadAllText(sourceProof));var evidence=proof.RootElement;Qualified(evidence,rom);
        var observed=evidence.GetProperty("Cases").EnumerateArray().Select(r=>(Actor:r.GetProperty("Actor").GetInt32(),Recipient:r.GetProperty("Recipient").GetInt32(),Enemy:r.GetProperty("Enemy").GetBoolean(),Result:r.GetProperty("Result").GetInt32())).ToHashSet();
        foreach(var actor in PcSolarFlareContext.Casters)foreach(var target in new[]{0,21,16,17,77})foreach(var enemy in new[]{false,true})foreach(var result in new[]{0,3})
            if(!observed.Contains((actor,target,enemy,result)))throw new InvalidDataException("Solar source proof does not cover all ordinary callers, recipient layouts, directions and outcomes.");
        var opaque=evidence.GetProperty("ArenaCases").EnumerateArray().ToArray();
        foreach(var recipient in new[]{21,17})foreach(var terrain in new[]{0,2})
            if(opaque.Count(r=>r.GetProperty("Actor").GetInt32()==0&&r.GetProperty("Recipient").GetInt32()==recipient&&!r.GetProperty("Enemy").GetBoolean()&&!r.GetProperty("Air").GetBoolean()&&r.GetProperty("Flags").GetInt32()==1&&r.GetProperty("Favorite").GetInt32()==0&&r.GetProperty("Result").GetInt32()==3&&r.GetProperty("Map").GetInt32()==0&&r.GetProperty("Terrain").GetInt32()==terrain&&r.GetProperty("OpaqueBackdrop").GetBoolean())!=1)throw new InvalidDataException("Expected two actual opaque arenas for ordinary and giant Solar.");
        using var parent=new PcContent(previous);var d=parent.Data;var art=d.BattleArtwork!;var bank=art.Skills!;
        if(d.Format!="lotss-pc-content-58"||bank.Tracks.Any(t=>t.Action==4))throw new InvalidDataException("Expected current content before Solar expansion.");
        var owners=new HashSet<int>();foreach(var actor in d.Actors.Where(a=>(art.LargeActors[a.Id]&128)==0))foreach(var slot in actor.Skills.Where(s=>s.Selector!=255))for(byte attack=0;attack<9;attack++)if(d.ResolveAction(actor.Id,slot.Slot,attack).ActionId==4)owners.Add(actor.Id);
        if(!owners.Order().SequenceEqual(PcSolarFlareContext.Casters.Order()))throw new InvalidDataException("Actual ordinary Solar caller set changed.");
        var clips=bank.Clips.ToList();var tracks=bank.Tracks.ToList();var oldClips=clips.Count;var oldTracks=tracks.Count;var oldImages=d.Images.Count;
        var added=new Dictionary<string,byte[]>();var known=d.Images.Select(i=>i.Id).ToHashSet(StringComparer.Ordinal);
        string Texture(byte[] pixels,int size,byte[]? depth)
        {
            using var digest=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);digest.AppendData(pixels);if(depth is not null)digest.AppendData(depth);var id="battle/solar-flare/"+Convert.ToHexString(digest.GetHashAndReset());
            if(known.Add(id)){added.Add(id,pixels);d.Images.Add(new(id,"images/"+id+".rgba",size,depth is null?size:128,0,0,Hash(pixels),depth));}return id;
        }
        var source=new OriginalEffectData(rom);var graphics=new OriginalBattleGraphics(rom);var comparisons=Compare(source,graphics,evidence,Texture);
        if(JsonSerializer.SerializeToElement(comparisons).EnumerateArray().Any(r=>!r.GetProperty("Passed").GetBoolean()))
        {File.WriteAllText(destination+".solar-flare.json",JsonSerializer.Serialize(new{Passed=false,Comparisons=comparisons},new JsonSerializerOptions{WriteIndented=true}));throw new InvalidDataException("Independent Solar raster/cue comparison failed.");}
        var cache=new PcSolarFlareReference.Cache(Texture);var keys=new Dictionary<string,int>();var hashes=new Dictionary<int,string[]>();var contexts=new List<object>();var count=0;
        foreach(var actor in owners.Order())foreach(var targetContext in new[]{(Target:21,Context:1,Scene:0),(0,3,0),(21,5,0),(0,7,0),(16,1,13),(16,5,13),(17,1,13),(17,5,13),(77,1,13),(77,5,13)})
        foreach(var flags in art.MapFlags.Distinct().Order())foreach(var air in new[]{false,true})foreach(var enemy in new[]{false,true})foreach(var result in new[]{0,3})
        {
            var (target,context,scene)=targetContext;var favorite=(context&4)!=0?6:0;var built=PcSolarFlareReference.Build(source,graphics,actor,target,enemy,air,flags,favorite,result,Texture,cache);var key=Hash(JsonSerializer.SerializeToUtf8Bytes(built.Clip));
            if(!keys.TryGetValue(key,out var index)){index=clips.Count;clips.Add(built.Clip);keys.Add(key,index);hashes.Add(index,built.Proof.NativeFrameHashes);}
            tracks.Add(new(actor,4,enemy,air,flags,result,index){Scene=scene,Context=context,Target=scene==13?target:null});contexts.Add(new{Actor=actor,Target=target,Enemy=enemy,Air=air,Flags=(int)flags,Favorite=favorite,Result=result,Scene=scene,Context=context,Clip=index,built.Proof.Frames,built.Proof.FlashFrames,built.Proof.MaximumSprites});
            if(++count%80==0)Console.WriteLine($"Solar23: {count} contexts/{keys.Count} clips/{added.Count} images.");
        }
        if(count!=owners.Count*10*art.MapFlags.Distinct().Count()*2*2*2)throw new InvalidDataException("Incomplete Solar context matrix.");
        bank.Clips=clips.ToArray();bank.Tracks=tracks.ToArray();d.PreviousContentIdentities=d.PreviousContentIdentities.Append(parent.Identity).Distinct().ToArray();var native=PcSkillBankCodec.Write(bank.Clips,d.Images);byte[] oldNative;
        using(var zip=ZipFile.OpenRead(previous)){using var input=zip.GetEntry(PcSkillBankCodec.Entry)!.Open();using var bytes=new MemoryStream();input.CopyTo(bytes);oldNative=bytes.ToArray();}
        if(!oldNative.AsSpan(18).SequenceEqual(native.AsSpan(18,oldNative.Length-18)))throw new InvalidDataException("Prior animation payload changed in Solar expansion.");
        bank.BinaryBank=new(PcSkillBankCodec.Entry,Hash(native),clips.Count,clips.Select(c=>new PcSkillAudioClock(c.Motion.Frames.Length,c.Motion.Cues)).ToArray());var masks=PcImageMaskCodec.Write(d.Images);d.ImageMasks=new(PcImageMaskCodec.Entry,Hash(masks),d.Images.Count);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);using(var zip=ZipFile.Open(destination+".partial",ZipArchiveMode.Create))
        {
            foreach(var image in d.Images){using var output=zip.CreateEntry(image.Entry,CompressionLevel.Fastest).Open();output.Write(added.TryGetValue(image.Id,out var pixels)?pixels:parent.Pixels(image.Id));}
            using(var output=zip.CreateEntry(PcSkillBankCodec.Entry,CompressionLevel.Fastest).Open())output.Write(native);using(var output=zip.CreateEntry(PcImageMaskCodec.Entry,CompressionLevel.Fastest).Open())output.Write(masks);
            var retainedClips=bank.Clips;var retainedImages=d.Images;bank.Clips=[];d.Images=retainedImages.Select(i=>i with{Priority=null,Columns=null}).ToList();try{using var output=zip.CreateEntry("game.json",CompressionLevel.Fastest).Open();JsonSerializer.Serialize(output,d);}finally{bank.Clips=retainedClips;d.Images=retainedImages;}
        }
        File.Move(destination+".partial",destination);File.WriteAllText(destination+".solar-flare.json",JsonSerializer.Serialize(new{Passed=true,ReferenceSha256=Hash(rom),SourceProofSha256=Hash(File.ReadAllBytes(sourceProof)),Comparisons=comparisons,SourceContexts=count,OldClips=oldClips,OldTracks=oldTracks,OldImages=oldImages,NewClips=keys.Count,NewImages=added.Count,OldAnimationPayloadPreserved=true,MemoHits=cache.Hits,MemoMisses=cache.Misses,VisibleArenaRows=127,Strict128RowComparison=true,InitialLiveArenaRetained=true,SourceBackdropPaletteOwned=true,Contexts=contexts,SourceFrameHashes=hashes,OpaqueArenaCases=evidence.GetProperty("ArenaCases"),OriginalCpuExecuted=false,RuntimeConnected=false,CampaignComplete=false},new JsonSerializerOptions{WriteIndented=true}));
    }
}
