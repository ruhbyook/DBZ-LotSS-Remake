using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;

public static class PcGiantPhysicalConverter
{
    public static void Upgrade(string reference,string previous,string sourceProof,string destination)
        =>UpgradeCore(reference,previous,sourceProof,destination,reverse:false);
    public static void UpgradeReverse(string reference,string previous,string sourceProof,string destination)
        =>UpgradeCore(reference,previous,sourceProof,destination,reverse:true);
    private static void UpgradeCore(string reference,string previous,string sourceProof,string destination,bool reverse)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial")||File.Exists(destination+".giant-physical.json"))throw new IOException("Choose fresh Oozaru physical outputs.");
        using var proof=JsonDocument.Parse(File.ReadAllText(sourceProof));var evidence=proof.RootElement;
        if(!evidence.GetProperty("Passed").GetBoolean()||!evidence.GetProperty("InitializedCommonBattleArt").GetBoolean()||!evidence.GetProperty("OrdinarySelectedEntry894A").GetBoolean()||!evidence.GetProperty("SetupNmiOutsideMovie").GetBoolean()||!evidence.GetProperty("DeterministicRepeat").GetBoolean()||(!reverse&&(!evidence.GetProperty("WeakRank0And1Equal").GetBoolean()||!evidence.GetProperty("HitCount1And4Rank3Equal").GetBoolean()))||evidence.GetProperty("NativeLibraryCalls").GetInt32()!=0||evidence.GetProperty("OriginalCpuExecuted").GetBoolean())throw new InvalidDataException("Expected qualified initialized ordinary6D/6E source-builder proof.");
        if(evidence.GetProperty("Cases").EnumerateArray().Count()!=6||evidence.GetProperty("Cases").EnumerateArray().Any(row=>row.GetProperty("Effect").GetInt32()!=(reverse?0x6E:0x6D)||row.GetProperty("Player").GetInt32()!=0||row.GetProperty("Enemy").GetInt32()!=17||row.GetProperty("EnemyAttacks").GetBoolean()==reverse))throw new InvalidDataException("Giant physical proof owns a different source direction.");
        var rom=File.ReadAllBytes(reference);string Hash(byte[] b)=>Convert.ToHexString(SHA256.HashData(b));
        if(Hash(rom)!=evidence.GetProperty("ReferenceSha256").GetString())throw new InvalidDataException("Oozaru source provenance changed.");
        using var parent=new PcContent(previous);var d=parent.Data;var art=d.BattleArtwork!;var bank=art.Skills!;
        if(d.Format!="lotss-pc-content-58"||bank.Tracks.Any(t=>t.Scene==12&&t.Enemy!=reverse)||reverse&&!bank.Tracks.Any(t=>t.Scene==12&&t.Enemy))throw new InvalidDataException("Expected current content before this Oozaru physical direction expansion.");
        var source=new OriginalEffectData(rom);var graphics=new OriginalBattleGraphics(rom);var clips=bank.Clips.ToList();var tracks=bank.Tracks.ToList();var oldClips=clips.Count;var oldImages=d.Images.Count;var oldTracks=tracks.Count;
        var added=new Dictionary<string,byte[]>();var known=d.Images.Select(i=>i.Id).ToHashSet(StringComparer.Ordinal);
        string Texture(byte[] rgba,int size,byte[]? depth)
        {
            using var digest=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);digest.AppendData(rgba);if(depth is not null)digest.AppendData(depth);
            var id="battle/giant-physical/"+Convert.ToHexString(digest.GetHashAndReset());
            if(known.Add(id)){added.Add(id,rgba);d.Images.Add(new(id,"images/"+id+".rgba",size,depth is null?size:128,0,0,Hash(rgba),depth));}
            return id;
        }
        var comparisons=new List<object>();
        foreach(var row in evidence.GetProperty("Cases").EnumerateArray())
        foreach(var strong in new[]{false,true})
        {
            var hits=row.GetProperty("Hits").GetInt32();var rank=row.GetProperty("Rank").GetInt32();var actual=PcGiantPhysicalReference.Build(source,graphics,0,false,strong,hits,rank,Texture,diagnostics:true,reverse:reverse);
            var expected=row.GetProperty("FrameHashes").EnumerateArray().Select(x=>x.GetString()!).ToArray();var expectedSounds=JsonSerializer.Serialize(row.GetProperty("Sounds"));var actualSounds=JsonSerializer.Serialize(actual.Clip.Motion.Cues);
            var first=Enumerable.Range(0,Math.Min(expected.Length,actual.Proof.FrameHashes.Length)).FirstOrDefault(i=>expected[i]!=actual.Proof.FrameHashes[i],-1);
            var passed=expected.Length==actual.Proof.Frames&&first<0&&expectedSounds==actualSounds;
            var comparison=new{Hits=hits,Rank=rank,Strong=strong,Passed=passed,ExpectedFrames=expected.Length,ActualFrames=actual.Proof.Frames,FirstDifferentFrame=first,ExpectedHash=first<0?null:expected[first],ActualHash=first<0?null:actual.Proof.FrameHashes[first],SoundMatch=expectedSounds==actualSounds};comparisons.Add(comparison);
            if(!passed)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);File.WriteAllText(destination+".giant-physical.json",JsonSerializer.Serialize(new{Passed=false,Stage="IndependentOriginalBuilderComparison",Comparisons=comparisons,OriginalCpuExecuted=false},new JsonSerializerOptions{WriteIndented=true}));
                File.WriteAllBytes(destination+".frame0.rgba",actual.Proof.FrameZero!);File.WriteAllText(destination+".frame0.json",JsonSerializer.Serialize(actual.Proof.FrameZeroState,new JsonSerializerOptions{WriteIndented=true}));
                throw new InvalidDataException($"Keyed{(reverse?"6E":"6D")} producer differs from actual builder: hits{hits}/rank{rank}/strong{strong}/frame{first}.");
            }
        }
        var keys=new Dictionary<string,int>();var samples=new Dictionary<int,string[]>();var nativeSamples=new Dictionary<int,string[]>();var contexts=new List<object>();var count=0;
        foreach(var flags in art.MapFlags.Distinct().Order())foreach(var air in new[]{false,true})foreach(var strong in new[]{false,true})foreach(var hits in Enumerable.Range(0,5))foreach(var rank in Enumerable.Range(0,4))
        {
            var built=PcGiantPhysicalReference.Build(source,graphics,flags,air,strong,hits,rank,Texture,reverse:reverse);var key=Hash(JsonSerializer.SerializeToUtf8Bytes(built.Clip));
            if(!keys.TryGetValue(key,out var index)){index=clips.Count;clips.Add(built.Clip);keys.Add(key,index);samples.Add(index,built.Proof.FrameHashes);nativeSamples.Add(index,built.Proof.NativeFrameHashes);}
            var result=hits==0?0:1+rank;var context=PcGiantPhysicalContext.Create(hits,rank,strong);
            tracks.Add(new(reverse?0:17,0,!reverse,air,flags,result,index){Scene=12,Context=context,Target=reverse?17:0});
            contexts.Add(new{Actor=reverse?0:17,Target=reverse?17:0,Enemy=!reverse,Air=air,Flags=(int)flags,Strong=strong,Hits=hits,Rank=rank,Result=result,Scene=12,Context=context,Clip=index,built.Proof.Frames,built.Proof.MaximumSprites});
            if(++count%40==0)Console.WriteLine($"Qualified Oozaru{(reverse?"6E0->17":"6D17->0")}: {count} contexts/{keys.Count} new clips/{added.Count} new images.");
        }
        var expectedCount=art.MapFlags.Distinct().Count()*2*2*5*4;if(count!=expectedCount)throw new InvalidDataException("Incomplete bounded Oozaru physical mappings.");
        bank.Clips=clips.ToArray();bank.Tracks=tracks.ToArray();d.PreviousContentIdentities=d.PreviousContentIdentities.Append(parent.Identity).Distinct().ToArray();
        var native=PcSkillBankCodec.Write(bank.Clips,d.Images);byte[] oldNative;
        using(var zip=ZipFile.OpenRead(previous)){using var input=zip.GetEntry(PcSkillBankCodec.Entry)!.Open();using var bytes=new MemoryStream();input.CopyTo(bytes);oldNative=bytes.ToArray();}
        if(!oldNative.AsSpan(18).SequenceEqual(native.AsSpan(18,oldNative.Length-18)))throw new InvalidDataException("Prior animation payload changed in Oozaru expansion.");
        bank.BinaryBank=new(PcSkillBankCodec.Entry,Hash(native),clips.Count,clips.Select(c=>new PcSkillAudioClock(c.Motion.Frames.Length,c.Motion.Cues)).ToArray());
        var masks=PcImageMaskCodec.Write(d.Images);d.ImageMasks=new(PcImageMaskCodec.Entry,Hash(masks),d.Images.Count);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        using(var zip=ZipFile.Open(destination+".partial",ZipArchiveMode.Create))
        {
            foreach(var image in d.Images){using var output=zip.CreateEntry(image.Entry,CompressionLevel.Fastest).Open();output.Write(added.TryGetValue(image.Id,out var pixels)?pixels:parent.Pixels(image.Id));}
            using(var output=zip.CreateEntry(PcSkillBankCodec.Entry,CompressionLevel.Fastest).Open())output.Write(native);
            using(var output=zip.CreateEntry(PcImageMaskCodec.Entry,CompressionLevel.Fastest).Open())output.Write(masks);
            var retainedClips=bank.Clips;var retainedImages=d.Images;bank.Clips=[];d.Images=retainedImages.Select(i=>i with{Priority=null,Columns=null}).ToList();
            try{using var output=zip.CreateEntry("game.json",CompressionLevel.Fastest).Open();JsonSerializer.Serialize(output,d);}finally{bank.Clips=retainedClips;d.Images=retainedImages;}
        }
        File.Move(destination+".partial",destination);
        File.WriteAllText(destination+".giant-physical.json",JsonSerializer.Serialize(new{Passed=true,ReferenceSha256=Hash(rom),SourceProofSha256=Hash(File.ReadAllBytes(sourceProof)),Comparisons=comparisons,SourceContexts=count,OldClips=oldClips,OldTracks=oldTracks,OldImages=oldImages,NewClips=keys.Count,NewImages=added.Count,OldAnimationPayloadPreserved=true,OwnsAllActiveBackgrounds=true,VisibleArenaRows=127,Strict128RowComparison=true,Contexts=contexts,SourceFrameHashes=samples,NativeFrameHashes=nativeSamples,NativeFrameHashConvention="Source-owned backdrop retained; live arena omitted",OriginalCpuExecuted=false,RuntimeConnected=false,FullGiantPresentationComplete=false,CampaignComplete=false},new JsonSerializerOptions{WriteIndented=true}));
    }
}
