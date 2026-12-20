using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;

public static class PcCopyPresentationConverter
{
    // eventResultKey is deliberately supplied AFTER probe review; no guessed
    // source result/profile, duration, morph frame or sound clock is embedded.
    public static void Upgrade(string reference,string previous,string fixturesPath,string sourceProof,string destination,int eventResultKey)
    {
        const int scene=19; // Reserved by root; shared schema seams still required.
        if(eventResultKey!=PcCopyPresentationContext.Result)throw new ArgumentException("Choose the reviewed non-miss Copy event key.");
        if(File.Exists(destination)||File.Exists(destination+".partial")||File.Exists(destination+".copy-presentation.json"))throw new IOException("Choose fresh Copy media outputs.");
        var bytes=File.ReadAllBytes(reference);if(Hash(bytes)!="F5226E5174E8EEE85FF4700A99BE8E35759F41419C97295C73DD33B3CD16010C")throw new InvalidDataException("Unexpected Copy cartridge.");
        var fixtureBytes=File.ReadAllBytes(fixturesPath);var fixtures=JsonSerializer.Deserialize<PcCopyPresentationSourceProbe.Fixture[]>(fixtureBytes)??throw new InvalidDataException("Missing native Copy fixtures.");
        using var proof=JsonDocument.Parse(File.ReadAllBytes(sourceProof));var evidence=proof.RootElement;
        if(!evidence.GetProperty("Passed").GetBoolean()||evidence.GetProperty("ReferenceSha256").GetString()!=Hash(bytes)||evidence.GetProperty("FixtureSha256").GetString()!=Hash(fixtureBytes))throw new InvalidDataException("Copy requires its independent matching source proof.");
        using var parent=new PcContent(previous);var d=parent.Data;var bank=d.BattleArtwork?.Skills??throw new InvalidDataException("Copy requires native skill artwork.");
        if(bank.Tracks.Any(t=>t.Scene==scene))throw new InvalidDataException("Parent already owns Copy Scene19.");
        var source=new OriginalEffectData(bytes);var graphics=new OriginalBattleGraphics(bytes);
        var clips=bank.Clips.ToList();var tracks=bank.Tracks.ToList();var oldClips=clips.Count;var oldTracks=tracks.Count;var oldImages=d.Images.Count;
        var added=new Dictionary<string,byte[]>();var known=d.Images.Select(i=>i.Id).ToHashSet(StringComparer.Ordinal);
        string Texture(byte[] pixels,int size,byte[]? depth)
        {
            using var h=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);h.AppendData(pixels);if(depth is not null)h.AppendData(depth);
            var id="battle/copy/"+Convert.ToHexString(h.GetHashAndReset());
            if(known.Add(id)){added.Add(id,pixels);d.Images.Add(new(id,"images/"+id+".rgba",size,depth is null?size:128,0,0,Hash(pixels),depth));}
            return id;
        }
        var keys=new Dictionary<string,int>();var contexts=new List<object>();var comparisons=new List<object>();
        var existing=new Dictionary<(int,int,int,int),(int Clip,string Hash)>();
        foreach(var f in fixtures)
        {
            if(d.BattleArtwork.MapFlags[f.Map]!=f.MapFlags||Hash(parent.Pixels(d.BattleArtwork.Backgrounds[f.Background]))!=f.NativeVenueSha256)
                throw new InvalidDataException("Actual Copy venue changed from its native fixture.");
            var expected=evidence.GetProperty("Rows").EnumerateArray().Single(v=>v.GetProperty("Name").GetString()==f.Name);
            var actual=PcCopyPresentationReference.Build(source,graphics,f,Texture);
            var hashes=expected.GetProperty("FrameStates").EnumerateArray().Select(v=>v.GetProperty("ArenaHash").GetString()!).ToArray();
            var cueMatch=JsonSerializer.Serialize(actual.Clip.Motion.Cues)==JsonSerializer.Serialize(expected.GetProperty("Sounds"));
            var frameMatch=hashes.SequenceEqual(actual.Proof.FrameHashes)&&actual.Proof.FrameHashes.SequenceEqual(actual.Proof.NativeFrameHashes);
            var morphMatch=actual.Proof.MorphCommandAfterFrame==expected.GetProperty("MorphCommandAfterFrame").GetInt32()&&actual.Proof.FirstDrawOfCopiedBody==expected.GetProperty("FirstDrawOfCopiedBody").GetInt32();
            comparisons.Add(new{f.Name,Passed=frameMatch&&cueMatch&&morphMatch,Frames=actual.Proof.Frames,FrameMatch=frameMatch,CueMatch=cueMatch,MorphMatch=morphMatch});
            if(!frameMatch||!cueMatch||!morphMatch)throw new InvalidDataException("Independent Copy projection differs from actual-venue source proof: "+f.Name);
            var key=Hash(JsonSerializer.SerializeToUtf8Bytes(actual.Clip));
            if(!keys.TryGetValue(key,out var index)){index=clips.Count;clips.Add(actual.Clip);keys.Add(key,index);}
            var copied=f.Expected.CardId;var target=f.Enemies[f.SelectedEnemy].CardId;var context=copied|(f.Background<<7);
            if(!PcCopyPresentationContext.Valid(5,target,false,f.Air,f.MapFlags,64,eventResultKey,context)||actual.Proof.Frames!=350||actual.Proof.MorphCommandAfterFrame!=228||actual.Proof.FirstDrawOfCopiedBody!=229)throw new InvalidDataException("Copy source output differs from its reviewed Scene19 profile.");
            var trackKey=(copied,(int)target,f.Background,f.MapFlags);
            if(existing.TryGetValue(trackKey,out var retained))
            {if(retained.Hash!=key)throw new InvalidDataException("Actual-compatible Copy latch changes one track's pixels/clock/cues.");continue;}
            existing.Add(trackKey,(index,key));tracks.Add(new(5,64,false,false,f.MapFlags,eventResultKey,index){Scene=scene,Context=context,Target=target});
            contexts.Add(new{CopiedIdentity=copied,Target=target,f.Map,f.MapFlags,f.Background,Context=context,EventResult=eventResultKey,Clip=index,actual.Proof.Frames,actual.Proof.MorphCommandAfterFrame,actual.Proof.FirstDrawOfCopiedBody,actual.Proof.InitialBackdrop,Cues=actual.Clip.Motion.Cues});
        }
        bank.Clips=clips.ToArray();bank.Tracks=tracks.ToArray();d.PreviousContentIdentities=d.PreviousContentIdentities.Append(parent.Identity).Distinct().ToArray();
        var native=PcSkillBankCodec.Write(bank.Clips,d.Images);byte[] oldNative;
        using(var zip=ZipFile.OpenRead(previous)){using var input=zip.GetEntry(PcSkillBankCodec.Entry)!.Open();using var stream=new MemoryStream();input.CopyTo(stream);oldNative=stream.ToArray();}
        if(!oldNative.AsSpan(18).SequenceEqual(native.AsSpan(18,oldNative.Length-18)))throw new InvalidDataException("Previous native animation payload changed during Copy expansion.");
        bank.BinaryBank=new(PcSkillBankCodec.Entry,Hash(native),clips.Count,clips.Select(c=>new PcSkillAudioClock(c.Motion.Frames.Length,c.Motion.Cues)).ToArray());
        var masks=PcImageMaskCodec.Write(d.Images);d.ImageMasks=new(PcImageMaskCodec.Entry,Hash(masks),d.Images.Count);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        using(var zip=ZipFile.Open(destination+".partial",ZipArchiveMode.Create))
        {
            foreach(var image in d.Images){using var output=zip.CreateEntry(image.Entry,CompressionLevel.Fastest).Open();output.Write(added.TryGetValue(image.Id,out var b)?b:parent.Pixels(image.Id));}
            using(var output=zip.CreateEntry(PcSkillBankCodec.Entry,CompressionLevel.Fastest).Open())output.Write(native);
            using(var output=zip.CreateEntry(PcImageMaskCodec.Entry,CompressionLevel.Fastest).Open())output.Write(masks);
            var retainedClips=bank.Clips;var retainedImages=d.Images;bank.Clips=[];d.Images=retainedImages.Select(i=>i with{Priority=null,Columns=null}).ToList();
            try{using var output=zip.CreateEntry("game.json",CompressionLevel.Fastest).Open();JsonSerializer.Serialize(output,d);}finally{bank.Clips=retainedClips;d.Images=retainedImages;}
        }
        File.Move(destination+".partial",destination);
        File.WriteAllText(destination+".copy-presentation.json",JsonSerializer.Serialize(new{Passed=true,Scene=scene,ReferenceSha256=Hash(bytes),FixtureSha256=Hash(fixtureBytes),SourceProofSha256=Hash(File.ReadAllBytes(sourceProof)),ParentIdentity=parent.Identity,OldClips=oldClips,OldTracks=oldTracks,OldImages=oldImages,NewClips=keys.Count,NewImages=added.Count,Comparisons=comparisons,Contexts=contexts,PreviousNativePayloadPreserved=true,IndependentSourceHashComparison=true,RuntimeConnected=false,SourceCpuExecuted=false,CampaignComplete=false},new JsonSerializerOptions{WriteIndented=true}));
    }
    private static string Hash(byte[] b)=>Convert.ToHexString(SHA256.HashData(b));
}
