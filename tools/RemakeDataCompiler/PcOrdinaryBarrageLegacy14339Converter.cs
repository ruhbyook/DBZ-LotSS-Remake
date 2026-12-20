using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

// Separate literal-format adapter: modern component-converter validation is
// unchanged. This never manufactures MotionFields or a new source report.
public static class PcOrdinaryBarrageLegacy14339Converter
{
    public static void Upgrade(string reference,string previous,string nativeContext,string sourceProof,string destination)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial")||File.Exists(destination+".ordinary-barrage.json"))throw new IOException("Choose fresh legacy component outputs.");
        string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes));var rom=File.ReadAllBytes(reference);
        if(Hash(rom)!="F5226E5174E8EEE85FF4700A99BE8E35759F41419C97295C73DD33B3CD16010C")throw new InvalidDataException("Reference ROM pin changed.");
        var contextBytes=File.ReadAllBytes(nativeContext);var proofBytes=File.ReadAllBytes(sourceProof);var evidence=PcOrdinaryBarrageLegacy14339Evidence.Open(contextBytes,proofBytes);
        using var parent=new PcContent(previous);var data=parent.Data;var bank=data.BattleArtwork!.Skills!;var clips=bank.Clips.ToList();var oldClips=clips.Count;var oldImages=data.Images.Count;var oldTracks=JsonSerializer.Serialize(bank.Tracks);var source=new OriginalEffectData(rom);var graphics=new OriginalBattleGraphics(rom);
        var added=new Dictionary<string,byte[]>();var known=data.Images.Select(i=>i.Id).ToHashSet(StringComparer.Ordinal);var clipKeys=new Dictionary<string,int>();var comparisons=new List<object>();var contexts=new List<object>();var cues=new HashSet<string>();
        string Texture(byte[] pixels,int size,byte[]? priority)
        {
            using var digest=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);digest.AppendData(pixels);if(priority is not null)digest.AppendData(priority);var id="battle/ordinary-barrage/"+Convert.ToHexString(digest.GetHashAndReset());
            if(known.Add(id)){added.Add(id,pixels);data.Images.Add(new(id,"images/"+id+".rgba",size,priority is null?size:128,0,0,Hash(pixels),priority));}return id;
        }
        foreach(var row in evidence.Rows)
        {
            var rank=row.GetProperty("Rank").GetInt32();var modifier=row.GetProperty("Modifier").GetInt32();var built=PcOrdinaryBarrageReference.Build(source,graphics,evidence.Context,3,1,rank,modifier,Texture);
            var rgba=row.GetProperty("FrameHashes").EnumerateArray().Select(v=>v.GetString()!).ToArray();var geometry=row.GetProperty("DrawGeometryPaletteHashes").EnumerateArray().Select(v=>v.GetString()!).ToArray();var sounds=row.GetProperty("Sounds").Deserialize<PcMotionCue[]>()!;
            var rgbEqual=rgba.SequenceEqual(built.Proof.SourceFrameHashes);var geometryEqual=geometry.SequenceEqual(built.Proof.DrawGeometryPaletteHashes);var cueEqual=sounds.SequenceEqual(built.Clip.Motion.Cues);var passed=row.GetProperty("Frames").GetInt32()==built.Proof.Frames&&rgbEqual&&geometryEqual&&cueEqual;
            comparisons.Add(new{Actor=0,Target=2,Action=3,Map=0,Flags=0,BackgroundIndex=7,Hits=1,Rank=rank,Modifier=modifier,Passed=passed,Frames=built.Proof.Frames,SourceRgbaEqual=rgbEqual,CompleteDrawStateEqual=geometryEqual,CuesEqual=cueEqual,SourceFormat=PcOrdinaryBarrageLegacy14339Evidence.Kind,MotionFieldsProvided=false,MotionFieldsCompared=false,IndependentComponentRastersProvided=false});
            if(!passed)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);File.WriteAllText(destination+".ordinary-barrage.json",JsonSerializer.Serialize(new{Passed=false,Stage="ExactLegacy14339Preflight",SourceComparisons=comparisons,OriginalCpuExecuted=false},new JsonSerializerOptions{WriteIndented=true}));throw new InvalidDataException($"Legacy14339 component comparison refused r{rank}/m{modifier}; no pack emitted.");
            }
            var sha=Hash(JsonSerializer.SerializeToUtf8Bytes(built.Clip));if(!clipKeys.TryGetValue(sha,out var index)){index=clips.Count;clips.Add(built.Clip);clipKeys.Add(sha,index);}cues.Add(PcBattleAudioPlayback.Key(built.Clip.Motion));
            contexts.Add(new{NativeContext=nativeContext,NativeContextSha256=Hash(contextBytes),NativeCheckpointSha256=PcOrdinaryBarrageLegacy14339Evidence.CheckpointSha,SourceProof=sourceProof,SourceProofSha256=Hash(proofBytes),SourceFormat=PcOrdinaryBarrageLegacy14339Evidence.Kind,OriginalSourceRowSha256=Hash(JsonSerializer.SerializeToUtf8Bytes(row)),Actor=0,Target=2,Action=3,Map=0,Flags=0,Air=false,BackgroundIndex=7,Hits=1,Rank=rank,Modifier=modifier,NativeClip=index,FrameHashes=built.Proof.SourceFrameHashes,built.Proof.Components,built.Proof.MaximumNonbodySprites,built.Proof.CompleteActorSpritesBaked,built.Proof.CompleteArenaImagesBaked,SourceEqual=true,MotionFieldsProvided=false,NativeCompositionAcceptancePending=true});
        }
        if(contexts.Count!=7)throw new InvalidDataException("Incomplete legacy7 output.");bank.Clips=clips.ToArray();if(JsonSerializer.Serialize(bank.Tracks)!=oldTracks)throw new InvalidDataException("Existing owner tracks changed.");data.PreviousContentIdentities=data.PreviousContentIdentities.Append(parent.Identity).Distinct().ToArray();
        var bytes=PcSkillBankCodec.Write(bank.Clips,data.Images);using var priorZip=ZipFile.OpenRead(previous);using var priorStream=priorZip.GetEntry(PcSkillBankCodec.Entry)!.Open();using var memory=new MemoryStream();priorStream.CopyTo(memory);var oldBytes=memory.ToArray();if(!oldBytes.AsSpan(18).SequenceEqual(bytes.AsSpan(18,oldBytes.Length-18)))throw new InvalidDataException("Old animation bytes changed.");
        bank.BinaryBank=new(PcSkillBankCodec.Entry,Hash(bytes),clips.Count,clips.Select(c=>new PcSkillAudioClock(c.Motion.Frames.Length,c.Motion.Cues)).ToArray());var masks=PcImageMaskCodec.Write(data.Images);data.ImageMasks=new(PcImageMaskCodec.Entry,Hash(masks),data.Images.Count);Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        using(var zip=ZipFile.Open(destination+".partial",ZipArchiveMode.Create))
        {
            foreach(var entry in priorZip.Entries){if(entry.FullName is "game.json"||entry.FullName==PcSkillBankCodec.Entry||entry.FullName==PcImageMaskCodec.Entry)continue;using var input=entry.Open();using var output=zip.CreateEntry(entry.FullName,CompressionLevel.Fastest).Open();input.CopyTo(output);}
            foreach(var(id,pixels)in added){using var output=zip.CreateEntry("images/"+id+".rgba",CompressionLevel.Fastest).Open();output.Write(pixels);}using(var output=zip.CreateEntry(PcSkillBankCodec.Entry,CompressionLevel.Fastest).Open())output.Write(bytes);using(var output=zip.CreateEntry(PcImageMaskCodec.Entry,CompressionLevel.Fastest).Open())output.Write(masks);
            var fullClips=bank.Clips;var fullImages=data.Images;bank.Clips=[];data.Images=fullImages.Select(i=>i with{Priority=null,Columns=null}).ToList();try{using var output=zip.CreateEntry("game.json",CompressionLevel.Fastest).Open();JsonSerializer.Serialize(output,data);}finally{bank.Clips=fullClips;data.Images=fullImages;}
        }
        File.Move(destination+".partial",destination);File.WriteAllText(destination+".ordinary-barrage.json",JsonSerializer.Serialize(new{Passed=true,ParentSha256=Hash(File.ReadAllBytes(previous)),ContentSha256=Hash(File.ReadAllBytes(destination)),SourceFormat=PcOrdinaryBarrageLegacy14339Evidence.Kind,SourceProofSha256=Hash(proofBytes),NativeContextSha256=Hash(contextBytes),SourceComparisons=comparisons,Contexts=contexts,OldClips=oldClips,NewClips=clipKeys.Count,OldImages=oldImages,NewImages=added.Count,FiniteCueKeys=cues.Order().ToArray(),ActualTracksAdded=0,ExistingOwnerTracksUnchanged=true,OldAnimationPayloadPreserved=true,CompleteActorSpritesBaked=0,CompleteArenaImagesBaked=0,MotionFieldsProvided=false,RuntimeOwnerConnected=false,NativeCompositionAcceptancePending=true,NewRetainedSourceRenders=0,OriginalCpuExecuted=false,FullOrdinaryBarrageComplete=false},new JsonSerializerOptions{WriteIndented=true}));
    }
}
