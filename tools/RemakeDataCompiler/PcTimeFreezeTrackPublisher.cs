using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

// Data-only admission after independent66 and80 native component acceptance.
// No source drawing, clip generation, body or venue raster is performed here.
public static class PcTimeFreezeTrackPublisher
{
    // acceptanceInputs={Source66:path,Source80:path,Native66:path,Native80:path}
    public static void Upgrade(string previous,string componentReport,string acceptanceInputs,string destination)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial")||File.Exists(destination+".time-freeze-tracks.json"))throw new IOException("Choose fresh Time Freeze track outputs.");
        string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes));
        var parentBytes=File.ReadAllBytes(previous);var parentHash=Hash(parentBytes);var reportBytes=File.ReadAllBytes(componentReport);using var componentDocument=JsonDocument.Parse(reportBytes);var component=componentDocument.RootElement;
        if(!component.GetProperty("Passed").GetBoolean()||component.GetProperty("ContentSha256").GetString()!=parentHash||component.GetProperty("ActualTracksAdded").GetInt32()!=0||component.GetProperty("NewClips").GetInt32()!=1||!component.GetProperty("OldAnimationPayloadPreserved").GetBoolean()||!component.GetProperty("ExistingOwnerTracksUnchanged").GetBoolean()||component.GetProperty("CompleteActorSpritesBaked").GetInt32()!=0||component.GetProperty("CompleteArenaImagesBaked").GetInt32()!=0||component.GetProperty("SourceComparisons").EnumerateArray().Any(r=>!r.GetProperty("Passed").GetBoolean()))throw new InvalidDataException("Expected the qualified unused Time Freeze component package.");
        var contexts=component.GetProperty("Contexts").EnumerateArray().ToArray();var clipIndices=contexts.Select(r=>r.GetProperty("NativeClip").GetInt32()).Distinct().ToArray();
        if(contexts.Length!=5||clipIndices.Length!=1||contexts.Any(r=>!r.GetProperty("SourceEqual").GetBoolean()||r.GetProperty("Frames").GetInt32()!=173||r.GetProperty("Actor").GetInt32()!=37||r.GetProperty("Target").GetInt32()!=66||r.GetProperty("SourceProofSha256").GetString()!="F51C7477F18F6417DF02611701D68E865E5BE13F980DAD5B05023BB2323FA47A"))throw new InvalidDataException("Expected five source profiles using one unchanged shared clip.");
        var inputsBytes=File.ReadAllBytes(acceptanceInputs);using var inputsDocument=JsonDocument.Parse(inputsBytes);var inputs=inputsDocument.RootElement;var usedInputs=new List<object>();
        JsonDocument Open(string role,string? requiredSha=null)
        {
            var path=inputs.GetProperty(role).GetString()!;var bytes=File.ReadAllBytes(path);var sha=Hash(bytes);if(requiredSha is not null&&sha!=requiredSha)throw new InvalidDataException("Changed Time Freeze qualification input: "+role);usedInputs.Add(new{Role=role,Path=path,Sha256=sha});return JsonDocument.Parse(bytes);
        }
        using var aDocument=Open("Source66","F51C7477F18F6417DF02611701D68E865E5BE13F980DAD5B05023BB2323FA47A");
        using var bDocument=Open("Source80","251888BE80ACD36466E45E1DD780F9A5AC1241AD46DD4D218A0D77885B773B22");
        using var native66Document=Open("Native66","8A48984D6F0F15122DB36934A92197EED118FA78D8A474BE91AC79D40F72C3F7");
        using var native80Document=Open("Native80");var native66=native66Document.RootElement;var native80=native80Document.RootElement;
        var index=clipIndices[0];
        if(!native66.GetProperty("Passed").GetBoolean()||native66.GetProperty("NativeClip").GetInt32()!=index||native66.GetProperty("StrictNativeSourceFrames").GetInt32()!=173||
            !native80.GetProperty("Passed").GetBoolean()||native80.GetProperty("ContentSha256").GetString()!=parentHash||native80.GetProperty("NativeClip").GetInt32()!=index||native80.GetProperty("ActualRecipient").GetInt32()!=80||native80.GetProperty("SourceFrames").GetInt32()!=173||native80.GetProperty("StrictNativeSourceFrames").GetInt32()!=173||native80.GetProperty("IsolatedBodyRgbaComparisons").GetInt32()!=346||native80.GetProperty("SourcePoseOffsetComparisons").GetInt32()!=346||native80.GetProperty("DifferentRecipientBodyFrames").GetInt32()!=60||native80.GetProperty("Retained66NativeProofSha256").GetString()!="8A48984D6F0F15122DB36934A92197EED118FA78D8A474BE91AC79D40F72C3F7"||native80.GetProperty("SourceProofSha256").GetString()!="251888BE80ACD36466E45E1DD780F9A5AC1241AD46DD4D218A0D77885B773B22")throw new InvalidDataException("Both actual body bindings require strict native source acceptance on the existing clip.");
        var a=aDocument.RootElement;var b=bDocument.RootElement;
        foreach(var proof in new[]{a,b})if(!proof.GetProperty("Passed").GetBoolean()||proof.GetProperty("NativeLibraryCalls").GetInt32()!=0||proof.GetProperty("OriginalCpuExecuted").GetBoolean()||proof.GetProperty("Actor").GetInt32()!=37||proof.GetProperty("Action").GetInt32()!=34||proof.GetProperty("Map").GetInt32()!=16||proof.GetProperty("Flags").GetInt32()!=1||proof.GetProperty("Air").GetBoolean()||proof.GetProperty("Encounter").GetInt32()!=77||proof.GetProperty("RawFlow14C7").GetInt32()!=0||!proof.GetProperty("StatusApplicationAfterMovie").GetBoolean())throw new InvalidDataException("Time Freeze source owner changed.");
        var left=a.GetProperty("Cases")[0];var right=b.GetProperty("Cases")[0];if(left.GetProperty("Target").GetInt32()!=66||right.GetProperty("Target").GetInt32()!=80)throw new InvalidDataException("Expected the two actual recipients.");
        bool Equal(JsonElement x,JsonElement y)=>JsonSerializer.Serialize(x)==JsonSerializer.Serialize(y);
        string[] sharedFields=["Frames","MotionFields","Sounds","PlaneChanges","PaletteEvents","SourceCommandSites"];
        if(sharedFields.Any(f=>!Equal(left.GetProperty(f),right.GetProperty(f))))throw new InvalidDataException("Alternate recipient changed the source motion/effect/plane plan.");
        var leftFrames=left.GetProperty("FrameHashes");var rightFrames=right.GetProperty("FrameHashes");
        if(leftFrames.GetArrayLength()!=173||rightFrames.GetArrayLength()!=173||!Enumerable.Range(0,173).Where(frame=>!Equal(leftFrames[frame],rightFrames[frame])).SequenceEqual(Enumerable.Range(113,60)))throw new InvalidDataException("Only the sixty actual recipient-body frames should differ.");
        string[] sharedComponents=["FrontEffects","BackEffects","BackgroundOnlySha256","DynamicBackgroundOnlySha256","LayoutCandidateTerrainMask","LayoutCandidateDynamicMask","Backdrop","EnemyCgram","EnemyWorkingPalette","EnemyPulse"];
        for(var frame=0;frame<173;frame++)
        {
            var x=left.GetProperty("DrawComponents")[frame].GetProperty("Components");var y=right.GetProperty("DrawComponents")[frame].GetProperty("Components");
            if(sharedComponents.Any(f=>!Equal(x.GetProperty(f),y.GetProperty(f)))||!Equal(x.GetProperty("BodyOnly").EnumerateArray().Single(r=>r.GetProperty("Lane").GetInt32()==2),y.GetProperty("BodyOnly").EnumerateArray().Single(r=>r.GetProperty("Lane").GetInt32()==2)))throw new InvalidDataException("Alternate recipient changed Guldo or the shared BG/effect components.");
        }
        using var parent=new PcContent(previous);var data=parent.Data;var bank=data.BattleArtwork!.Skills!;var original=bank.Tracks.ToArray();
        if(original.Any(t=>t.Scene==PcTimeFreezeContext.Scene)||(uint)index>=bank.Clips.Length||PcBattleAudioPlayback.Key(bank.Clips[index].Motion)!=PcTimeFreezeAudio.Cue)throw new InvalidDataException("Expected an unused matching Time Freeze clip.");
        bank.Tracks=original.Append(new PcSkillTrack(37,34,true,false,1,PcTimeFreezeContext.Result,index){Scene=PcTimeFreezeContext.Scene,Context=PcTimeFreezeContext.Context}).ToArray();PcTimeFreezeContext.Validate(data);
        if(!original.SequenceEqual(bank.Tracks.Take(original.Length)))throw new InvalidDataException("Existing battle selectors changed.");
        data.PreviousContentIdentities=data.PreviousContentIdentities.Append(parent.Identity).Distinct().ToArray();Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);var preserved=0;
        using(var input=ZipFile.OpenRead(previous))using(var output=ZipFile.Open(destination+".partial",ZipArchiveMode.Create))
        {
            foreach(var entry in input.Entries){if(entry.FullName=="game.json")continue;using var from=entry.Open();using var to=output.CreateEntry(entry.FullName,CompressionLevel.Fastest).Open();from.CopyTo(to);preserved++;}
            var clips=bank.Clips;var images=data.Images;bank.Clips=[];data.Images=images.Select(i=>i with{Priority=null,Columns=null}).ToList();try{using var entry=output.CreateEntry("game.json",CompressionLevel.Fastest).Open();JsonSerializer.Serialize(entry,data);}finally{bank.Clips=clips;data.Images=images;}
        }
        File.Move(destination+".partial",destination);File.WriteAllText(destination+".time-freeze-tracks.json",JsonSerializer.Serialize(new{Passed=true,ParentSha256=parentHash,ContentSha256=Hash(File.ReadAllBytes(destination)),ComponentReport=componentReport,ComponentReportSha256=Hash(reportBytes),AcceptanceInputsSha256=Hash(inputsBytes),Inputs=usedInputs,NativeClip=index,Frames=173,Recipients=new[]{66,80},NewTracks=1,NewClips=0,NewImages=0,NewCueKeys=0,FramesRerendered=0,ExistingTrackPrefixUnchanged=true,AllImageAnimationAudioEntriesUnchanged=true,PreservedEntries=preserved,SharedMotionEffectsPlanesAndGuldoBodyEqual=true,TargetBodyDifferenceRetained=true,CardAttackSampleValuesNotRuntimeGuards=true,RuntimeOwnerConnected=true,PublicNativeAcceptancePending=true,OriginalCpuExecuted=false,FullStatusPresentationComplete=false},new JsonSerializerOptions{WriteIndented=true}));
    }
}
