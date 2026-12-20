using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

// First proof stage only: append unused resolved component clips. All existing
// owner tracks, saved selectors, pictures and animation payload stay unchanged.
public static class PcTimeFreezeComponentConverter
{
    // inputs={Inputs:[{NativeContext:path,SourceProof:path},...]}; source probes
    // are separate immutable inputs for each real native body/venue context.
    public static void Upgrade(string reference,string previous,string nativeContext,string sourceProof,string destination)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial")||File.Exists(destination+".time-freeze-components.json"))throw new IOException("Choose fresh Time Freeze component outputs.");
        string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes));
        var rom=File.ReadAllBytes(reference);if(Hash(rom)!="F5226E5174E8EEE85FF4700A99BE8E35759F41419C97295C73DD33B3CD16010C")throw new InvalidDataException("Reference input changed.");
        var requests=new[]{(NativeContext:nativeContext,SourceProof:sourceProof)};
        using var parent=new PcContent(previous);var data=parent.Data;var bank=data.BattleArtwork!.Skills!;var clips=bank.Clips.ToList();var oldClips=clips.Count;var oldImages=data.Images.Count;var oldTracks=JsonSerializer.Serialize(bank.Tracks);
        var source=new OriginalEffectData(rom);var graphics=new OriginalBattleGraphics(rom);var added=new Dictionary<string,byte[]>();var known=data.Images.Select(i=>i.Id).ToHashSet(StringComparer.Ordinal);var clipKeys=new Dictionary<string,int>();var comparisons=new List<object>();var contexts=new List<object>();var cueKeys=new HashSet<string>();
        string Texture(byte[] pixels,int size,byte[]? priority)
        {
            using var digest=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);digest.AppendData(pixels);if(priority is not null)digest.AppendData(priority);var id="battle/resolved-skills/"+Convert.ToHexString(digest.GetHashAndReset());
            if(known.Add(id)){added.Add(id,pixels);data.Images.Add(new(id,"images/"+id+".rgba",size,priority is null?size:128,0,0,Hash(pixels),priority));}return id;
        }
        void ReportFailure(string stage)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);File.WriteAllText(destination+".time-freeze-components.json",JsonSerializer.Serialize(new{Passed=false,Stage=stage,SourceComparisons=comparisons,ActualTracksAdded=0,RuntimeOwnerConnected=false,OriginalCpuExecuted=false},new JsonSerializerOptions{WriteIndented=true}));
        }
        foreach(var request in requests)
        {
            var contextPath=request.NativeContext;var proofPath=request.SourceProof;var contextBytes=File.ReadAllBytes(contextPath);var proofBytes=File.ReadAllBytes(proofPath);
            using var nativeDocument=JsonDocument.Parse(contextBytes);var native=nativeDocument.RootElement;using var sourceDocument=JsonDocument.Parse(proofBytes);var proof=sourceDocument.RootElement;
            if(!proof.GetProperty("Passed").GetBoolean()||proof.GetProperty("OriginalCpuExecuted").GetBoolean()||proof.GetProperty("NativeLibraryCalls").GetInt32()!=0||
                proof.GetProperty("NativeContextSha256").GetString()!=Hash(contextBytes)||proof.GetProperty("ReferenceSha256").GetString()!=Hash(rom)||
                proof.GetProperty("ReferenceAssemblySha256").GetString()!="1B2380B964A501BFA0EA66998CB21C6A027E1B76B3237AE276F4CBB375E2F953"||proof.GetProperty("ReferenceCoreSha256").GetString()!="533A1603FFBC8D9FFA25893B980EDA6D56A55D03095100ED99F4EADBB5587D85"||
                !proof.GetProperty("OrdinaryTier5Unconditional").GetBoolean()||proof.GetProperty("RawFlow14C7").GetInt32()!=0||proof.GetProperty("DeterministicRepeats").GetInt32()<2||!proof.GetProperty("StatusApplicationAfterMovie").GetBoolean()||!proof.GetProperty("ActualObservedProfileIncluded").GetBoolean()||proof.GetProperty("SourceCases").GetInt32()!=5||Hash(proofBytes)!="F51C7477F18F6417DF02611701D68E865E5BE13F980DAD5B05023BB2323FA47A"||Hash(contextBytes)!="83D90FDB3B7A8C717C4AB1A2126545DC598F1789CF00F4B6830BAB2E4C95086F")throw new InvalidDataException("Expected exact independent actual Guldo Time Freeze source proof.");
            var checkpoint=native.GetProperty("NativeCheckpoint").GetString()!;var checkpointHash=Hash(File.ReadAllBytes(checkpoint));if(checkpointHash!=native.GetProperty("NativeCheckpointSha256").GetString()||checkpointHash!=proof.GetProperty("NativeCheckpointSha256").GetString())throw new InvalidDataException("Native selected-record checkpoint changed.");
            var context=proof.GetProperty("NormalizedContext");var actor=proof.GetProperty("Actor").GetInt32();var target=proof.GetProperty("Target").GetInt32();var action=proof.GetProperty("Action").GetInt32();var map=proof.GetProperty("Map").GetInt32();var flags=proof.GetProperty("Flags").GetInt32();var arena=context.GetProperty("BackgroundIndex").GetInt32();
            foreach(var row in proof.GetProperty("Cases").EnumerateArray())
            {
                var hits=row.GetProperty("Hits").GetInt32();var rank=row.GetProperty("Rank").GetInt32();var modifier=row.GetProperty("Modifier").GetInt32();var latch=row.GetProperty("Latch").GetInt32();var damage=row.GetProperty("Damage24").GetInt32();PcTimeFreezeReference.ValidateInput(context,hits,rank,modifier,latch,damage);
                if(row.GetProperty("Actor").GetInt32()!=actor||row.GetProperty("Target").GetInt32()!=target||row.GetProperty("Action").GetInt32()!=action||row.GetProperty("Map").GetInt32()!=map||row.GetProperty("Flags").GetInt32()!=flags||
                    row.GetProperty("BackgroundIndex").GetInt32()!=arena||row.GetProperty("Flow14C7").GetInt32()!=0||!row.GetProperty("EnemyCast").GetBoolean()||row.GetProperty("Side14C2").GetInt32()!=1||row.GetProperty("Air").GetBoolean()||row.GetProperty("GroupedCast").GetBoolean()||!row.GetProperty("CompleteOam").GetBoolean()||!row.GetProperty("OpaqueSourceArena").GetBoolean())throw new InvalidDataException("Changed independent selected-body/venue profile.");
                (PcSkillClip Clip,PcResolvedSkillComponentReference.Evidence Proof) built;
                try{built=PcTimeFreezeReference.Build(source,graphics,context,hits,rank,modifier,latch,damage,Texture);}
                catch(Exception ex)when(ex is InvalidDataException or NotSupportedException){comparisons.Add(new{Actor=actor,Target=target,Action=action,Hits=hits,Rank=rank,Modifier=modifier,Latch=latch,Damage24=damage,Passed=false,Reason=ex.Message});ReportFailure("UnrepresentableComponent");throw;}
                var expected=row.GetProperty("FrameHashes").EnumerateArray().Select(x=>x.GetString()!).ToArray();var geometry=row.GetProperty("DrawGeometryPaletteHashes").EnumerateArray().Select(x=>x.GetString()!).ToArray();var cues=row.GetProperty("Sounds").Deserialize<PcMotionCue[]>()!;var expectedMotion=row.GetProperty("MotionFields").Deserialize<PcMotionFrame[]>()!;
                var rgbaEqual=expected.SequenceEqual(built.Proof.SourceFrameHashes);var drawEqual=geometry.SequenceEqual(built.Proof.DrawGeometryPaletteHashes);var motionEqual=expectedMotion.SequenceEqual(built.Clip.Motion.Frames);var cuesEqual=cues.SequenceEqual(built.Clip.Motion.Cues);var passed=row.GetProperty("Frames").GetInt32()==built.Proof.Frames&&rgbaEqual&&drawEqual&&motionEqual&&cuesEqual;
                var first=Enumerable.Range(0,Math.Min(expected.Length,built.Proof.SourceFrameHashes.Length)).FirstOrDefault(i=>expected[i]!=built.Proof.SourceFrameHashes[i],-1);
                comparisons.Add(new{Actor=actor,Target=target,Action=action,Map=map,Flags=flags,BackgroundIndex=arena,Hits=hits,Rank=rank,Modifier=modifier,Latch=latch,Damage24=damage,Passed=passed,Frames=built.Proof.Frames,FirstDifferentFrame=first,SourceRgbaEqual=rgbaEqual,CompleteDrawStateEqual=drawEqual,MotionFieldsEqual=motionEqual,CuesEqual=cuesEqual});
                if(!passed){ReportFailure("IndependentSourcePreflight");throw new InvalidDataException($"Split Time Freeze differs from independent source actor{actor}/target{target}/h{hits}/r{rank}/m{modifier}; no pack emitted.");}
                var key=Hash(JsonSerializer.SerializeToUtf8Bytes(built.Clip));if(!clipKeys.TryGetValue(key,out var index)){index=clips.Count;clips.Add(built.Clip);clipKeys.Add(key,index);}cueKeys.Add(PcBattleAudioPlayback.Key(built.Clip.Motion));
                contexts.Add(new{NativeContext=contextPath,NativeContextSha256=Hash(contextBytes),NativeCheckpointSha256=checkpointHash,SourceProof=proofPath,SourceProofSha256=Hash(proofBytes),Actor=actor,Target=target,Action=action,Map=map,Flags=flags,Air=false,BackgroundIndex=arena,Enemy=true,Hits=hits,Rank=rank,Modifier=modifier,Latch=latch,Damage24=damage,Frames=built.Proof.Frames,NativeClip=index,FrameHashes=built.Proof.SourceFrameHashes,built.Proof.Components,built.Proof.MaximumNonbodySprites,built.Proof.CompleteActorSpritesBaked,built.Proof.CompleteArenaImagesBaked,SourceEqual=true});
            }
        }
        if(contexts.Count!=5||clipKeys.Count!=1||clips[^1].Motion.Frames.Length!=173||!clips[^1].Motion.Cues.SequenceEqual(new[]{new PcMotionCue(8,24)}))throw new InvalidDataException("Time Freeze component profiles changed their qualified finite shared clock/cue.");bank.Clips=clips.ToArray();if(JsonSerializer.Serialize(bank.Tracks)!=oldTracks)throw new InvalidDataException("Existing owner tracks changed.");
        data.PreviousContentIdentities=data.PreviousContentIdentities.Append(parent.Identity).Distinct().ToArray();var nativeBytes=PcSkillBankCodec.Write(bank.Clips,data.Images);
        using var previousZip=ZipFile.OpenRead(previous);using var priorStream=previousZip.GetEntry(PcSkillBankCodec.Entry)!.Open();using var memory=new MemoryStream();priorStream.CopyTo(memory);var oldNative=memory.ToArray();if(!oldNative.AsSpan(18).SequenceEqual(nativeBytes.AsSpan(18,oldNative.Length-18)))throw new InvalidDataException("Existing animation payload changed.");
        bank.BinaryBank=new(PcSkillBankCodec.Entry,Hash(nativeBytes),clips.Count,clips.Select(c=>new PcSkillAudioClock(c.Motion.Frames.Length,c.Motion.Cues)).ToArray());var masks=PcImageMaskCodec.Write(data.Images);data.ImageMasks=new(PcImageMaskCodec.Entry,Hash(masks),data.Images.Count);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);var preserved=0;
        using(var output=ZipFile.Open(destination+".partial",ZipArchiveMode.Create))
        {
            foreach(var entry in previousZip.Entries){if(entry.FullName is "game.json"||entry.FullName==PcSkillBankCodec.Entry||entry.FullName==PcImageMaskCodec.Entry)continue;using var input=entry.Open();using var copy=output.CreateEntry(entry.FullName,CompressionLevel.Fastest).Open();input.CopyTo(copy);preserved++;}
            foreach(var(id,pixels)in added){using var outputImage=output.CreateEntry("images/"+id+".rgba",CompressionLevel.Fastest).Open();outputImage.Write(pixels);}
            using(var entry=output.CreateEntry(PcSkillBankCodec.Entry,CompressionLevel.Fastest).Open())entry.Write(nativeBytes);using(var entry=output.CreateEntry(PcImageMaskCodec.Entry,CompressionLevel.Fastest).Open())entry.Write(masks);
            var fullClips=bank.Clips;var fullImages=data.Images;bank.Clips=[];data.Images=fullImages.Select(i=>i with{Priority=null,Columns=null}).ToList();try{using var entry=output.CreateEntry("game.json",CompressionLevel.Fastest).Open();JsonSerializer.Serialize(entry,data);}finally{bank.Clips=fullClips;data.Images=fullImages;}
        }
        File.Move(destination+".partial",destination);File.WriteAllText(destination+".time-freeze-components.json",JsonSerializer.Serialize(new{Passed=true,ParentSha256=Hash(File.ReadAllBytes(previous)),ContentSha256=Hash(File.ReadAllBytes(destination)),NativeContext=nativeContext,NativeContextSha256=Hash(File.ReadAllBytes(nativeContext)),SourceProof=sourceProof,SourceProofSha256=Hash(File.ReadAllBytes(sourceProof)),OldClips=oldClips,NewClips=clipKeys.Count,OldImages=oldImages,NewImages=added.Count,PreservedOtherEntries=preserved,SourceComparisons=comparisons,Contexts=contexts,FiniteCueKeys=cueKeys.Order().ToArray(),ActualTracksAdded=0,ExistingOwnerTracksUnchanged=true,OldAnimationPayloadPreserved=true,CompleteActorSpritesBaked=0,CompleteArenaImagesBaked=0,RuntimeOwnerConnected=false,NativeCompositionAcceptancePending=true,OriginalCpuExecuted=false,SourceOutcomeDomainOnly=true,Scene21TrackNotYetPublished=true,FullStatusPresentationComplete=false},new JsonSerializerOptions{WriteIndented=true}));
    }
}
