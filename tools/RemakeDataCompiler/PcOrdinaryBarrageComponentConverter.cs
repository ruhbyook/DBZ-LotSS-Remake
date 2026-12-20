using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

// First proof stage only: append unused resolved component clips. All existing
// owner tracks, saved selectors, pictures and animation payload stay unchanged.
public static class PcOrdinaryBarrageComponentConverter
{
    // inputs={Inputs:[{NativeContext:path,SourceProof:path},...]}; source probes
    // are separate immutable inputs for each real native body/venue context.
    public static void Upgrade(string reference,string previous,string inputs,string destination)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial")||File.Exists(destination+".ordinary-barrage.json"))throw new IOException("Choose fresh ordinary-barrage component outputs.");
        string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes));
        var rom=File.ReadAllBytes(reference);if(Hash(rom)!="F5226E5174E8EEE85FF4700A99BE8E35759F41419C97295C73DD33B3CD16010C")throw new InvalidDataException("Reference input changed.");
        using var inputDocument=JsonDocument.Parse(File.ReadAllBytes(inputs));var requests=inputDocument.RootElement.GetProperty("Inputs").EnumerateArray().ToArray();if(requests.Length is <1 or >3)throw new InvalidDataException("Provide the bounded real native input contexts.");
        using var parent=new PcContent(previous);var data=parent.Data;var bank=data.BattleArtwork!.Skills!;var clips=bank.Clips.ToList();var oldClips=clips.Count;var oldImages=data.Images.Count;var oldTracks=JsonSerializer.Serialize(bank.Tracks);
        var source=new OriginalEffectData(rom);var graphics=new OriginalBattleGraphics(rom);var added=new Dictionary<string,byte[]>();var known=data.Images.Select(i=>i.Id).ToHashSet(StringComparer.Ordinal);var clipKeys=new Dictionary<string,int>();var comparisons=new List<object>();var contexts=new List<object>();var cueKeys=new HashSet<string>();
        string Texture(byte[] pixels,int size,byte[]? priority)
        {
            using var digest=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);digest.AppendData(pixels);if(priority is not null)digest.AppendData(priority);var id="battle/ordinary-barrage/"+Convert.ToHexString(digest.GetHashAndReset());
            if(known.Add(id)){added.Add(id,pixels);data.Images.Add(new(id,"images/"+id+".rgba",size,priority is null?size:128,0,0,Hash(pixels),priority));}return id;
        }
        void ReportFailure(string stage)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);File.WriteAllText(destination+".ordinary-barrage.json",JsonSerializer.Serialize(new{Passed=false,Stage=stage,SourceComparisons=comparisons,ActualTracksAdded=0,RuntimeOwnerConnected=false,OriginalCpuExecuted=false},new JsonSerializerOptions{WriteIndented=true}));
        }
        foreach(var request in requests)
        {
            var contextPath=request.GetProperty("NativeContext").GetString()!;var proofPath=request.GetProperty("SourceProof").GetString()!;var contextBytes=File.ReadAllBytes(contextPath);var proofBytes=File.ReadAllBytes(proofPath);
            using var nativeDocument=JsonDocument.Parse(contextBytes);var native=nativeDocument.RootElement;using var sourceDocument=JsonDocument.Parse(proofBytes);var proof=sourceDocument.RootElement;
            if(!proof.GetProperty("Passed").GetBoolean()||proof.GetProperty("OriginalCpuExecuted").GetBoolean()||proof.GetProperty("NativeLibraryCalls").GetInt32()!=0||
                proof.GetProperty("NativeContextSha256").GetString()!=Hash(contextBytes)||proof.GetProperty("ReferenceSha256").GetString()!=Hash(rom)||
                proof.GetProperty("ReferenceAssemblySha256").GetString()!="1B2380B964A501BFA0EA66998CB21C6A027E1B76B3237AE276F4CBB375E2F953"||proof.GetProperty("ReferenceCoreSha256").GetString()!="533A1603FFBC8D9FFA25893B980EDA6D56A55D03095100ED99F4EADBB5587D85"||
                !proof.GetProperty("OrdinaryTier5Unconditional").GetBoolean()||proof.GetProperty("RawFlow14C7").GetInt32()!=2||proof.GetProperty("DeterministicRepeats").GetInt32()<1)throw new InvalidDataException("Expected independent ordinary chosen-barrage source proof.");
            var checkpoint=native.GetProperty("NativeCheckpoint").GetString()!;var checkpointHash=Hash(File.ReadAllBytes(checkpoint));if(checkpointHash!=native.GetProperty("NativeCheckpointSha256").GetString()||checkpointHash!=proof.GetProperty("NativeCheckpointSha256").GetString())throw new InvalidDataException("Native selected-record checkpoint changed.");
            var context=proof.GetProperty("NormalizedContext");var actor=proof.GetProperty("Actor").GetInt32();var target=proof.GetProperty("Target").GetInt32();var action=proof.GetProperty("Action").GetInt32();var map=proof.GetProperty("Map").GetInt32();var flags=proof.GetProperty("Flags").GetInt32();var arena=context.GetProperty("BackgroundIndex").GetInt32();
            foreach(var row in proof.GetProperty("Cases").EnumerateArray())
            {
                var hits=row.GetProperty("Hits").GetInt32();var rank=row.GetProperty("Rank").GetInt32();var modifier=row.GetProperty("Modifier").GetInt32();PcOrdinaryBarrageReference.ValidateInput(context,action,hits,rank,modifier);
                if(row.GetProperty("Actor").GetInt32()!=actor||row.GetProperty("Target").GetInt32()!=target||row.GetProperty("Action").GetInt32()!=action||row.GetProperty("Map").GetInt32()!=map||row.GetProperty("Flags").GetInt32()!=flags||
                    row.GetProperty("BackgroundIndex").GetInt32()!=arena||row.GetProperty("Flow14C7").GetInt32()!=2||row.GetProperty("Air").GetBoolean()||row.GetProperty("GroupedCast").GetBoolean()||!row.GetProperty("CompleteOam").GetBoolean()||!row.GetProperty("OpaqueSourceArena").GetBoolean())throw new InvalidDataException("Changed independent selected-body/venue profile.");
                (PcSkillClip Clip,PcOrdinaryBarrageReference.Evidence Proof) built;
                try{built=PcOrdinaryBarrageReference.Build(source,graphics,context,action,hits,rank,modifier,Texture);}
                catch(Exception ex)when(ex is InvalidDataException or NotSupportedException){comparisons.Add(new{Actor=actor,Target=target,Action=action,Hits=hits,Rank=rank,Modifier=modifier,Passed=false,Reason=ex.Message});ReportFailure("UnrepresentableComponent");throw;}
                var expected=row.GetProperty("FrameHashes").EnumerateArray().Select(x=>x.GetString()!).ToArray();var geometry=row.GetProperty("DrawGeometryPaletteHashes").EnumerateArray().Select(x=>x.GetString()!).ToArray();var cues=row.GetProperty("Sounds").Deserialize<PcMotionCue[]>()!;var expectedMotion=row.GetProperty("MotionFields").Deserialize<PcMotionFrame[]>()!;
                var rgbaEqual=expected.SequenceEqual(built.Proof.SourceFrameHashes);var drawEqual=geometry.SequenceEqual(built.Proof.DrawGeometryPaletteHashes);var motionEqual=expectedMotion.SequenceEqual(built.Clip.Motion.Frames);var cuesEqual=cues.SequenceEqual(built.Clip.Motion.Cues);var passed=row.GetProperty("Frames").GetInt32()==built.Proof.Frames&&rgbaEqual&&drawEqual&&motionEqual&&cuesEqual;
                var first=Enumerable.Range(0,Math.Min(expected.Length,built.Proof.SourceFrameHashes.Length)).FirstOrDefault(i=>expected[i]!=built.Proof.SourceFrameHashes[i],-1);
                comparisons.Add(new{Actor=actor,Target=target,Action=action,Map=map,Flags=flags,BackgroundIndex=arena,Hits=hits,Rank=rank,Modifier=modifier,Passed=passed,Frames=built.Proof.Frames,FirstDifferentFrame=first,SourceRgbaEqual=rgbaEqual,CompleteDrawStateEqual=drawEqual,MotionFieldsEqual=motionEqual,CuesEqual=cuesEqual});
                if(!passed){ReportFailure("IndependentSourcePreflight");throw new InvalidDataException($"Split ordinary barrage differs from independent source actor{actor}/target{target}/h{hits}/r{rank}/m{modifier}; no pack emitted.");}
                var key=Hash(JsonSerializer.SerializeToUtf8Bytes(built.Clip));if(!clipKeys.TryGetValue(key,out var index)){index=clips.Count;clips.Add(built.Clip);clipKeys.Add(key,index);}cueKeys.Add(PcBattleAudioPlayback.Key(built.Clip.Motion));
                contexts.Add(new{NativeContext=contextPath,NativeContextSha256=Hash(contextBytes),NativeCheckpointSha256=checkpointHash,SourceProof=proofPath,SourceProofSha256=Hash(proofBytes),Actor=actor,Target=target,Action=action,Map=map,Flags=flags,Air=false,BackgroundIndex=arena,Hits=hits,Rank=rank,Modifier=modifier,NativeClip=index,FrameHashes=built.Proof.SourceFrameHashes,built.Proof.Components,built.Proof.MaximumNonbodySprites,built.Proof.CompleteActorSpritesBaked,built.Proof.CompleteArenaImagesBaked,SourceEqual=true});
            }
        }
        if(contexts.Count==0)throw new InvalidDataException("No source-proven component profile.");bank.Clips=clips.ToArray();if(JsonSerializer.Serialize(bank.Tracks)!=oldTracks)throw new InvalidDataException("Existing owner tracks changed.");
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
        File.Move(destination+".partial",destination);File.WriteAllText(destination+".ordinary-barrage.json",JsonSerializer.Serialize(new{Passed=true,ParentSha256=Hash(File.ReadAllBytes(previous)),ContentSha256=Hash(File.ReadAllBytes(destination)),InputManifestSha256=Hash(File.ReadAllBytes(inputs)),OldClips=oldClips,NewClips=clipKeys.Count,OldImages=oldImages,NewImages=added.Count,PreservedOtherEntries=preserved,SourceComparisons=comparisons,Contexts=contexts,FiniteCueKeys=cueKeys.Order().ToArray(),ActualTracksAdded=0,ExistingOwnerTracksUnchanged=true,OldAnimationPayloadPreserved=true,CompleteActorSpritesBaked=0,CompleteArenaImagesBaked=0,RuntimeOwnerConnected=false,NativeCompositionAcceptancePending=true,OriginalCpuExecuted=false,FullOrdinaryBarrageComplete=false},new JsonSerializerOptions{WriteIndented=true}));
    }
}
