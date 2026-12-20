using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeRuntime;

internal static class PcCopyPresentationChecks
{
    internal static object Run(PcContent content,string fixturesPath,string sourceProof,string conversionProof,string audioPath,string previousContentPath,string previousAudioPath)
    {
        var fixtureBytes=File.ReadAllBytes(fixturesPath);var fixtures=JsonSerializer.Deserialize<PcCopyPresentationSourceProbe.Fixture[]>(fixtureBytes)??throw new InvalidDataException("Missing actual Copy fixtures.");
        using var source=JsonDocument.Parse(File.ReadAllBytes(sourceProof));using var proof=JsonDocument.Parse(File.ReadAllBytes(conversionProof));
        using var parent=new PcContent(previousContentPath);var audio=new PcAudioBank(audioPath);var oldAudio=new PcAudioBank(previousAudioPath);
        var checks=0;var futures=0;var renders=0;var pcm=0;var refusals=0;var rounds=0;var observations=new List<object>();
        string Hash(byte[] b)=>Convert.ToHexString(SHA256.HashData(b));
        void Check(bool yes,string why){checks++;if(!yes)throw new InvalidOperationException(why);}
        void Step(PcSession g,Action<PcSession> input)
        {var saved=g.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Copy movie canonical predecessor");input(g);input(copy);Check(g.Save()==copy.Save(),"Copy movie exact saved public future");Check(PcSession.Restore(content,g.Save()).Save()==g.Save(),"Copy movie canonical successor");futures++;}
        string Gameplay(PcSession g)
        {var s=JsonSerializer.Deserialize<PcSave>(g.Save())!;if(s.Battle is{} b){b.SkillVisuals=null;b.Presentation=null;b.Hud=null;b.EventCursor=0;}return JsonSerializer.Serialize(s);}
        short[] Samples(PcAudioClip clip,int offset,int count)
        {var result=new short[count*2];var available=Math.Min(count,Math.Max(0,clip.Frames-offset));if(available>0)clip.Samples.AsSpan(offset*2,available*2).CopyTo(result);return result;}
        void Reject(PcSession g,Action<PcSave> mutate)
        {var s=JsonSerializer.Deserialize<PcSave>(g.Save())!;mutate(s);try{_=PcSession.Restore(content,JsonSerializer.Serialize(s));}catch(InvalidDataException){refusals++;return;}throw new InvalidOperationException("Malformed Copy movie owner admitted.");}
        Check(source.RootElement.GetProperty("Passed").GetBoolean()&&source.RootElement.GetProperty("FixtureSha256").GetString()==Hash(fixtureBytes),"Exact native Copy fixture source proof");
        Check(proof.RootElement.GetProperty("Passed").GetBoolean()&&proof.RootElement.GetProperty("IndependentSourceHashComparison").GetBoolean()&&proof.RootElement.GetProperty("ParentIdentity").GetString()==parent.Identity&&
            proof.RootElement.GetProperty("FixtureSha256").GetString()==Hash(fixtureBytes)&&proof.RootElement.GetProperty("SourceProofSha256").GetString()==Hash(File.ReadAllBytes(sourceProof)),"Copy converter used the reviewed source proof and retained parent");
        PcCopyPresentationContext.Validate(content.Data);PcCopyPresentationAudio.ValidateBank(content.Data,audio);PcCopyPresentationAudio.ValidateBank(parent.Data,oldAudio);
        var needsNewPhrase=content.Data.BattleArtwork!.Skills!.Tracks.Where(t=>t.Scene==19).Select(t=>t.Clip).Distinct().Any(i=>!oldAudio.Contains(PcBattleAudioPlayback.Key(content.Data.BattleArtwork.Skills.Clips[i].Motion)));
        var oldRefused=false;try{PcCopyPresentationAudio.ValidateBank(content.Data,oldAudio);}catch(InvalidDataException){oldRefused=true;}Check(oldRefused==needsNewPhrase,"Marked Copy owner refuses an earlier bank exactly when its finite phrase is missing");
        Check(fixtures.Length==4&&proof.RootElement.GetProperty("Contexts").GetArrayLength()==2,"Exactly two body/foe contexts, each checked with two actual-compatible native latches");
        foreach(var f in fixtures)
        {
            Check(Hash(File.ReadAllBytes(f.BeforeSave))==f.BeforeSha256&&Hash(File.ReadAllBytes(f.AfterSave))==f.AfterSha256,"Native acquisition/cast fixture bytes are unchanged");
            var row=source.RootElement.GetProperty("Rows").EnumerateArray().Single(r=>r.GetProperty("Name").GetString()==f.Name);
            var actualChosenEnemy=f.Enemies[f.SelectedEnemy].CardId;
            Check(f.Expected.CardId==1&&actualChosenEnemy==49||f.Expected.CardId==5&&actualChosenEnemy==28,
                "Reviewed actual physical target rows, preserving historical fixture label: "+f.Name+" copied="+f.Expected.CardId+" chosen="+actualChosenEnemy);
            var hashes=row.GetProperty("FrameStates").EnumerateArray().Select(r=>r.GetProperty("ArenaHash").GetString()).ToArray();
            Check(row.GetProperty("Frames").GetInt32()==350&&row.GetProperty("MorphCommandAfterFrame").GetInt32()==228&&row.GetProperty("FirstDrawOfCopiedBody").GetInt32()==229,"Actual source first-body frame and completion clock");
            var g=PcSession.Restore(content,File.ReadAllText(f.BeforeSave));Check(g.State.TestAssisted&&g.State.Party[0] is{Id:5,BodyChangeOrigin:9}&&g.State.Battle!.BodyChange is{State:2,Player:1},"Retained actual two-cast/reorder acquisition, explicitly assisted component ancestry");
            var actorBefore=g.BattleHud.Party[0];var expected=PcSession.Restore(content,File.ReadAllText(f.AfterSave));
            var parentGame=PcSession.Restore(parent,File.ReadAllText(f.BeforeSave));parentGame.CommitRound([new(0,0,1,f.SelectedEnemy)]);parentGame.BeginBattlePresentation();
            Check(parentGame.State.Battle!.Presentation is{SkillClip:null,Frames:60,PlayerIdentity:5},"Unedited previous parent retains its explicit generic Copy fallback");
            Step(g,x=>x.CommitRound([new(0,0,1,f.SelectedEnemy)]));rounds++;
            Check(Gameplay(g)==Gameplay(expected),"Exact Copy gameplay/resources/RNG/cards match the actual source-qualified native cast; only presentation annotation added");
            var battle=g.State.Battle!;var eventIndex=battle.EventCursor;Check(battle.Events[eventIndex].Kind==PcBattleEventKind.Copy,"Actual Copy event is ready, not a synthetic replacement");
            var visual=battle.SkillVisuals![eventIndex];var clipIndex=content.Data.BattleArtwork!.Skills!.Find(5,64,false,false,129,4,visual.Context,19,f.Enemies[f.SelectedEnemy].CardId);
            Check(visual is{Scene:19,Action:64,Result:4,PlayerIdentity:5}&&PcCopyPresentationContext.Copied(visual.Context)==f.Expected.CardId&&clipIndex is not null,"Actual body/foe/venue selects Scene19, retaining chosen enemy lane");
            var clip=content.Data.BattleArtwork.Skills.Clips[clipIndex!.Value];var cue=PcBattleAudioPlayback.Key(clip.Motion);var phrase=audio.Clip(cue);var fixedGameplay=Gameplay(g);
            var mixer=new PcAudioMixer(audio){Volume=1};var playback=new PcBattleAudioPlayback(audio,mixer);
            Step(g,x=>x.BeginBattlePresentation());Check(g.State.Battle!.Presentation is{SkillClip:{} selected,Frames:350,PlayerIdentity:5,EnemyAttacks:false}&&selected==clipIndex&&g.State.Battle.Presentation.EnemyIdentity==f.Enemies[f.SelectedEnemy].CardId,"Public native Copy movie begins in actual roles");
            for(var frame=0;frame<350;frame++)
            {
                Check(g.State.Battle!.Presentation!.Frame==frame,"Saved Copy frame clock");var beforeRender=g.Save();var pixels=PcBattleRenderer.Render(g);renders++;
                Check(Hash(pixels)==hashes[frame]&&pixels.AsSpan(127*256*4,256*4).IndexOfAnyExcept((byte)0)<0,"Copy full arena/actual venue/OAM/HDMA pixels match independent source at frame "+frame+" / "+f.Name);
                Check(g.Save()==beforeRender,"Copy render and display-only HUD are read-only");
                var shown=g.BattleHud.Party[0];var expectedHud=frame<229?actorBefore:actorBefore with{Id=f.Expected.CardId,Hp=f.Expected.CurrentHp,MaxHp=f.Expected.MaxHp,Bp=f.Expected.BaseBattlePower};
                Check(shown==expectedHud,"Source3D portrait/HP/BP morph at229, with original Ki retained through349");
                playback.Synchronize(g);Check(playback.ActiveCue==cue,"Actual finite Copy phrase owns native playback");
                var start=frame*PcAudioBank.SampleRate/60;var end=(frame+1)*PcAudioBank.SampleRate/60;var mixed=new short[(end-start)*2];mixer.Mix(mixed);
                Check(mixed.SequenceEqual(Samples(phrase,start,end-start)),"Copy PCM follows actual finite source timeline");pcm++;
                if(new[]{0,108,228,229,249,349}.Contains(frame))
                {
                    var restored=PcSession.Restore(content,g.Save());Check(restored.Save()==g.Save()&&restored.BattleHud.Party[0]==shown&&PcBattleRenderer.Render(restored).SequenceEqual(pixels),"Copy saved before/after3D restores the exact HUD and arena");
                    var resumedMixer=new PcAudioMixer(audio){Volume=1};var resumed=new PcBattleAudioPlayback(audio,resumedMixer);resumed.Synchronize(restored);var resumedPcm=new short[2048];resumedMixer.Mix(resumedPcm);
                    Check(resumed.ActiveCue==cue&&resumedPcm.SequenceEqual(Samples(phrase,start,1024)),"Copy saved frame resumes exact source PCM sample offset");pcm++;
                    Reject(g,s=>s.Battle!.SkillVisuals![eventIndex]=visual with{Context=PcCopyPresentationContext.Create(0,19)});
                    Reject(g,s=>s.Battle!.SkillVisuals![eventIndex]=visual with{EnemyIdentity=0});
                    Reject(g,s=>s.Battle!.Presentation!.Frames=349);
                    Reject(g,s=>s.Battle!.Hud!.Frames[eventIndex].Party[0]=actorBefore with{Id=0});
                    Step(g,x=>x.TickBattlePresentation());
                }
                else g.TickBattlePresentation();
            }
            Check(!g.BattlePresentationActive&&g.BattleHud.Party[0].Id==f.Expected.CardId&&g.BattleHud.Party[0].Ki==0,"Completion350 exposes copied body with source zeroed Ki");
            Check(Gameplay(g)==fixedGameplay,"Presentation completion changes no resolved gameplay/resources/RNG/cards");
            Check(PcSession.Restore(content,g.Save()).Save()==g.Save(),"Post-movie canonical save");
            var sceneSamples=350*PcAudioBank.SampleRate/60;var audibleTail=phrase.Samples.Skip(sceneSamples*2).Count(s=>s!=0);Check(audibleTail==0,"Measured Copy phrase has no unowned audible release after350");
            observations.Add(new{f.Name,ActualCopiedIdentity=f.Expected.CardId,ActualChosenEnemy=actualChosenEnemy,HistoricalChosen5Label=f.Expected.CardId==1,Clip=clipIndex,Frames=350,MorphFirstDraw=229,SourceHashes=hashes.Length,Cue=cue,PcmFrames=phrase.Frames,AudibleTailSamples=audibleTail,InitialBackdrop=row.GetProperty("InitialBackdrop").GetInt32(),f.NativeVenueSha256});
            Check(Hash(File.ReadAllBytes(f.BeforeSave))==f.BeforeSha256&&Hash(File.ReadAllBytes(f.AfterSave))==f.AfterSha256,"Source native fixtures remain unchanged after public playback");
        }
        return new{Passed=true,Checks=checks,ActualCopyRounds=rounds,SourceFramesRendered=renders,PcmComparisons=pcm,SavedFutures=futures,MalformedOwnersRefused=refusals,Cases=observations,AssistedNativeFixtures=true,SourceCpuExecuted=false,WholeCampaignAccepted=false};
    }
}
