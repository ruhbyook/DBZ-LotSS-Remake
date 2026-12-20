using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;

internal static class PcOrdinaryBarrageAliasChecks
{
    internal static object Run(PcContent content,string aliasManifest,string parentContent,string sourceProof,string audioPath,string parentAudioPath,string nativeBaseline,string additionalBaseline)
    {
        string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes));
        string FileHash(string path){using var stream=File.OpenRead(path);return Convert.ToHexString(SHA256.HashData(stream));}
        var checks=0;var frames=0;var sourceFrames=0;var assets=0;var malformed=0;var observations=new List<object>();
        void Check(bool yes,string why){checks++;if(!yes)throw new InvalidDataException(why);}
        var manifestBytes=File.ReadAllBytes(aliasManifest);using var manifest=JsonDocument.Parse(manifestBytes);var report=manifest.RootElement;
        const string suffix=".ordinary-barrage-aliases.json";Check(aliasManifest.EndsWith(suffix,StringComparison.Ordinal),"Use the original alias publisher sidecar");var contentPath=aliasManifest[..^suffix.Length];
        var proofPath=report.GetProperty("ProofReceipt").GetString()!;var proofBytes=File.ReadAllBytes(proofPath);using var closure=JsonDocument.Parse(proofBytes);
        Check(Hash(proofBytes)=="1B54E4744A026C9C72FB3B7BC19312C40622DB957D533A26231BA1F51430A22E"&&report.GetProperty("ProofReceiptSha256").GetString()==Hash(proofBytes)&&closure.RootElement.GetProperty("Passed").GetBoolean(),"Exact corrected hit-only closure, retaining palette/favorite guards");
        Check(report.GetProperty("Passed").GetBoolean()&&report.GetProperty("ContentSha256").GetString()==FileHash(contentPath)&&report.GetProperty("ParentSha256").GetString()==FileHash(parentContent)&&
            report.GetProperty("OldCanonicalProfiles").GetInt32()==7&&report.GetProperty("CanonicalProfiles").GetInt32()==30&&report.GetProperty("NewTracks").GetInt32()==23&&
            report.GetProperty("NewClips").GetInt32()==0&&report.GetProperty("NewImages").GetInt32()==0&&report.GetProperty("NewCueKeys").GetInt32()==0&&report.GetProperty("FramesRerendered").GetInt32()==0&&
            report.GetProperty("PaletteAdmissionUnchanged").GetBoolean()&&report.GetProperty("FavoriteGuardsUnchanged").GetBoolean()&&report.GetProperty("BodyClassesUnchanged").GetBoolean()&&!report.GetProperty("GroupedOrEnemyOrAirAdded").GetBoolean(),"Bounded7-to30 data-only alias publication");
        using var parent=new PcContent(parentContent);using var beforeZip=ZipFile.OpenRead(parentContent);using var afterZip=ZipFile.OpenRead(contentPath);
        byte[] Entry(ZipArchive zip,string name){using var stream=zip.GetEntry(name)!.Open();using var bytes=new MemoryStream();stream.CopyTo(bytes);return bytes.ToArray();}
        var oldJson=Entry(beforeZip,"game.json");var newJson=Entry(afterZip,"game.json");Check(Hash(newJson)==content.Identity,"Supplied native data is the exact alias archive");
        JsonObject Domain(byte[] bytes){var node=JsonNode.Parse(bytes)!.AsObject();node.Remove("PreviousContentIdentities");node["BattleArtwork"]!["Skills"]!.AsObject().Remove("Tracks");return node;}
        Check(JsonNode.DeepEquals(Domain(oldJson),Domain(newJson)),"Only track selectors and parent ancestry changed in game data");
        Check(beforeZip.Entries.Select(e=>e.FullName).Order().SequenceEqual(afterZip.Entries.Select(e=>e.FullName).Order()),"No payload entry added or removed");
        foreach(var entry in beforeZip.Entries.Where(e=>e.FullName!="game.json"))
        {
            var after=afterZip.GetEntry(entry.FullName)!;using var a=entry.Open();using var b=after.Open();
            Check(entry.Length==after.Length&&SHA256.HashData(a).SequenceEqual(SHA256.HashData(b)),"Retained image/mask/animation/audio payload: "+entry.FullName);assets++;
        }
        var bank=content.Data.BattleArtwork!.Skills!;var oldBank=parent.Data.BattleArtwork!.Skills!;var original=bank.Tracks;
        Check(oldBank.Tracks.SequenceEqual(original.Take(oldBank.Tracks.Length))&&original.Length==oldBank.Tracks.Length+23&&bank.Clips.Length==oldBank.Clips.Length&&
            oldBank.Tracks.Count(t=>t.Scene==20)==7&&original.Count(t=>t.Scene==20)==30&&content.Data.PreviousContentIdentities.Contains(parent.Identity)&&
            parent.Data.PreviousContentIdentities.All(content.Data.PreviousContentIdentities.Contains),"All old selectors/clip indices/save ancestry retained");
        var aliasRows=report.GetProperty("Aliases").EnumerateArray().ToArray();Check(aliasRows.Length==23,"Exact added selector set");
        foreach(var track in original.Skip(oldBank.Tracks.Length))
        {
            var row=aliasRows.Single(r=>r.GetProperty("Flags").GetInt32()==track.Flags&&r.GetProperty("Context").GetInt32()==track.Context&&r.GetProperty("Result").GetInt32()==track.Result);
            var sourceContext=row.GetProperty("SourceContext").GetInt32();var basis=oldBank.Tracks.Single(t=>t.Scene==20&&t.Flags==track.Flags&&t.Context==sourceContext);
            Check(track.Actor==basis.Actor&&track.Target==basis.Target&&track.Action==basis.Action&&track.Enemy==basis.Enemy&&track.Air==basis.Air&&track.Scene==basis.Scene&&track.Clip==basis.Clip&&
                PcOrdinaryBarrageContext.Palette(track.Context)==PcOrdinaryBarrageContext.Palette(basis.Context)&&PcOrdinaryBarrageContext.Modifier(track.Context)==PcOrdinaryBarrageContext.Modifier(basis.Context)&&
                track.Result==PcOrdinaryBarrageContext.Result(PcOrdinaryBarrageContext.Hits(track.Context),PcOrdinaryBarrageContext.RawRank(track.Context)),"Added alias changes only proved rawhit/rank and corresponding result kind");
        }
        Check(FileHash(audioPath)==FileHash(parentAudioPath),"Exactly the same finite PCM bank; no remix or new cue");var audio=new PcAudioBank(audioPath);PcOrdinaryBarrageAudio.ValidateBank(content.Data,audio);PcOrdinaryBarrageContext.Validate(content.Data);
        var firstNativeBytes=File.ReadAllBytes(nativeBaseline);var additionalBytes=File.ReadAllBytes(additionalBaseline);
        Check(Hash(firstNativeBytes)=="53280680DCDD130C241F3CD25DE3CB4FD6CA045DD383F6E66E43EB991EEB5B56"&&Hash(additionalBytes)=="F1AC1B0886D210EA0DCE2C05B407F1907DB9A65FF35FABC4FDE49EF199DD2C64","Immutable full native component proofs14391/14397");
        using var native=JsonDocument.Parse(firstNativeBytes);using var additional=JsonDocument.Parse(additionalBytes);Check(native.RootElement.GetProperty("Passed").GetBoolean()&&additional.RootElement.GetProperty("Passed").GetBoolean(),"Retained full-raster native controls passed");
        var sourceBytes=File.ReadAllBytes(sourceProof);using var source=JsonDocument.Parse(sourceBytes);var evidence=source.RootElement;
        Check(Hash(sourceBytes)=="27DD998BB32789030CECD18A7B749FD6B31BFCDF6BBC9806F7B6AB91DED56486"&&evidence.GetProperty("Passed").GetBoolean()&&evidence.GetProperty("SourceCases").GetInt32()==3&&
            !evidence.GetProperty("OriginalCpuExecuted").GetBoolean()&&evidence.GetProperty("NativeLibraryCalls").GetInt32()==0,"Exact independent14401 three-profile witness");
        foreach(var (hits,rank,modifier,baseHits,baseRank,context,kind) in new[]{(4,2,4,1,2,276,3),(4,3,4,1,3,284,4),(0,4,1,0,0,96,0)})
        {
            var row=evidence.GetProperty("Cases").EnumerateArray().Single(r=>r.GetProperty("Hits").GetInt32()==hits&&r.GetProperty("Rank").GetInt32()==rank&&r.GetProperty("Modifier").GetInt32()==modifier);
            var basisPath=closure.RootElement.GetProperty("Inputs").EnumerateArray().Single(i=>i.GetProperty("Sha256").GetString()==(rank==2?"65012C9534F8C2B893C43909308B2B622622DA6B12FF59BD68A17863FEF660F3":rank==3?"4875B2F716DA441797708D9D44C6387F5A7081114665DB10D7D3C2E9ADCC5EB9":"B11EBC1B2D3EBCDD97E4F10620FB194AEC57A9EAD81F6F249C14FF7DB7EB18B0"));
            var baseBytes=File.ReadAllBytes(basisPath.GetProperty("Path").GetString()!);Check(Hash(baseBytes)==basisPath.GetProperty("Sha256").GetString(),"Immutable already-qualified basis source");using var baseDoc=JsonDocument.Parse(baseBytes);
            var basis=baseDoc.RootElement.GetProperty("Cases").EnumerateArray().Single(r=>r.GetProperty("Hits").GetInt32()==baseHits&&r.GetProperty("Rank").GetInt32()==baseRank&&r.GetProperty("Modifier").GetInt32()==modifier);
            foreach(var field in new[]{"FrameHashes","DrawGeometryPaletteHashes","MotionFields","Sounds"})Check(JsonNode.DeepEquals(JsonNode.Parse(row.GetProperty(field).GetRawText()),JsonNode.Parse(basis.GetProperty(field).GetRawText())),"ALL14401 "+field+" exactly match retained source basis for context"+context);
            var clipIndex=bank.Find(9,3,false,false,1,kind,context,20,6);Check(clipIndex is not null,"Actual normal-body alias lookup context"+context);var clip=bank.Clips[clipIndex!.Value];
            var baseline=(rank==4?native:additional).RootElement.GetProperty("ResolvedComponentCases").EnumerateArray().Single(r=>r.GetProperty("Actor").GetInt32()==9&&r.GetProperty("Target").GetInt32()==6&&r.GetProperty("RawHits").GetInt32()==baseHits&&r.GetProperty("Rank").GetInt32()==baseRank&&r.GetProperty("Modifier").GetInt32()==modifier);
            Check(baseline.GetProperty("Clip").GetInt32()==clipIndex&&baseline.GetProperty("Frames").GetInt32()==clip.Motion.Frames.Length&&row.GetProperty("Frames").GetInt32()==clip.Motion.Frames.Length&&
                row.GetProperty("Sounds").Deserialize<PcMotionCue[]>()!.SequenceEqual(clip.Motion.Cues)&&row.GetProperty("MotionFields").Deserialize<PcMotionFrame[]>()!.SequenceEqual(clip.Motion.Frames),"Alias selects exact retained full-native-qualified clip, source motion and cue schedule");
            var movieFrames=row.GetProperty("Frames").GetInt32();sourceFrames+=movieFrames;var contact=row.GetProperty("Sounds").EnumerateArray().First(s=>s.GetProperty("Command").GetInt32()==18).GetProperty("Frame").GetInt32();
            var samples=new[]{0,contact,movieFrames-1};foreach(var frame in samples)
            {Check(Hash(PcOrdinaryBarrageRenderer.Render(content,clip,frame,9,6,row.GetProperty("BackgroundIndex").GetInt32()))==row.GetProperty("FrameHashes")[frame].GetString(),"Representative beginning/contact/end alias raster context"+context+" frame"+frame);frames++;}
            observations.Add(new{RawHits=hits,RawRank=rank,Modifier=modifier,Context=context,Result=kind,Clip=clipIndex,Frames=movieFrames,AllSourceFrameHashesEqualRetainedBasis=true,RepresentativeFrames=samples,FullNativeProofReused=true,PublicCastExecuted=false});
        }
        var miss4=original.Single(t=>t.Scene==20&&t.Flags==1&&t.Context==96);var miss3=original.Single(t=>t.Scene==20&&t.Flags==1&&t.Context==88);
        Check(miss4.Result==0&&miss3.Result==0&&miss4.Clip==miss3.Clip&&PcOrdinaryBarrageContext.RawRank(miss4.Context)==4,"Rawrank4 miss retains its raw rank, semantic kind0 and exact rank3 miss pair");
        void RejectPair(PcSkillTrack[] altered,string why)
        {var rejected=false;try{bank.Tracks=altered;try{PcOrdinaryBarrageContext.Validate(content.Data);}catch(InvalidDataException){rejected=true;}}finally{bank.Tracks=original;}Check(rejected,"Malformed rawrank4 miss pair refused: "+why);malformed++;}
        RejectPair(original.Where(t=>t!=miss3).ToArray(),"missing rank3");
        RejectPair(original.Select(t=>t==miss3?t with{Result=4}:t).ToArray(),"rank3 miss wrongly marked positive kind4");
        var otherQualifiedClip=original.Single(t=>t.Scene==20&&t.Flags==1&&t.Context==273).Clip;
        RejectPair(original.Select(t=>t==miss3?t with{Clip=otherQualifiedClip}:t).ToArray(),"different otherwise-qualified paired clip");
        PcOrdinaryBarrageContext.Validate(content.Data);
        Check(FileHash(sourceProof)==Hash(sourceBytes)&&FileHash(proofPath)==Hash(proofBytes)&&FileHash(aliasManifest)==Hash(manifestBytes),"Input receipts remain unchanged");
        return new{Passed=true,Checks=checks,OldCanonicalProfiles=7,CanonicalProfiles=30,AddedTracks=23,Aliases=observations,AllIndependentSourceFramesCompared=sourceFrames,RepresentativeFramesRendered=frames,UnchangedBasePublicPlaybackRuns=0,FullClipRendersRepeated=0,NewPublicCasts=0,NewPcmSamplesMixed=0,RetainedPayloadEntriesCompared=assets,MalformedRank4MissPairsRefused=malformed,SamePcmBank=true,ExistingFullNativeProofsReused=true,PaletteAndFavoriteAdmissionExpanded=false,OriginalCpuExecuted=false,CampaignComplete=false};
    }
}
