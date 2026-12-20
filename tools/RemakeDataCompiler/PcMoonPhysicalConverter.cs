using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

public static class PcMoonPhysicalConverter
{
    public static void Upgrade(string reference,string previous,string sourceProof,string destination)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial")||File.Exists(destination+".moon-physical.json"))throw new IOException("Choose fresh Moon physical outputs.");
        string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes));
        var rom=File.ReadAllBytes(reference);var sourceBytes=File.ReadAllBytes(sourceProof);using var document=JsonDocument.Parse(sourceBytes);var proof=document.RootElement;
        if(!proof.GetProperty("Passed").GetBoolean()||proof.GetProperty("SourceCases").GetInt32()!=24||proof.GetProperty("DeterministicRepeats").GetInt32()!=4||
            !proof.GetProperty("ActualPair").EnumerateArray().Select(v=>v.GetInt32()).SequenceEqual(new[]{77,53})||proof.GetProperty("Map").GetInt32()!=22||proof.GetProperty("Flags").GetInt32()!=1||proof.GetProperty("Air").GetBoolean()||
            proof.GetProperty("Encounter").GetInt32()!=83||proof.GetProperty("Script").GetInt32()!=58||proof.GetProperty("BackgroundIndex").GetInt32()!=4||!proof.GetProperty("SourceSelectorCalled").GetBoolean()||
            !proof.GetProperty("OrdinarySelectedEntry894A").GetBoolean()||!proof.GetProperty("SetupNmiOutsideMovie").GetBoolean()||!proof.GetProperty("OrdinaryTier5Unconditional").GetBoolean()||
            proof.GetProperty("OriginalCpuExecuted").GetBoolean()||proof.GetProperty("NativeLibraryCalls").GetInt32()!=0||Hash(rom)!=proof.GetProperty("ReferenceSha256").GetString()||
            proof.GetProperty("ReferenceAssemblySha256").GetString()!="1B2380B964A501BFA0EA66998CB21C6A027E1B76B3237AE276F4CBB375E2F953"||proof.GetProperty("ReferenceCoreSha256").GetString()!="533A1603FFBC8D9FFA25893B980EDA6D56A55D03095100ED99F4EADBB5587D85")
            throw new InvalidDataException("Expected complete independent77/53 ordinary source evidence.");
        using var parent=new PcContent(previous);var data=parent.Data;var bank=data.BattleArtwork!.Skills!;
        if(data.BattleArtwork.MapFlags[22]!=1||bank.Tracks.Any(t=>t.Scene==PcMoonPhysicalContext.Scene))throw new InvalidDataException("Expected current native content before Moon physical scene16.");
        var source=new OriginalEffectData(rom);var graphics=new OriginalBattleGraphics(rom);var clips=bank.Clips.ToList();var tracks=bank.Tracks.ToList();var oldClips=clips.Count;var oldTracks=tracks.Count;var oldImages=data.Images.Count;
        var images=new Dictionary<string,byte[]>();var known=data.Images.Select(i=>i.Id).ToHashSet(StringComparer.Ordinal);
        string Texture(byte[] pixels,int size,byte[]? priority)
        {
            using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);hash.AppendData(pixels);if(priority is not null)hash.AppendData(priority);var id="battle/moon-physical/"+Convert.ToHexString(hash.GetHashAndReset());
            if(known.Add(id)){images.Add(id,pixels);data.Images.Add(new(id,"images/"+id+".rgba",size,priority is null?size:128,0,0,Hash(pixels),priority));}return id;
        }
        var cache=new Dictionary<(bool Enemy,bool Strong,int Hits,int Rank),(PcSkillClip Clip,PcMoonPhysicalReference.Evidence Proof)>();
        (PcSkillClip Clip,PcMoonPhysicalReference.Evidence Proof) Build(bool enemy,bool strong,int hits,int rank)
        {
            var key=(enemy,strong,hits,rank);if(!cache.TryGetValue(key,out var result)){result=PcMoonPhysicalReference.Build(source,graphics,enemy,strong,hits,rank,Texture);cache.Add(key,result);}return result;
        }
        var comparisons=new List<object>();var rows=new HashSet<(bool Enemy,bool Strong,int Hits,int Rank)>();var sourceRows=proof.GetProperty("Cases").EnumerateArray().ToArray();
        foreach(var row in proof.GetProperty("Cases").EnumerateArray())
        {
            var enemy=row.GetProperty("EnemyAttacks").GetBoolean();var strong=row.GetProperty("Strong").GetBoolean();var hits=row.GetProperty("Hits").GetInt32();var rank=row.GetProperty("Rank").GetInt32();
            if(row.GetProperty("Player").GetInt32()!=77||row.GetProperty("Enemy").GetInt32()!=53||row.GetProperty("Effect").GetInt32()!=(enemy?0x6E:0x6D)||row.GetProperty("Map").GetInt32()!=22||row.GetProperty("Flags").GetInt32()!=1||row.GetProperty("Air").GetBoolean()||row.GetProperty("BackgroundIndex").GetInt32()!=4||
                !row.GetProperty("CompleteOam").GetBoolean()||!row.GetProperty("OpaqueSourceArena").GetBoolean()||row.GetProperty("CounterStrengthGateApplied").GetBoolean()||!rows.Add((enemy,strong,hits,rank)))throw new InvalidDataException("Changed/duplicate actual Moon physical source owner.");
            var built=Build(enemy,strong,hits,rank);var expected=row.GetProperty("FrameHashes").EnumerateArray().Select(v=>v.GetString()!).ToArray();var expectedGeometry=row.GetProperty("GeometryPaletteHashes").EnumerateArray().Select(v=>v.GetString()!).ToArray();
            var first=Enumerable.Range(0,Math.Min(expected.Length,built.Proof.FrameHashes.Length)).FirstOrDefault(i=>expected[i]!=built.Proof.FrameHashes[i],-1);
            var geometry=expectedGeometry.SequenceEqual(built.Proof.GeometryPaletteHashes);var cues=JsonSerializer.Serialize(built.Clip.Motion.Cues)==JsonSerializer.Serialize(row.GetProperty("Sounds"));
            var passed=first<0&&expected.Length==built.Proof.Frames&&row.GetProperty("Frames").GetInt32()==built.Proof.Frames&&geometry&&cues;
            comparisons.Add(new{EnemyAttacks=enemy,Strong=strong,Hits=hits,Rank=rank,Passed=passed,ExpectedFrames=expected.Length,ActualFrames=built.Proof.Frames,FirstDifferentFrame=first,ExpectedHash=first<0?null:expected[first],ActualHash=first<0?null:built.Proof.FrameHashes[first],CompleteDrawStateEqual=geometry,CuesEqual=cues});
            if(!passed)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);File.WriteAllText(destination+".moon-physical.json",JsonSerializer.Serialize(new{Passed=false,Stage="IndependentSourceNativePreflight",Comparisons=comparisons,OriginalCpuExecuted=false},new JsonSerializerOptions{WriteIndented=true}));
                throw new InvalidDataException($"Moon physical producer differs enemy{enemy}/strong{strong}/h{hits}/r{rank}/frame{first}; no pack emitted.");
            }
        }
        var outcomes=new[]{(0,0),(1,0),(1,1),(1,2),(1,3),(4,3)};
        foreach(var enemy in new[]{false,true})foreach(var strong in new[]{false,true})foreach(var (hits,rank) in outcomes)if(!rows.Contains((enemy,strong,hits,rank)))throw new InvalidDataException("Incomplete source ordinary77/53 preflight.");
        var clipKeys=new Dictionary<string,int>();var frameHashes=new Dictionary<int,string[]>();var contexts=new List<object>();var audioKeys=new HashSet<string>();var aliasChecks=new List<object>();
        foreach(var enemy in new[]{false,true})foreach(var hits in Enumerable.Range(0,5))foreach(var rank in Enumerable.Range(0,4))
        {
            string? weakHash=null;
            foreach(var strong in new[]{false,true})
            {
                var built=Build(enemy,strong,hits,rank);
                // Do not merely assume unprobed intermediate hit counts or
                // strong aliases share the same image. Every mapping must
                // actually equal a separately qualified source outcome.
                var canonicalHits=hits==0?0:1;var canonicalRank=hits==0?0:rank;
                var original=sourceRows.Single(r=>r.GetProperty("EnemyAttacks").GetBoolean()==enemy&&r.GetProperty("Strong").GetBoolean()==strong&&r.GetProperty("Hits").GetInt32()==canonicalHits&&r.GetProperty("Rank").GetInt32()==canonicalRank);
                var expected=original.GetProperty("FrameHashes").EnumerateArray().Select(v=>v.GetString()!);
                if(!expected.SequenceEqual(built.Proof.FrameHashes)||!original.GetProperty("GeometryPaletteHashes").EnumerateArray().Select(v=>v.GetString()!).SequenceEqual(built.Proof.GeometryPaletteHashes)||
                    JsonSerializer.Serialize(built.Clip.Motion.Cues)!=JsonSerializer.Serialize(original.GetProperty("Sounds")))
                    throw new InvalidDataException($"Unqualified intermediate Moon profile enemy{enemy}/strong{strong}/h{hits}/r{rank}; capture its actual source before adding it.");
                var key=Hash(JsonSerializer.SerializeToUtf8Bytes(built.Clip));
                if(!clipKeys.TryGetValue(key,out var index)){index=clips.Count;clips.Add(built.Clip);clipKeys.Add(key,index);frameHashes.Add(index,built.Proof.FrameHashes);}
                if(!strong)weakHash=key;else aliasChecks.Add(new{EnemyAttacks=enemy,Hits=hits,Rank=rank,WeakStrongFullClipEqual=weakHash==key});
                var kind=hits==0?0:1+rank;var context=PcMoonPhysicalContext.Create(hits,rank,strong);tracks.Add(new(enemy?53:77,0,enemy,false,1,kind,index){Scene=PcMoonPhysicalContext.Scene,Context=context,Target=enemy?77:53});
                audioKeys.Add(PcBattleAudioPlayback.Key(built.Clip.Motion));contexts.Add(new{Actor=enemy?53:77,Target=enemy?77:53,EnemyAttacks=enemy,Strong=strong,Hits=hits,Rank=rank,SourceHits=canonicalHits,SourceRank=canonicalRank,FullIndependentSourceEqual=true,Result=kind,Context=context,Clip=index,built.Proof.Frames,built.Proof.MaximumSprites});
            }
        }
        if(contexts.Count!=80)throw new InvalidDataException("Incomplete actual Moon physical selectors.");
        var sourceAudioKeys=proof.GetProperty("Cases").EnumerateArray().Select(row=>PcBattleAudioPlayback.Key(new(){Frames=new PcMotionFrame[row.GetProperty("Frames").GetInt32()],Cues=row.GetProperty("Sounds").EnumerateArray().Select(q=>new PcMotionCue(q.GetProperty("Frame").GetInt32(),q.GetProperty("Command").GetInt32())).ToArray()})).ToHashSet();
        if(sourceAudioKeys.Count!=9||!sourceAudioKeys.SetEquals(audioKeys))throw new InvalidDataException("Full Moon selectors introduced an unqualified source sound timeline.");
        bank.Clips=clips.ToArray();bank.Tracks=tracks.ToArray();data.PreviousContentIdentities=data.PreviousContentIdentities.Append(parent.Identity).Distinct(StringComparer.Ordinal).ToArray();
        var native=PcSkillBankCodec.Write(bank.Clips,data.Images);using var previousZip=ZipFile.OpenRead(previous);using var previousStream=previousZip.GetEntry(PcSkillBankCodec.Entry)!.Open();using var bytes=new MemoryStream();previousStream.CopyTo(bytes);var oldNative=bytes.ToArray();
        if(!oldNative.AsSpan(18).SequenceEqual(native.AsSpan(18,oldNative.Length-18)))throw new InvalidDataException("Prior native animation payload changed in Moon expansion.");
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
        File.Move(destination+".partial",destination);File.WriteAllText(destination+".moon-physical.json",JsonSerializer.Serialize(new{Passed=true,SourceProofSha256=Hash(sourceBytes),ParentSha256=Hash(File.ReadAllBytes(previous)),ContentSha256=Hash(File.ReadAllBytes(destination)),SourceComparisons=comparisons,ContextCount=contexts.Count,Map=22,Flags=1,Air=false,BackgroundIndex=4,Player=77,Enemy=53,OldClips=oldClips,OldTracks=oldTracks,OldImages=oldImages,NewClips=clipKeys.Count,NewImages=images.Count,PreservedOtherEntries=preserved,OldAnimationPayloadPreserved=true,PriorTracksUnchanged=true,Contexts=contexts,NativeFrameHashes=frameHashes,StrongAliasComparisons=aliasChecks,FiniteCueKeys=audioKeys.Order().ToArray(),OriginalCpuExecuted=false,RuntimeConnected=false,CampaignComplete=false},new JsonSerializerOptions{WriteIndented=true}));
    }
}
