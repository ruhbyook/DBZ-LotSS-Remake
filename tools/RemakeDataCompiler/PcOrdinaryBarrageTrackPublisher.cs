using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

// Adds canonical class selectors to already-resolved, source-compared split
// clips. No source drawing, image conversion or complete-pair art is produced.
public static class PcOrdinaryBarrageTrackPublisher
{
    // componentReports={Reports:[{Manifest:path,Content:path},...]}. Earlier
    // component packages may be immutable prefixes of the current parent.
    public static void Upgrade(string previous,string componentReports,string rankAliasProof,string destination)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial")||File.Exists(destination+".ordinary-barrage-tracks.json"))throw new IOException("Choose fresh canonical-barrage outputs.");
        string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes));
        using var parent=new PcContent(previous);var data=parent.Data;var art=data.BattleArtwork!;var bank=art.Skills!;var originalTracks=bank.Tracks.ToArray();var tracks=originalTracks.ToList();
        var manifestBytes=File.ReadAllBytes(componentReports);using var reportsDocument=JsonDocument.Parse(manifestBytes);var reports=reportsDocument.RootElement.GetProperty("Reports").EnumerateArray().ToArray();
        if(reports.Length is <1 or >8)throw new InvalidDataException("Provide the bounded independently compared component reports.");
        using var aliasesDocument=JsonDocument.Parse(File.ReadAllBytes(rankAliasProof));var aliases=aliasesDocument.RootElement;
        var published=new List<object>();var audio=new HashSet<string>();var provenReports=new List<object>();
        foreach(var request in reports)
        {
        var reportPath=request.GetProperty("Manifest").GetString()!;var sourceContent=request.GetProperty("Content").GetString()!;var reportBytes=File.ReadAllBytes(reportPath);using var document=JsonDocument.Parse(reportBytes);var report=document.RootElement;
        using var componentParent=new PcContent(sourceContent);var componentBank=componentParent.Data.BattleArtwork!.Skills!;
        if(!report.GetProperty("Passed").GetBoolean()||report.GetProperty("ContentSha256").GetString()!=Hash(File.ReadAllBytes(sourceContent))||
            report.GetProperty("CompleteActorSpritesBaked").GetInt32()!=0||report.GetProperty("CompleteArenaImagesBaked").GetInt32()!=0||!report.GetProperty("OldAnimationPayloadPreserved").GetBoolean()||
            !report.GetProperty("ExistingOwnerTracksUnchanged").GetBoolean()||report.GetProperty("ActualTracksAdded").GetInt32()!=0||report.GetProperty("SourceComparisons").EnumerateArray().Any(r=>!r.GetProperty("Passed").GetBoolean()))
            throw new InvalidDataException("Expected the exact independently compared component package.");
        provenReports.Add(new{Manifest=reportPath,ManifestSha256=Hash(reportBytes),Content=sourceContent,ContentSha256=Hash(File.ReadAllBytes(sourceContent))});
        foreach(var binding in report.GetProperty("Contexts").EnumerateArray())
        {
            var proofPath=binding.GetProperty("SourceProof").GetString()!;var proofBytes=File.ReadAllBytes(proofPath);if(Hash(proofBytes)!=binding.GetProperty("SourceProofSha256").GetString())throw new InvalidDataException("Component source receipt changed.");
            using var sourceDocument=JsonDocument.Parse(proofBytes);var source=sourceDocument.RootElement;
            PcOrdinaryBarrageLegacy14339Evidence.Evidence? legacy=null;
            if(binding.TryGetProperty("SourceFormat",out var sourceFormat)&&sourceFormat.GetString()==PcOrdinaryBarrageLegacy14339Evidence.Kind)
            {
                var nativeBytes=File.ReadAllBytes(binding.GetProperty("NativeContext").GetString()!);
                if(Hash(nativeBytes)!=binding.GetProperty("NativeContextSha256").GetString()||binding.GetProperty("NativeCheckpointSha256").GetString()!=PcOrdinaryBarrageLegacy14339Evidence.CheckpointSha)throw new InvalidDataException("Legacy source context binding changed.");
                legacy=PcOrdinaryBarrageLegacy14339Evidence.Open(nativeBytes,proofBytes);
            }
            else if(!source.GetProperty("Passed").GetBoolean()||source.GetProperty("OriginalCpuExecuted").GetBoolean()||source.GetProperty("NativeLibraryCalls").GetInt32()!=0||source.GetProperty("RawFlow14C7").GetInt32()!=2)throw new InvalidDataException("Invalid ordinary chosen-source provenance.");
            var actor=binding.GetProperty("Actor").GetInt32();var recipient=binding.GetProperty("Target").GetInt32();var action=binding.GetProperty("Action").GetInt32();var flags=binding.GetProperty("Flags").GetInt32();
            var hits=binding.GetProperty("Hits").GetInt32();var rank=binding.GetProperty("Rank").GetInt32();var modifier=binding.GetProperty("Modifier").GetInt32();var clip=binding.GetProperty("NativeClip").GetInt32();
            if(action is not(3 or 7)||binding.GetProperty("Air").GetBoolean()||!binding.GetProperty("SourceEqual").GetBoolean()||!PcOrdinaryBarrageContext.Bodies(data,actor,recipient,action)||(uint)clip>=bank.Clips.Length)
                throw new InvalidDataException("Only source-proven default normal-body raw3/7 components may receive a canonical key.");
            // Raw7 initially admits only the independently observed ground
            // flag1/palette2 family. Its colors are not a palette0 alias.
            if(action==7&&(legacy is not null||flags!=1||art.Motion!.Visuals!.PaletteStyles[actor]!=2||
                source.GetProperty("Action").GetInt32()!=7||source.GetProperty("Flags").GetInt32()!=1))
                throw new InvalidDataException("Raw7 requires its independent flag1/palette2 source components.");
            if((uint)clip>=componentBank.Clips.Length||JsonSerializer.Serialize(componentBank.Clips[clip])!=JsonSerializer.Serialize(bank.Clips[clip]))throw new InvalidDataException("Earlier component clip is not an exact retained parent prefix.");
            var sourceContext=legacy?.Context??source.GetProperty("NormalizedContext");
            var selected=PcOrdinaryBarrageReference.Selected(sourceContext,false,action);
            var selectedTarget=PcOrdinaryBarrageReference.Selected(sourceContext,true,action);
            if(selected.GetProperty("FavoriteCardStyle").GetInt32()==6||selectedTarget.GetProperty("FavoriteCardStyle").GetInt32()==6)throw new InvalidDataException("Either-body favorite6 needs its separately qualified source class.");
            var sourceRows=legacy is null?source.GetProperty("Cases").EnumerateArray().ToArray():legacy.Rows;
            var sourceRow=sourceRows.Single(r=>r.GetProperty("Actor").GetInt32()==actor&&r.GetProperty("Action").GetInt32()==action&&r.GetProperty("Target").GetInt32()==recipient&&r.GetProperty("Hits").GetInt32()==hits&&r.GetProperty("Rank").GetInt32()==rank&&r.GetProperty("Modifier").GetInt32()==modifier);
            if(legacy is not null&&Hash(JsonSerializer.SerializeToUtf8Bytes(sourceRow))!=binding.GetProperty("OriginalSourceRowSha256").GetString())throw new InvalidDataException("Original legacy source row binding changed.");
            if(sourceRow.GetProperty("Flags").GetInt32()!=flags||!sourceRow.GetProperty("FrameHashes").EnumerateArray().Select(x=>x.GetString()).SequenceEqual(binding.GetProperty("FrameHashes").EnumerateArray().Select(x=>x.GetString()))||
                sourceRow.GetProperty("Frames").GetInt32()!=bank.Clips[clip].Motion.Frames.Length||!sourceRow.GetProperty("Sounds").Deserialize<PcMotionCue[]>()!.SequenceEqual(bank.Clips[clip].Motion.Cues))throw new InvalidDataException("Component source clock/raster/cues changed.");
            if(rank==4)
            {
                if(!aliases.GetProperty("Passed").GetBoolean()||aliases.GetProperty("SourceProofSha256").GetString()!=Hash(proofBytes)||aliases.GetProperty("Action").GetInt32()!=action||aliases.GetProperty("RawHits").GetInt32()!=hits||aliases.GetProperty("Modifier").GetInt32()!=modifier||
                    aliases.GetProperty("Flags").GetInt32()!=flags||!aliases.GetProperty("RawRanks").EnumerateArray().Select(x=>x.GetInt32()).SequenceEqual(new[]{3,4})||aliases.GetProperty("Equal").EnumerateObject().Any(x=>!x.Value.GetBoolean()))throw new InvalidDataException("Raw-rank4 needs exact matched full-source rank3 proof.");
                var rank3=report.GetProperty("Contexts").EnumerateArray().Where(r=>r.GetProperty("Flags").GetInt32()==flags&&r.GetProperty("Actor").GetInt32()==actor&&r.GetProperty("Target").GetInt32()==recipient&&r.GetProperty("Action").GetInt32()==action&&r.GetProperty("Hits").GetInt32()==hits&&r.GetProperty("Rank").GetInt32()==3&&r.GetProperty("Modifier").GetInt32()==modifier).ToArray();
                if(rank3.Length!=1||rank3[0].GetProperty("NativeClip").GetInt32()!=clip)throw new InvalidDataException("Rank4 and its exact rank3 witness must share the same component clip.");
            }
            var palette=art.Motion!.Visuals!.PaletteStyles[actor];var context=PcOrdinaryBarrageContext.Create(hits,rank,modifier,palette);var kind=PcOrdinaryBarrageContext.Result(hits,rank);
            if(!PcOrdinaryBarrageContext.Valid(PcOrdinaryBarrageContext.DefaultClass,null,false,false,flags,action,kind,context))throw new InvalidDataException("Illegal canonical ordinary-barrage source key.");
            var matches=tracks.Where(t=>t.Scene==PcOrdinaryBarrageContext.Scene&&t.Actor==PcOrdinaryBarrageContext.DefaultClass&&t.Action==action&&!t.Enemy&&!t.Air&&t.Flags==flags&&t.Context==context&&t.Result==kind&&t.Target is null).ToArray();
            if(matches.Length>1||matches.Length==1&&matches[0].Clip!=clip)throw new InvalidDataException("Conflicting source component for a shared normal-body class key.");
            if(matches.Length==0)tracks.Add(new(PcOrdinaryBarrageContext.DefaultClass,action,false,false,flags,kind,clip){Scene=PcOrdinaryBarrageContext.Scene,Context=context});
            var cue=PcBattleAudioPlayback.Key(bank.Clips[clip].Motion);audio.Add(cue);published.Add(new{Class=PcOrdinaryBarrageContext.DefaultClass,Action=action,Palette=palette,Flags=flags,RawHits=hits,RawRank=rank,Modifier=modifier,Context=context,Result=kind,Clip=clip,FiniteCue=cue,SourceProof=proofPath,SourceProofSha256=Hash(proofBytes),SourceFormat=legacy is null?"IndependentOrdinaryBarrage":PcOrdinaryBarrageLegacy14339Evidence.Kind,OriginalSourceActor=actor,OriginalSourceTarget=recipient,ActualBodyIdsInTrack=false,VenueInTrack=false});
        }
        }
        if(published.Count==0)throw new InvalidDataException("No canonical source profile was published.");bank.Tracks=tracks.ToArray();PcOrdinaryBarrageContext.Validate(data);
        if(!originalTracks.SequenceEqual(bank.Tracks.Take(originalTracks.Length)))throw new InvalidDataException("An existing saved selector changed.");
        data.PreviousContentIdentities=data.PreviousContentIdentities.Append(parent.Identity).Distinct().ToArray();Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);var copied=0;
        using(var input=ZipFile.OpenRead(previous))using(var output=ZipFile.Open(destination+".partial",ZipArchiveMode.Create))
        {
            foreach(var entry in input.Entries){if(entry.FullName=="game.json")continue;using var from=entry.Open();using var to=output.CreateEntry(entry.FullName,CompressionLevel.Fastest).Open();from.CopyTo(to);copied++;}
            var clips=bank.Clips;var images=data.Images;bank.Clips=[];data.Images=images.Select(i=>i with{Priority=null,Columns=null}).ToList();try{using var entry=output.CreateEntry("game.json",CompressionLevel.Fastest).Open();JsonSerializer.Serialize(entry,data);}finally{bank.Clips=clips;data.Images=images;}
        }
        File.Move(destination+".partial",destination);File.WriteAllText(destination+".ordinary-barrage-tracks.json",JsonSerializer.Serialize(new{Passed=true,ParentSha256=Hash(File.ReadAllBytes(previous)),ContentSha256=Hash(File.ReadAllBytes(destination)),ComponentReportsManifestSha256=Hash(manifestBytes),ComponentReports=provenReports,RankAliasProofSha256=Hash(File.ReadAllBytes(rankAliasProof)),CanonicalProfiles=published,OldTracks=originalTracks.Length,NewTracks=bank.Tracks.Length-originalTracks.Length,Existing17PriorityPreserved=true,ExistingTracksUnchanged=true,AllImageAndAnimationEntriesUnchanged=true,PreservedEntries=copied,FiniteCueKeys=audio.Order().ToArray(),BodyPairKeysAdded=0,VenueKeysAdded=0,FramesRerendered=0,CanonicalActorZeroMeansDefaultGeometryClass=true,DefaultCasterClassOnly=true,NormalNonguardedRecipientClassOnly=true,Favorite6Qualified=false,EnemyCasterQualified=false,AirQualified=false,Raw7Qualified=bank.Tracks.Any(t=>t.Scene==PcOrdinaryBarrageContext.Scene&&t.Action==7),PublicNativeAcceptancePending=true,OriginalCpuExecuted=false,FullOrdinaryBarrageComplete=false},new JsonSerializerOptions{WriteIndented=true}));
    }
}
