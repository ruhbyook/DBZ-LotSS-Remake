using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

public static class PcNormalMenuSkillConverter
{
    public static void Upgrade(string reference,string previous,string nativeContext,string sourceProof,string destination)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial")||File.Exists(destination+".normal-menu.json"))throw new IOException("Choose fresh normal-menu outputs.");
        string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes));
        var rom=File.ReadAllBytes(reference);var sourceBytes=File.ReadAllBytes(sourceProof);using var document=JsonDocument.Parse(sourceBytes);var proof=document.RootElement;
        var contextBytes=File.ReadAllBytes(nativeContext);using var contextDocument=JsonDocument.Parse(contextBytes);var context=contextDocument.RootElement;
        if(!proof.GetProperty("Passed").GetBoolean()||proof.GetProperty("SourceCases").GetInt32()!=42||proof.GetProperty("FamilyCasesIncludingLegacyControls").GetInt32()!=44||proof.GetProperty("RetainedParent14318Cases").GetInt32()!=4||proof.GetProperty("NewSourceCases").GetInt32()!=38||proof.GetProperty("LegacyMissControls").GetArrayLength()!=2||proof.GetProperty("LegacyMissControls").EnumerateArray().Any(r=>!r.GetProperty("FullFrameDrawStateCueEqual").GetBoolean())||!proof.GetProperty("DefaultModifier0BarrageIsNotQualified").GetBoolean()||proof.GetProperty("DeterministicRepeats").GetInt32()!=3||
            proof.GetProperty("Map").GetInt32()!=0||proof.GetProperty("Flags").GetInt32()!=0||proof.GetProperty("Air").GetBoolean()||proof.GetProperty("Encounter").GetInt32()!=5||proof.GetProperty("RaditzStage").GetString()!="Free"||
            !proof.GetProperty("OrdinaryTier5Unconditional").GetBoolean()||!proof.GetProperty("SetupNmiOutsideMovie").GetBoolean()||proof.GetProperty("OriginalCpuExecuted").GetBoolean()||proof.GetProperty("NativeLibraryCalls").GetInt32()!=0||
            proof.GetProperty("NativeContextSha256").GetString()!=Hash(contextBytes)||Hash(rom)!=proof.GetProperty("ReferenceSha256").GetString()||
            proof.GetProperty("ReferenceAssemblySha256").GetString()!="1B2380B964A501BFA0EA66998CB21C6A027E1B76B3237AE276F4CBB375E2F953"||proof.GetProperty("ReferenceCoreSha256").GetString()!="533A1603FFBC8D9FFA25893B980EDA6D56A55D03095100ED99F4EADBB5587D85")
            throw new InvalidDataException("Expected complete independent actual normal-menu source evidence.");
        var checkpointBytes=File.ReadAllBytes(context.GetProperty("NativeCheckpoint").GetString()!);
        if(Hash(checkpointBytes)!=proof.GetProperty("NativeCheckpointSha256").GetString()||Hash(checkpointBytes)!=context.GetProperty("NativeCheckpointSha256").GetString())throw new InvalidDataException("Native source context checkpoint changed.");
        using var parent=new PcContent(previous);var data=parent.Data;var bank=data.BattleArtwork!.Skills!;
        if(data.BattleArtwork.MapFlags[0]!=0||bank.Tracks.Any(t=>t.Scene==PcNormalMenuSkillContext.Scene))throw new InvalidDataException("Expected current native content before normal-menu scene17.");
        var source=new OriginalEffectData(rom);var graphics=new OriginalBattleGraphics(rom);var clips=bank.Clips.ToList();var tracks=bank.Tracks.ToList();var oldClips=clips.Count;var oldTracks=tracks.Count;var oldImages=data.Images.Count;
        var images=new Dictionary<string,byte[]>();var known=data.Images.Select(i=>i.Id).ToHashSet(StringComparer.Ordinal);
        string Texture(byte[] pixels,int size,byte[]? priority)
        {
            using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);hash.AppendData(pixels);if(priority is not null)hash.AppendData(priority);var id="battle/normal-menu/"+Convert.ToHexString(hash.GetHashAndReset());
            if(known.Add(id)){images.Add(id,pixels);data.Images.Add(new(id,"images/"+id+".rgba",size,priority is null?size:128,0,0,Hash(pixels),priority));}return id;
        }
        var cache=new Dictionary<(int Actor,int Action,int Hits,int Rank,int Modifier),(PcSkillClip Clip,PcNormalMenuSkillReference.Evidence Proof)>();
        (PcSkillClip Clip,PcNormalMenuSkillReference.Evidence Proof) Build(int actor,int action,int hits,int rank,int modifier)
        {
            var key=(actor,action,hits,rank,modifier);if(!cache.TryGetValue(key,out var result)){result=PcNormalMenuSkillReference.Build(source,graphics,context,actor,action,hits,rank,modifier,Texture);cache.Add(key,result);}return result;
        }
        var comparisons=new List<object>();var rows=new HashSet<(int Actor,int Action,int Hits,int Rank,int Modifier)>();var sourceRows=proof.GetProperty("Cases").EnumerateArray().ToArray();
        bool Matches(JsonElement row,(PcSkillClip Clip,PcNormalMenuSkillReference.Evidence Proof) built)=>
            row.GetProperty("Frames").GetInt32()==built.Proof.Frames&&row.GetProperty("FrameHashes").EnumerateArray().Select(v=>v.GetString()!).SequenceEqual(built.Proof.FrameHashes)&&
            row.GetProperty("DrawGeometryPaletteHashes").EnumerateArray().Select(v=>v.GetString()!).SequenceEqual(built.Proof.GeometryPaletteHashes)&&JsonSerializer.Serialize(built.Clip.Motion.Cues)==JsonSerializer.Serialize(row.GetProperty("Sounds"));
        foreach(var row in sourceRows)
        {
            var actor=row.GetProperty("Actor").GetInt32();var action=row.GetProperty("Action").GetInt32();var hits=row.GetProperty("Hits").GetInt32();var rank=row.GetProperty("Rank").GetInt32();var modifier=row.GetProperty("Modifier").GetInt32();
            if(!PcNormalMenuSkillContext.Valid(actor,2,false,false,0,action,hits==0?0:1+rank,PcNormalMenuSkillContext.Create(hits,rank,modifier))||row.GetProperty("Target").GetInt32()!=2||row.GetProperty("EnemyAttacks").GetBoolean()||row.GetProperty("Map").GetInt32()!=0||row.GetProperty("Flags").GetInt32()!=0||row.GetProperty("Air").GetBoolean()||row.GetProperty("Encounter").GetInt32()!=5||row.GetProperty("RaditzStage").GetString()!="Free"||
                row.GetProperty("BackgroundIndex").GetInt32()!=context.GetProperty("BackgroundIndex").GetInt32()||!row.GetProperty("CompleteOam").GetBoolean()||!row.GetProperty("OpaqueSourceArena").GetBoolean()||row.GetProperty("GroupedCast").GetBoolean()||row.GetProperty("InputGates").GetArrayLength()!=0||!rows.Add((actor,action,hits,rank,modifier)))throw new InvalidDataException("Changed/duplicate actual normal-menu source context.");
            var built=Build(actor,action,hits,rank,modifier);var expected=row.GetProperty("FrameHashes").EnumerateArray().Select(v=>v.GetString()!).ToArray();var expectedGeometry=row.GetProperty("DrawGeometryPaletteHashes").EnumerateArray().Select(v=>v.GetString()!).ToArray();
            var first=Enumerable.Range(0,Math.Min(expected.Length,built.Proof.FrameHashes.Length)).FirstOrDefault(i=>expected[i]!=built.Proof.FrameHashes[i],-1);
            var firstGeometry=Enumerable.Range(0,Math.Min(expectedGeometry.Length,built.Proof.GeometryPaletteHashes.Length)).FirstOrDefault(i=>expectedGeometry[i]!=built.Proof.GeometryPaletteHashes[i],-1);
            var passed=Matches(row,built);comparisons.Add(new{Actor=actor,Action=action,Hits=hits,Rank=rank,Modifier=modifier,Passed=passed,ExpectedFrames=expected.Length,ActualFrames=built.Proof.Frames,FirstDifferentFrame=first,FirstDifferentDrawStateFrame=firstGeometry,CompleteDrawStateEqual=expectedGeometry.SequenceEqual(built.Proof.GeometryPaletteHashes),CuesEqual=JsonSerializer.Serialize(built.Clip.Motion.Cues)==JsonSerializer.Serialize(row.GetProperty("Sounds"))});
            if(!passed)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);File.WriteAllText(destination+".normal-menu.json",JsonSerializer.Serialize(new{Passed=false,Stage="IndependentSourceNativePreflight",Comparisons=comparisons,OriginalCpuExecuted=false},new JsonSerializerOptions{WriteIndented=true}));
                throw new InvalidDataException($"Normal-menu producer differs actor{actor}/action{action}/h{hits}/r{rank}/frame{first}/draw{firstGeometry}; no pack emitted.");
            }
        }
        foreach(var (actor,action) in new[]{(0,1),(0,3),(1,7)})foreach(var hits in new[]{0,1,4})foreach(var rank in new[]{0,1})foreach(var modifier in PcNormalMenuSkillContext.Modifiers(action,hits))if(!rows.Contains((actor,action,hits,rank,modifier)))throw new InvalidDataException("Incomplete legal source menu profiles.");
        var clipKeys=new Dictionary<string,int>();var frameHashes=new Dictionary<int,string[]>();var contexts=new List<object>();var audioKeys=new HashSet<string>();
        foreach(var (actor,action) in new[]{(0,1),(0,3),(1,7)})foreach(var hits in Enumerable.Range(0,5))foreach(var rank in new[]{0,1})foreach(var modifier in PcNormalMenuSkillContext.Modifiers(action,hits))
        {
            var built=Build(actor,action,hits,rank,modifier);
            // Every selector, including intermediate2/3 hits, must actually
            // match a separately qualified complete source profile. Keep the
            // raw hit/rank key even when its full data is proven identical.
            var candidates=sourceRows.Where(r=>r.GetProperty("Actor").GetInt32()==actor&&r.GetProperty("Action").GetInt32()==action&&r.GetProperty("Rank").GetInt32()==rank&&r.GetProperty("Modifier").GetInt32()==modifier&&
                (hits is 0 or 1 or 4?r.GetProperty("Hits").GetInt32()==hits:r.GetProperty("Hits").GetInt32() is 1 or 4)).ToArray();
            var matches=candidates.Where(r=>Matches(r,built)).ToArray();if(matches.Length==0)throw new InvalidDataException($"Unqualified actual menu profile actor{actor}/action{action}/h{hits}/r{rank}; capture its actual source before adding it.");
            var key=Hash(JsonSerializer.SerializeToUtf8Bytes(built.Clip));if(!clipKeys.TryGetValue(key,out var index)){index=clips.Count;clips.Add(built.Clip);clipKeys.Add(key,index);frameHashes.Add(index,built.Proof.FrameHashes);}
            var kind=hits==0?0:1+rank;var selector=PcNormalMenuSkillContext.Create(hits,rank,modifier);tracks.Add(new(actor,action,false,false,0,kind,index){Scene=PcNormalMenuSkillContext.Scene,Context=selector,Target=2});
            audioKeys.Add(PcBattleAudioPlayback.Key(built.Clip.Motion));contexts.Add(new{Actor=actor,Action=action,Target=2,EnemyAttacks=false,Hits=hits,Rank=rank,Modifier=modifier,SourceHits=matches.Select(r=>r.GetProperty("Hits").GetInt32()).ToArray(),FullIndependentSourceEqual=true,Result=kind,Context=selector,Clip=index,built.Proof.Frames,built.Proof.MaximumSprites});
        }
        if(contexts.Count!=78)throw new InvalidDataException("Incomplete actual normal-menu selectors.");
        var sourceAudioKeys=sourceRows.Select(row=>PcBattleAudioPlayback.Key(new(){Frames=new PcMotionFrame[row.GetProperty("Frames").GetInt32()],Cues=row.GetProperty("Sounds").EnumerateArray().Select(q=>new PcMotionCue(q.GetProperty("Frame").GetInt32(),q.GetProperty("Command").GetInt32())).ToArray()})).ToHashSet();
        if(!sourceAudioKeys.SetEquals(audioKeys))throw new InvalidDataException("Actual menu selectors introduced an unqualified finite sound timeline.");
        bank.Clips=clips.ToArray();bank.Tracks=tracks.ToArray();data.PreviousContentIdentities=data.PreviousContentIdentities.Append(parent.Identity).Distinct(StringComparer.Ordinal).ToArray();
        var native=PcSkillBankCodec.Write(bank.Clips,data.Images);using var previousZip=ZipFile.OpenRead(previous);using var previousStream=previousZip.GetEntry(PcSkillBankCodec.Entry)!.Open();using var bytes=new MemoryStream();previousStream.CopyTo(bytes);var oldNative=bytes.ToArray();
        if(!oldNative.AsSpan(18).SequenceEqual(native.AsSpan(18,oldNative.Length-18)))throw new InvalidDataException("Prior native animation payload changed in normal-menu expansion.");
        bank.BinaryBank=new(PcSkillBankCodec.Entry,Hash(native),clips.Count,clips.Select(c=>new PcSkillAudioClock(c.Motion.Frames.Length,c.Motion.Cues)).ToArray());var masks=PcImageMaskCodec.Write(data.Images);data.ImageMasks=new(PcImageMaskCodec.Entry,Hash(masks),data.Images.Count);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);var preserved=0;
        using(var output=ZipFile.Open(destination+".partial",ZipArchiveMode.Create))
        {
            foreach(var entry in previousZip.Entries)
            {
                if(entry.FullName is "game.json"||entry.FullName==PcSkillBankCodec.Entry||entry.FullName==PcImageMaskCodec.Entry)continue;
                using var input=entry.Open();using var copy=output.CreateEntry(entry.FullName,CompressionLevel.Fastest).Open();input.CopyTo(copy);preserved++;
            }
            foreach(var (id,pixels) in images){using var entry=output.CreateEntry("images/"+id+".rgba",CompressionLevel.Fastest).Open();entry.Write(pixels);}
            using(var entry=output.CreateEntry(PcSkillBankCodec.Entry,CompressionLevel.Fastest).Open())entry.Write(native);using(var entry=output.CreateEntry(PcImageMaskCodec.Entry,CompressionLevel.Fastest).Open())entry.Write(masks);
            var fullClips=bank.Clips;var fullImages=data.Images;bank.Clips=[];data.Images=fullImages.Select(i=>i with{Priority=null,Columns=null}).ToList();
            try{using var entry=output.CreateEntry("game.json",CompressionLevel.Fastest).Open();JsonSerializer.Serialize(entry,data);}finally{bank.Clips=fullClips;data.Images=fullImages;}
        }
        File.Move(destination+".partial",destination);File.WriteAllText(destination+".normal-menu.json",JsonSerializer.Serialize(new{Passed=true,SourceProofSha256=Hash(sourceBytes),NativeContextSha256=Hash(contextBytes),NativeCheckpointSha256=Hash(checkpointBytes),ParentSha256=Hash(File.ReadAllBytes(previous)),ContentSha256=Hash(File.ReadAllBytes(destination)),SourceComparisons=comparisons,ContextCount=contexts.Count,Map=0,Flags=0,Air=false,BackgroundIndex=context.GetProperty("BackgroundIndex").GetInt32(),Target=2,OldClips=oldClips,OldTracks=oldTracks,OldImages=oldImages,NewClips=clipKeys.Count,NewImages=images.Count,PreservedOtherEntries=preserved,OldAnimationPayloadPreserved=true,PriorTracksUnchanged=true,Contexts=contexts,NativeFrameHashes=frameHashes,FiniteCueKeys=audioKeys.Order().ToArray(),OriginalCpuExecuted=false,RuntimeConnected=false,GroupedCastsQualified=false,Goku57Qualified=false,CampaignComplete=false},new JsonSerializerOptions{WriteIndented=true}));
    }
}
