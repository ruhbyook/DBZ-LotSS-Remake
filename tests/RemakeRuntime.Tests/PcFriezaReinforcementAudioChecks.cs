using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

internal static class PcFriezaReinforcementAudioChecks
{
    internal static object Run(PcContent content,string entryFixture,string audioPath,string report)
    {
        var checks=0;var futures=0;var contexts=0;var ticks=0;
        void Check(bool value,string why){checks++;if(!value)throw new InvalidOperationException(why);}
        string Hash(string path)=>Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));
        var inputHash=Hash(entryFixture);var game=PcSession.Restore(content,File.ReadAllText(entryFixture));
        Check(game.State.Story?.Frieza?.Combat is{Phase:PcFriezaCombatPhase.ReinforcementPlayback,Timer:0}&&game.FriezaReinforcementAudioFrame==0,"Actual saved reinforcement entry owns its canonical PCM cursor");
        var bank=new PcAudioBank(audioPath);PcAudioCues.ValidateGameBank(bank);PcFriezaReinforcementAudio.ValidateBank(content.Data,bank);
        var clip=bank.Clip(PcFriezaReinforcementAudio.Cue);using var receipt=JsonDocument.Parse(File.ReadAllText(Path.ChangeExtension(audioPath,".export.json")));
        var proof=receipt.RootElement.GetProperty("SourceFriezaReinforcementAudio");
        Check(proof.GetProperty("Bank").GetInt32()==2&&proof.GetProperty("Port").GetInt32()==1&&proof.GetProperty("OrderedDuplicateFrameRequests").GetBoolean(),"Source bank2 ordered effect phrase is qualified");
        var cues=proof.GetProperty("Cues").EnumerateArray().Select(c=>(c.GetProperty("Frame").GetInt32(),c.GetProperty("Command").GetInt32())).ToArray();
        Check(cues.SequenceEqual(new[]{(0,128),(0,17),(53,31),(97,128)}),"Both frame-zero requests and actual initializer reset retain source order");
        var writes=proof.GetProperty("PortWrites").EnumerateArray().Select(c=>(c.GetProperty("Frame").GetInt32(),c.GetProperty("Command").GetInt32())).ToArray();
        Check(writes.SequenceEqual(new[]{(0,128),(1,17),(2,0),(53,31),(54,0),(97,128),(98,0)}),"Actual driver echo dispatches17 after reset and preserves both releases");
        Check(proof.GetProperty("SourceInitializerResetAddress").GetString()=="00:8B3C"&&proof.GetProperty("SourceInitializerResetFrame").GetInt32()==97&&!proof.GetProperty("InventedEndStopAdded").GetBoolean()&&!proof.GetProperty("MusicPortTouched").GetBoolean(),"Real initializer stop preserves source music40 semantics");
        var release=proof.GetProperty("NonDcReleaseEnd").GetInt32();
        Check(release>PcFriezaReinforcementAudio.MovieSamples&&release<=PcFriezaReinforcementAudio.ReturnSamples&&proof.GetProperty("PostResetReleaseBeforeDialogue").GetBoolean(),"Post-reset audible tail survives97 and finishes before the real33-frame return releases dialogue");
        Check(clip.Samples.Skip(PcFriezaReinforcementAudio.MovieSamples*2).Take((release-PcFriezaReinforcementAudio.MovieSamples)*2).Any(s=>s!=0)&&clip.Samples.Skip(release*2).All(s=>s==0),"Actual post-reset samples are retained with their natural zero release");
        var mixer=new PcAudioMixer(bank){Volume=1};var playback=new PcBattleAudioPlayback(bank,mixer);
        var selected=new HashSet<int>{0,1,52,53,54,96,97,98,129};
        for(var frame=0;frame<130;frame++)
        {
            Check(game.FriezaReinforcementAudioFrame==frame&&game.StoryNeedsTicks,"Movie and return share one saved finite audio clock");
            Check(frame<97?game.State.Story!.Frieza!.Combat!.Phase==PcFriezaCombatPhase.ReinforcementPlayback:game.State.Story!.Frieza!.Combat!.Phase==PcFriezaCombatPhase.ReinforcementReturn,"Source reset boundary changes only the native presentation phase");
            var saved=game.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved&&copy.FriezaReinforcementAudioFrame==frame,"Restored movie/return retains exact PCM clock without new save fields");
            Check(PcAudioCues.ForSession(game) is null,"Effect hookup does not guess a replacement for source music control40");
            playback.Synchronize(game);var position=checked(frame*PcAudioBank.SampleRate/60);
            Check(playback.ActiveCue==PcFriezaReinforcementAudio.Cue&&playback.SamplePosition==position,"Live phrase remains aligned to every native movie/return frame");
            var voices=mixer.EffectVoices;playback.Synchronize(game);playback.Synchronize(game);
            Check(mixer.EffectVoices==voices&&playback.SamplePosition==position&&game.Save()==saved,"Repeated audio polling cannot retrigger the phrase or mutate gameplay");
            if(selected.Contains(frame))
            {
                var restoredMixer=new PcAudioMixer(bank){Volume=1};var restored=new PcBattleAudioPlayback(bank,restoredMixer);restored.Synchronize(copy);
                Check(restored.ActiveCue==playback.ActiveCue&&restored.SamplePosition==position,"Saved PCM restores exactly across17,31,97-reset and return boundaries");
                var samples=new short[1024];restoredMixer.Mix(samples);
                Check(samples.SequenceEqual(clip.Samples.AsSpan(position*2,samples.Length).ToArray()),"Restored source phrase samples match converted PCM exactly");contexts++;
            }
            var next=checked((frame+1)*PcAudioBank.SampleRate/60);var output=new short[(next-position)*2];mixer.Mix(output);
            Check(output.SequenceEqual(clip.Samples.AsSpan(position*2,output.Length).ToArray()),"Continuous PCM preserves the queued effects and post-reset tail without seeking or trimming");
            game.TickStory();copy.TickStory();Check(game.Save()==copy.Save()&&PcSession.Restore(content,game.Save()).Save()==game.Save(),"Audio integration preserves exact canonical gameplay futures");futures++;ticks++;
        }
        Check(!game.FriezaReinforcementActive&&game.FriezaReinforcementAudioFrame is null&&game.State.Dialogue?.Script==272,"All130 native ticks finish before message272 takes control");
        var final=game.Save();playback.Synchronize(game);var tail=new short[2048];mixer.Mix(tail);
        var reloadedMixer=new PcAudioMixer(bank){Volume=1};var reloaded=new PcBattleAudioPlayback(bank,reloadedMixer);reloaded.Synchronize(PcSession.Restore(content,final));var reloadedSamples=new short[2048];reloadedMixer.Mix(reloadedSamples);
        Check(playback.ActiveCue is null&&tail.All(s=>s==0)&&reloadedSamples.All(s=>s==0)&&game.Save()==final,"Live and restored dialogue handoffs both follow the completed source release");
        Check(Hash(entryFixture)==inputHash,"Qualified scene fixture is read-only");
        var result=new{Passed=true,Checks=checks,ExactSavedFutures=futures,RestoredPcmContexts=contexts,NativeTicks=ticks,MovieFrames=97,ReturnFrames=33,OrderedSourceRequests=4,InitialEffect17DispatchFrame=1,Effect31Frame=53,SourceResetFrame=97,PostResetReleaseEnd=release,MovieStereoFrames=PcFriezaReinforcementAudio.MovieSamples,ReturnStereoFrames=PcFriezaReinforcementAudio.ReturnSamples,SourceMusic40Unchanged=true,OriginalCpuExecuted=false,RuntimeSoundEngine=false,AudioDeviceOpened=false,GameWindowOpened=false,PlayerFilesTouched=false,CampaignComplete=false};
        File.WriteAllText(report,JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true}));return result;
    }
}
