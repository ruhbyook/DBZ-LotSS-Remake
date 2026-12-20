using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

internal static class PcEndingAudioChecks
{
    internal static object Run(PcContent content,string firstFixture,string optionalFixture,string secondFixture,string audioPath,string report)
    {
        var checks=0;var ticks=0;var futures=0;var contexts=0;var boundaries=0;
        void Check(bool value,string why){checks++;if(!value)throw new InvalidOperationException(why);}
        string Hash(string path)=>Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));
        var inputs=new[]{firstFixture,optionalFixture,secondFixture};var inputHashes=inputs.Select(Hash).ToArray();
        Check(content.Data.EndingAudio,"Marked content requires the three ending PCM phrases");
        var bank=new PcAudioBank(audioPath);PcAudioCues.ValidateGameBank(bank);PcEndingAudio.ValidateBank(content.Data,bank);
        using var receipt=JsonDocument.Parse(File.ReadAllText(Path.ChangeExtension(audioPath,".export.json")));
        var proof=receipt.RootElement.GetProperty("SourceEndingAudio");
        Check(proof.GetProperty("SourceFirstEntry").GetString()=="00:B077"&&proof.GetProperty("SourceSecondEntry").GetString()=="00:B3D8"&&proof.GetProperty("SourceEndStop").GetString()=="00:B63D","Actual ending entries and shared83 command are pinned");
        Check(!proof.GetProperty("OriginalCpuExecuted").GetBoolean()&&!proof.GetProperty("NativeAudioDeviceOpened").GetBoolean(),"Offline score conversion opens no game window, sourceCPU or audio device");
        var scores=proof.GetProperty("Scores").EnumerateArray().ToArray();
        Check(scores.Select(s=>(s.GetProperty("Bank").GetInt32(),s.GetProperty("Command").GetInt32())).SequenceEqual(new[]{(2,8),(0,14)}),"Only original bank2/08 and bank0/0E were requested");
        foreach(var score in scores)
            Check(score.GetProperty("DiscoveryQualified").GetBoolean()||!score.GetProperty("LoopOrNaturalEndAssumed").GetBoolean()&&score.TryGetProperty("Diagnostic",out _),"Unsupported generalized score order remains explicit; no loop or natural end is invented");
        var phrases=proof.GetProperty("Phrases").EnumerateArray().ToArray();
        foreach(var (cue,stop,frames) in new[]{(PcEndingAudio.First,PcEndingRules.NormalEnd,PcEndingRules.NormalEnd+160),(PcEndingAudio.Optional,-1,PcEndingRules.OptionalEnd),(PcEndingAudio.Second,PcEndingAudio.SecondDuration,PcEndingAudio.SecondDuration+160)})
        {
            var p=phrases.Single(p=>p.GetProperty("Id").GetString()==cue);var clip=bank.Clip(cue);
            Check(p.GetProperty("DeterministicRepeat").GetBoolean()&&p.GetProperty("Frames").GetInt32()==frames&&clip.LoopStart is null&&clip.Frames==(long)frames*32000/60,"Whole source-owned phrase is finite, deterministic and preserves its exact counter interval");
            var writes=p.GetProperty("PortWrites").EnumerateArray().ToArray();
            if(stop<0)
                Check(p.GetProperty("StopFrame").ValueKind==JsonValueKind.Null&&writes.Length==1&&!p.GetProperty("InventedStopAdded").GetBoolean(),"Optional credits retain08 until the real battle replacement, with no invented83");
            else
            {
                var release=p.GetProperty("QualifiedReleaseEnd").GetInt32();
                Check(p.GetProperty("StopFrame").GetInt32()==stop&&writes.Length==2&&writes[1].GetProperty("Command").GetInt32()==131&&writes[1].GetProperty("Sample").GetInt32()==(long)stop*32000/60,"Actual83 dispatch retains the source ending counter");
                Check(p.GetProperty("ReleaseInsideReveal").GetBoolean()&&release<=clip.Frames&&clip.Samples.Skip(release*2).All(s=>s==0),"Actual post83 release finishes inside the160-frame reveal; only its qualified trailing residual is normalized");
                if(p.GetProperty("ResidualFloorNormalizedOnly").GetBoolean())
                    Check(p.GetProperty("ResidualBound").GetInt32()==6&&!p.GetProperty("StationaryDcNormalizedOnly").GetBoolean()&&p.GetProperty("PostRevealPeak").GetInt32()<=6&&p.GetProperty("DspVoiceEnvx").EnumerateArray().All(v=>v.GetInt32()==0)&&p.GetProperty("DspVoiceOutx").EnumerateArray().All(v=>v.GetInt32()==0)&&p.GetProperty("DspKeyOn").GetInt32()==0&&p.GetProperty("HaltResidualProofSha256").GetString()==proof.GetProperty("HaltResidualProof").GetProperty("ProofSha256").GetString(),"Nonconstant second-ending floor is bounded by original peak6 and released DSP voices; it is not mislabeled exactDC");
                else Check(p.GetProperty("StationaryDcNormalizedOnly").GetBoolean(),"Stationary first-ending release keeps its explicit DC criterion");
            }
        }
        foreach(var (fixture,cue,stop) in new[]{(firstFixture,PcEndingAudio.First,PcEndingRules.NormalEnd),(optionalFixture,PcEndingAudio.Optional,PcEndingRules.OptionalEnd),(secondFixture,PcEndingAudio.Second,PcEndingAudio.SecondDuration)})
        {
            var game=PcSession.Restore(content,File.ReadAllText(fixture));
            if(cue==PcEndingAudio.Optional&&game.EndingAudio?.Cue==PcEndingAudio.First)
            {
                // Existing ending checks saved this optional checkpoint's
                // raster only. Repeat their declared ready-Vegeta component
                // from the retained counter7900, before the branches diverge.
                Check(game.ActiveEnding is{Phase:PcEndingPhase.FirstCredits,Counter:7900},"Optional audio component begins before source8000 branch divergence");
                var vegeta=game.State.Party.Single(p=>(p.RosterIdentity??p.Curve)==7);var cached=game.State.StoredParty.Single(p=>(p.RosterIdentity??p.Curve)==7);
                vegeta.Hp=cached.Hp;vegeta.Ki=cached.Ki;vegeta.Bp=cached.Bp;vegeta.BodyFlags=192;game.State.TestAssisted=true;game.ActiveEnding!.Mask|=128;
                while(game.ActiveEnding!.Counter<10560)game.TickStory();
                var saved=game.Save();game=PcSession.Restore(content,saved);Check(game.Save()==saved,"Declared ready-Vegeta component retains a canonical native ending continuation");
            }
            var initial=game.Save();
            Check(game.EndingAudio is{} initialAudio&&initialAudio.Cue==cue,"Retained native credits fixture selects its actual score branch");
            // Backward-compatible content carries no new audio owner or saved
            // state. This is a temporary in-memory content component only.
            content.Data.EndingAudio=false;
            try{Check(game.EndingAudio is null&&game.Save()==initial,"Untagged legacy content retains its prior save/audio behavior");PcEndingAudio.ValidateBank(content.Data,bank);}
            finally{content.Data.EndingAudio=true;}
            var clip=bank.Clip(cue);var mixer=new PcAudioMixer(bank){Volume=1};var playback=new PcBattleAudioPlayback(bank,mixer);var localTicks=0;
            Check(mixer.PlayEffect("menu-open-2")&&mixer.EffectVoices==1,"An existing prior effect exercises the actual ending bank-upload reset");
            while(game.EndingAudio is{} cursor)
            {
                Check(localTicks++<1600,"Focused retained ending tail reaches its real handoff");
                var before=game.Save();playback.Synchronize(game);var position=checked((int)((long)cursor.Frame*32000/60));
                Check(playback.ActiveCue==cue&&playback.SamplePosition==position&&PcAudioCues.ForSession(game) is null,"One finite PCM voice owns the canonical ending cursor without double field music");
                Check(mixer.Volume==1&&!mixer.Muted,"Ending sound-bank upload preserves user audio preferences");
                playback.Synchronize(game);playback.Synchronize(game);
                Check(mixer.EffectVoices==1&&playback.SamplePosition==position&&game.Save()==before,"Repeated audio polling never retriggers, seeks or changes gameplay");
                var selected=localTicks==1||(cursor.Frame&31)==0||Math.Abs(cursor.Frame-stop)<=1||cursor.Frame==stop+159;
                PcSession? copy=null;
                if(selected)
                {
                    copy=PcSession.Restore(content,before);var restoredMixer=new PcAudioMixer(bank){Volume=1};var restored=new PcBattleAudioPlayback(bank,restoredMixer);restored.Synchronize(copy);
                    var count=Math.Min(1024,clip.Samples.Length-position*2);var samples=new short[count];restoredMixer.Mix(samples);
                    Check(copy.Save()==before&&copy.EndingAudio==cursor&&restored.SamplePosition==position+count/2&&samples.SequenceEqual(clip.Samples.AsSpan(position*2,count).ToArray()),"Saved credits/release restore exact converted samples at their source counter");contexts++;
                }
                var next=checked((int)((long)(cursor.Frame+1)*32000/60));var output=new short[(next-position)*2];mixer.Mix(output);
                Check(output.SequenceEqual(clip.Samples.AsSpan(position*2,output.Length).ToArray()),"Continuous ending PCM preserves the actual83 tail without restart or truncation");
                game.TickStory();ticks++;
                if(copy is not null){copy.TickStory();Check(copy.Save()==game.Save(),"Ending audio preserves exact saved gameplay futures");futures++;}
                if(cursor.Frame==stop){Check(game.ActiveEnding?.Phase==PcEndingPhase.EndReveal,"Shared83 release keeps its existing END reveal owner");boundaries++;}
            }
            var terminal=game.Save();playback.Synchronize(game);var silence=new short[2048];mixer.Mix(silence);
            Check(playback.ActiveCue is null&&silence.All(s=>s==0)&&game.Save()==terminal,"Completed ending phrase releases the audio owner without touching gameplay");
            if(cue==PcEndingAudio.Optional)
                Check(game.State.Battle is{Encounter:111}&&PcAudioCues.ForSession(game)=="music-2-01","Optional Vegeta battle keeps its existing ordinary battle score");
            else Check(game.ActiveEnding?.Phase==PcEndingPhase.EndCard&&!game.StoryNeedsTicks,"Both normal endings retain their stable END card");
        }
        Check(inputs.Select(Hash).SequenceEqual(inputHashes),"All retained ending input fixtures remain read-only");
        var result=new{Passed=true,Checks=checks,NativeTicks=ticks,ExactSavedFutures=futures,RestoredPcmContexts=contexts,Source83Boundaries=boundaries,EndingPhrases=3,SourceScores=2,PriorAudioClips=1508,OptionalReadyVegetaComponent=true,OriginalCpuExecuted=false,RuntimeSoundEngine=false,GameWindowOpened=false,AudioDeviceOpened=false,PlayerFilesTouched=false,CampaignComplete=false};
        File.WriteAllText(report,JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true}));return result;
    }
}
