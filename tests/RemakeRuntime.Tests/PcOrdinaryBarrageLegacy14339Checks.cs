using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

// No game inputs/replay: render the seven unused component clips against the
// unchanged independent14339 opaque source rasters, with actual0/2 body assets.
internal static class PcOrdinaryBarrageLegacy14339Checks
{
    internal static object Run(PcContent content,string parentContent,string nativeContext,string sourceProof,string conversionProof,string audioPath)
    {
        string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes));var contextBytes=File.ReadAllBytes(nativeContext);var proofBytes=File.ReadAllBytes(sourceProof);
        if(Hash(contextBytes)!="E779D80014985AD8777B88D83D269942648A3F71D0B083B7485E58D3D48BD743"||Hash(proofBytes)!="6221D298C2C6712EFEC84302950F3E20BC2565B62E2E1864F528DA8CAAA85E30")throw new InvalidDataException("Expected exact unchanged old14339 evidence.");
        using var native=JsonDocument.Parse(contextBytes);using var source=JsonDocument.Parse(proofBytes);using var conversion=JsonDocument.Parse(File.ReadAllBytes(conversionProof));using var parent=new PcContent(parentContent);var report=conversion.RootElement;var checks=0;var rasters=0;var audioKeys=new HashSet<string>();
        void Check(bool yes,string why){checks++;if(!yes)throw new InvalidOperationException(why);}
        Check(report.GetProperty("Passed").GetBoolean()&&report.GetProperty("SourceFormat").GetString()=="Legacy14339Raw3Flag0Weak"&&report.GetProperty("Contexts").GetArrayLength()==7&&report.GetProperty("SourceComparisons").GetArrayLength()==7&&report.GetProperty("NewRetainedSourceRenders").GetInt32()==0&&
            report.GetProperty("SourceProofSha256").GetString()==Hash(proofBytes)&&report.GetProperty("NativeContextSha256").GetString()==Hash(contextBytes)&&report.GetProperty("ActualTracksAdded").GetInt32()==0&&report.GetProperty("OldAnimationPayloadPreserved").GetBoolean()&&!report.GetProperty("MotionFieldsProvided").GetBoolean(),"Literal old-format comparison, no fabricated source motion/component data");
        var bank=content.Data.BattleArtwork!.Skills!;var oldBank=parent.Data.BattleArtwork!.Skills!;Check(JsonSerializer.Serialize(bank.Tracks)==JsonSerializer.Serialize(oldBank.Tracks),"Legacy adapter appends unused components without changing owners");
        var checkpoint=native.RootElement.GetProperty("NativeCheckpoint").GetString()!;var checkpointBytes=File.ReadAllBytes(checkpoint);var checkpointHash=Hash(checkpointBytes);Check(checkpointHash=="11F7D0214AB6E02B068F44E1280E712B481E7F9438079A1D4EE82B52A6332EDB","Exact old native predecessor retained");
        var game=PcSession.Restore(content,Encoding.UTF8.GetString(checkpointBytes));var before=game.Save();Check(PcSession.Restore(content,before).Save()==before,"Old native predecessor remains canonical under additive content");var audio=new PcAudioBank(audioPath);var visited=new HashSet<(int,int)>();var branches=new List<object>();
        foreach(var binding in report.GetProperty("Contexts").EnumerateArray())
        {
            var rank=binding.GetProperty("Rank").GetInt32();var modifier=binding.GetProperty("Modifier").GetInt32();Check(rank is 0 or 1&&modifier is >=1 and <=4&&!(rank==1&&modifier==4)&&visited.Add((rank,modifier)),"Exactly seven missing positive weak profiles");
            var row=source.RootElement.GetProperty("Cases").EnumerateArray().Single(r=>r.GetProperty("Actor").GetInt32()==0&&r.GetProperty("Action").GetInt32()==3&&r.GetProperty("Hits").GetInt32()==1&&r.GetProperty("Rank").GetInt32()==rank&&r.GetProperty("Modifier").GetInt32()==modifier);
            var clipIndex=binding.GetProperty("NativeClip").GetInt32();Check(clipIndex>=oldBank.Clips.Length&&clipIndex<bank.Clips.Length,"New split clip is additive");var clip=bank.Clips[clipIndex];var expected=row.GetProperty("FrameHashes");
            Check(clip.Motion.Frames.Length==row.GetProperty("Frames").GetInt32()&&clip.Motion.Frames.Length==expected.GetArrayLength()&&clip.Motion.Cues.SequenceEqual(row.GetProperty("Sounds").Deserialize<PcMotionCue[]>()!),"Independent exact legacy clock/cues");
            Check(binding.GetProperty("CompleteActorSpritesBaked").GetInt32()==0&&binding.GetProperty("CompleteArenaImagesBaked").GetInt32()==0&&!binding.GetProperty("MotionFieldsProvided").GetBoolean(),"Native bodies/live terrain bind without pair or venue images");
            for(var frame=0;frame<clip.Motion.Frames.Length;frame++)
            {
                var actual=PcOrdinaryBarrageRenderer.Render(content,clip,frame,0,2,7,includeTerrain:true);Check(Hash(actual)==expected[frame].GetString(),$"Legacy native opaque arena differs r{rank}/m{modifier}/frame{frame}");rasters++;
                if(frame==0||frame==clip.Motion.Frames.Length/2||frame==clip.Motion.Frames.Length-1)
                {Check(game.Save()==before&&PcSession.Restore(content,before).Save()==before,"Direct component rendering does not mutate the retained native state");Check(actual.AsSpan((PcBattleRenderer.Height-1)*PcBattleRenderer.Width*4).ToArray().All(b=>b==0),"Source HDMA HUD row remains transparent");}
            }
            var cue=PcBattleAudioPlayback.Key(clip.Motion);audioKeys.Add(cue);Check(audio.Contains(cue),"Existing bank retains the exact legacy finite phrase");var phrase=audio.Clip(cue);var release=PcMotionAudioReleaseData.Release(clip.Motion);Check(phrase.LoopStart is null&&phrase.Frames==release.PcmFrames,"Existing finite phrase/release profile remains qualified");
            branches.Add(new{Hits=1,RawRank=rank,Modifier=modifier,Frames=clip.Motion.Frames.Length,NativeClip=clipIndex,FiniteCue=cue,FullSourceRgbaCompared=true,IndependentMotionFieldsInvented=false});
        }
        Check(visited.Count==7&&Hash(File.ReadAllBytes(checkpoint))==checkpointHash&&Hash(File.ReadAllBytes(nativeContext))==Hash(contextBytes)&&Hash(File.ReadAllBytes(sourceProof))==Hash(proofBytes),"Complete legacy7 qualification with immutable inputs");
        return new{Passed=true,Checks=checks,NativeSourceRasters=rasters,Profiles=branches,ExistingFiniteCueKeys=audioKeys.Order().ToArray(),NewSourceVmRuns=0,PublicGameplayInputs=0,SourceMotionFieldsProvided=false,CompleteActorSpritesBaked=0,CompleteArenaImagesBaked=0,ModernEvidenceSchemaWeakened=false,OriginalCpuExecuted=false,RuntimeRomRequired=false,GameWindowOpened=false,AudioDeviceOpened=false,PlayerFilesTouched=false,EarnedCampaignCheckpoint=false,CampaignComplete=false};
    }
}
