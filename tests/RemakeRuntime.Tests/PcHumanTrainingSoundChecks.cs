using System.Text.Json;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeRuntime;

internal static class PcHumanTrainingSoundChecks
{
    internal static object Run(PcContent content,string reference,string sourceRoot,string visualSource,string earlierSource,string audioPath,string report)
    {
        var snapshots=new Dictionary<int,string>();var phraseVariants=0;var checks=0;var futures=0;var sourceFrames=0;var sourceEvents=0;var cases=0;var guards=0;var pcmChecks=0;
        void Check(bool ok,string why){checks++;if(!ok)throw new InvalidOperationException(why);}
        PcSession Fixture(int speed=0,int parity=0)
        {
            var g=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;g.SetTextSpeed(speed);g.State.Party.Single(p=>p.Curve==0).Hp=0;
            g.State.Story=new(){Stage=PcStoryStage.RaditzAftermath,Scene=new(){Kind=PcEarlySceneKind.HumanTraining}};
            g=PcSession.Restore(content,g.Save());g.State.Story!.Scene!.HumanTraining!.Audio!.ClockParity=parity;return g;
        }
        PcHumanTrainingPlayback Playback(PcSession g)=>g.State.Story!.Scene!.HumanTraining!;
        string Resources(PcSession g)=>JsonSerializer.Serialize(new{g.State.Party,g.State.StoredParty,g.State.Inventory,g.State.Zeni,g.State.AttackRandom,g.State.DefenseRandom});
        void Future(PcSession g,Action<PcSession> command)
        {var save=g.Save();var copy=PcSession.Restore(content,save);Check(save==copy.Save(),"Canonical training sound save");command(g);command(copy);Check(g.Save()==copy.Save(),"Exact saved training sound future");futures++;}
        void Reject(PcSession g,Action<PcHumanTrainingAudio> edit)
        {var s=JsonSerializer.Deserialize<PcSave>(g.Save())!;edit(s.Story!.Scene!.HumanTraining!.Audio!);try{PcSession.Restore(content,JsonSerializer.Serialize(s));}catch(InvalidDataException){guards++;return;}throw new InvalidOperationException("Malformed training sound state accepted");}
        void Compare(string path,int speed,int parity)
        {
            using var document=JsonDocument.Parse(File.ReadAllText(path));var root=document.RootElement;var frames=root.GetProperty("Frames").GetInt32();
            var expected=root.GetProperty("Sounds").EnumerateArray().Select(x=>new PcHumanTrainingAudioEvent(x.GetProperty("Frame").GetInt32(),x.GetProperty("Command").GetInt32())).ToArray();
            var prompts=root.GetProperty("Prompts").EnumerateArray().Select(x=>x.GetProperty("Frame").GetInt32()).ToHashSet();var soundFrames=expected.Select(x=>x.Clock).ToHashSet();
            var g=Fixture(speed,parity);var resources=Resources(g);
            for(var frame=0;frame<frames;frame++)
            {
                if(frame>0)
                {
                    if(prompts.Contains(frame))Check(g.ConfirmHumanTrainingDialogue(),"Source audio input is a real ready acknowledgement");
                    if(frame%43==0||soundFrames.Contains(frame)||prompts.Contains(frame))Future(g,x=>x.TickStory());else g.TickStory();
                }
                Check(g.HumanTrainingActive,"Source audio scene remains owned");
                if(cases==0&&Playback(g).Age==0&&Playback(g).Transition is null)snapshots.TryAdd(Playback(g).Phase,g.Save());
                var actual=Playback(g).Audio!.Events;
                Check(actual.SequenceEqual(expected.Where(x=>x.Clock<=frame)),$"Source training sound order/time differs at speed{speed}/parity{parity}/frame{frame}: "+JsonSerializer.Serialize(actual));
                Check(Resources(g)==resources,"Sound requests preserve gameplay records and RNG");sourceFrames++;
            }
            Check(Playback(g).Audio!.Events.Count==27&&Playback(g).Audio!.Events.Count(x=>x.Command==2)==4,"Twenty-three impacts and four real acknowledgements");
            sourceEvents+=expected.Length;cases++;
        }
        for(var speed=0;speed<5;speed++)Compare(Path.Combine(sourceRoot,$"speed-{speed}-clock-0","source.json"),speed,0);
        Compare(Path.Combine(sourceRoot,"speed-0-clock-1","source.json"),0,1);Compare(earlierSource,0,0);
        using var canonical=JsonDocument.Parse(File.ReadAllText(Path.Combine(sourceRoot,"speed-0-clock-0","source.json")));
        var firstReady=canonical.RootElement.GetProperty("Prompts")[0].GetProperty("Frame").GetInt32()-256;
        var collision=canonical.RootElement.GetProperty("ImpactRequests").EnumerateArray().First(x=>x.GetProperty("Frame").GetInt32()>firstReady).GetProperty("Frame").GetInt32();
        var collisionOutput=report+".coincident-source";PcHumanTrainingReference.Probe(reference,collisionOutput,false,collision-firstReady,0,null,false);
        Compare(Path.Combine(collisionOutput,"source.json"),0,0);
        using var collided=JsonDocument.Parse(File.ReadAllText(Path.Combine(collisionOutput,"source.json")));
        var collisionSounds=collided.RootElement.GetProperty("Sounds").EnumerateArray().Select(x=>new PcHumanTrainingAudioEvent(x.GetProperty("Frame").GetInt32(),x.GetProperty("Command").GetInt32())).ToArray();
        Check(collisionSounds.Any(e=>e.Clock==collision&&e.Command==2)&&collisionSounds.Any(e=>e.Clock==collision+1&&e.Command is 28 or 29),"Coincident acknowledgement goes first and queues the impact for the next frame");
        var bank=new PcAudioBank(audioPath);PcHumanTrainingAudio.ValidateBank(content.Data,bank);Check(bank.Contains("training-impact-1C")&&bank.Contains("training-impact-1D"),"Both original finite impact cues bundled");
        var pcmGame=Fixture();while(Playback(pcmGame).Clock<27)pcmGame.TickStory();
        var ackGame=Fixture();while(Playback(ackGame).Clock<42)ackGame.TickStory();ackGame.ConfirmHumanTrainingDialogue();ackGame.TickStory();
        Check(Playback(ackGame).Audio!.Events.Last() is{Clock:43,Command:2},"Real acknowledgement is present in PCM overlap fixture");
        foreach(var measured in new[]{pcmGame,ackGame})foreach(var speed in new[]{1,3,5,8})
        {
            var mixer=new PcAudioMixer(bank){Volume=1,EffectSpeed=speed};var audio=new PcBattleAudioPlayback(bank,mixer);audio.Synchronize(measured);var voices=mixer.EffectVoices;
            Check(voices>0,"Recent impact tails resume on owner creation");audio.Synchronize(measured);Check(mixer.EffectVoices==voices,"Repeated host synchronization cannot replay impacts");
            var actual=new short[128];mixer.Mix(actual);var expected=new short[128];var n=Playback(measured);
            var sourceCue=ReferenceEquals(measured,pcmGame)?"training-phrase-0-0":"training-phrase-0-0-confirm-43";
            var sourceClip=bank.Clip(sourceCue);var offset=checked((int)(n.Clock*PcAudioBank.SampleRate/60));
            Check(audio.ActiveCue==sourceCue,"Source phrase selected for the measured scene");
            for(var i=0;i<64;i++)for(var channel=0;channel<2;channel++)expected[i*2+channel]=sourceClip.Samples[(offset+i*speed)*2+channel];
            Check(actual.AsSpan().SequenceEqual(expected),"Original impact PCM samples at saved time and Tab rate"+speed);pcmChecks++;
            var before=audio.SamplePosition;mixer.Paused=true;mixer.Mix(actual);Check(actual.All(x=>x==0)&&audio.SamplePosition==before,"Pause holds finite impact voices");pcmChecks++;
        }
        Check(snapshots.Count==4,"All four real phase-entry snapshots retained");
        for(var phase=0;phase<4;phase++)for(var parity=0;parity<2;parity++)
        {
            var prefix=phase==2?1:0;var pd=content.Data.HumanTraining!.Phases[phase];
            var first=pd.TextDelay+pd.Text[0].Length+prefix;
            var baseline=bank.Clip($"training-phrase-{phase}-{parity}");var limit=((long)baseline.Frames*60+PcAudioBank.SampleRate-1)/PcAudioBank.SampleRate;
            for(var c=first;c<limit;c++)
            {
                var game=PcSession.Restore(content,snapshots[phase]);var owner=Playback(game);owner.Audio!.ClockParity=(parity-(int)((owner.Clock-prefix)&1)+2)&1;
                while(Playback(game).Age<c-prefix-1)game.TickStory();Check(game.ConfirmHumanTrainingDialogue(),"Every converted confirmation remains player controlled");game.TickStory();
                var mix=new PcAudioMixer(bank){Volume=1};var player=new PcBattleAudioPlayback(bank,mix);player.Synchronize(game);
                var id=$"training-phrase-{phase}-{parity}-confirm-{c}";var position=checked((int)((long)c*PcAudioBank.SampleRate/60));
                Check(player.ActiveCue==id&&player.SamplePosition==position,"All source phrase acknowledgement variants select their exact saved offset");
                var samples=new short[1024];mix.Mix(samples);Check(samples.AsSpan().SequenceEqual(bank.Clip(id).Samples.AsSpan(position*2,1024)),"All interactive phrase variants retain original PCM");phraseVariants++;
            }
        }
        var live=Fixture();while(Playback(live).Clock<42)live.TickStory();var liveMix=new PcAudioMixer(bank){Volume=1};var liveAudio=new PcBattleAudioPlayback(bank,liveMix);liveAudio.Synchronize(live);
        live.ConfirmHumanTrainingDialogue();live.TickStory();liveAudio.Synchronize(live);Check(liveMix.EffectVoices==1&&liveAudio.ActiveCue=="training-phrase-0-0-confirm-43","Acknowledgement replaces the prior phrase without stacking punch voices");
        var livePcm=new short[1024];liveMix.Mix(livePcm);Check(livePcm.AsSpan().SequenceEqual(bank.Clip("training-phrase-0-0-confirm-43").Samples.AsSpan(43*PcAudioBank.SampleRate/60*2,1024)),"Live confirmation switch uses source PCM");pcmChecks++;
        var bridge=PcSession.Restore(content,snapshots[1]);while(Playback(bridge).Clock<578)bridge.TickStory();bridge.ConfirmHumanTrainingDialogue();bridge.TickStory();
        var bridgeMix=new PcAudioMixer(bank){Volume=1};var bridgeAudio=new PcBattleAudioPlayback(bank,bridgeMix);bridgeAudio.Synchronize(bridge);
        while(Playback(bridge).Clock<587)
        {
            var clock=Playback(bridge).Clock;var frames=checked((int)((clock+1)*PcAudioBank.SampleRate/60-clock*PcAudioBank.SampleRate/60));bridgeMix.Mix(new short[frames*2]);bridge.TickStory();bridgeAudio.Synchronize(bridge);
        }
        Check(bridgeAudio.ActiveCue=="training-phrase-2-1","Bridge impact starts the next phrase before its caption");
        var bridgeClip=bank.Clip("training-phrase-2-1");var cut=Enumerable.Range(0,bridgeClip.Frames).First(i=>bridgeClip.Samples[i*2]!=0||bridgeClip.Samples[i*2+1]!=0);
        var bridgeSamples=new short[1024];bridgeMix.Mix(bridgeSamples);var clickAt=587L*PcAudioBank.SampleRate/60-579L*PcAudioBank.SampleRate/60;var clickClip=bank.Clip("menu-open-2");
        for(var i=0;i<512;i++)for(var channel=0;channel<2;channel++){var expected=bridgeClip.Samples[i*2+channel]+(i<cut?clickClip.Samples[checked((int)(clickAt+i)*2+channel)]:0);Check(bridgeSamples[i*2+channel]==(short)Math.Clamp(expected,short.MinValue,short.MaxValue),"Old acknowledgement yields the shared lane when the bridge impact starts");}
        Check(bridgeMix.EffectVoices==1,"Replaced acknowledgement voice is released");pcmChecks++;
        Future(pcmGame,x=>x.TickStory());var copyGame=PcSession.Restore(content,pcmGame.Save());
        var a=new PcAudioMixer(bank){Volume=1};var b=new PcAudioMixer(bank){Volume=1};new PcBattleAudioPlayback(bank,a).Synchronize(pcmGame);new PcBattleAudioPlayback(bank,b).Synchronize(copyGame);
        var left=new short[512];var right=new short[512];a.Mix(left);b.Mix(right);Check(left.AsSpan().SequenceEqual(right),"Restored multi-impact PCM agrees exactly");pcmChecks++;
        var held=Fixture();for(var i=0;i<2000;i++)held.TickStory();var count=Playback(held).Audio!.Events.Count;for(var i=0;i<64;i++)held.TickStory();Check(Playback(held).Phase==0&&Playback(held).Audio!.Events.Count==count&&Playback(held).Confirmations==0,"Long dialogue hold neither repeats impacts nor invents acknowledgements");
        var idleMixer=new PcAudioMixer(bank);new PcBattleAudioPlayback(bank,idleMixer).Synchronize(held);Check(idleMixer.EffectVoices==0,"Loading after finite impacts does not replay stale sounds");pcmChecks++;
        held.ConfirmHumanTrainingDialogue();held.TickStory();var lateMix=new PcAudioMixer(bank){Volume=1};var lateAudio=new PcBattleAudioPlayback(bank,lateMix);lateAudio.Synchronize(held);Check(lateAudio.ActiveCue=="menu-open-2"&&lateAudio.SamplePosition==0,"An arbitrarily late acknowledgement plays after the finite phrase");pcmChecks++;
        Reject(pcmGame,x=>x.ClockParity=2);Reject(pcmGame,x=>x.FromClock=long.MaxValue);Reject(pcmGame,x=>x.LastCommand=30);Reject(pcmGame,x=>x.Pending=Enumerable.Repeat(28,9).ToList());Reject(pcmGame,x=>x.Pending.Add(4));Reject(pcmGame,x=>x.Events.Add(new(999999,28)));Reject(pcmGame,x=>x.Events.Add(new(Playback(pcmGame).Clock,4)));Reject(pcmGame,x=>x.Events.Add(x.Events[0]));
        var legacy=Fixture();for(var i=0;i<60;i++)legacy.TickStory();var legacyResources=Resources(legacy);Playback(legacy).Audio=null;var migrated=PcSession.Restore(content,legacy.Save());
        Check(Playback(migrated).Audio is{FromClock:60,Events.Count:0}&&Resources(migrated)==legacyResources,"Visual-only native save starts future effects without inventing prior impact voices");
        var visual=PcHumanTrainingChecks.Run(content,visualSource,earlierSource,report+".visual");
        return new{Passed=true,Checks=checks,SourceCases=cases,SourceFrames=sourceFrames,SourceEvents=sourceEvents,SavedFutures=futures,MalformedGuards=guards,PcmChecks=pcmChecks,PhraseVariants=phraseVariants,WithinPhraseSourcePcmVerified=true,CoincidentInputVerified=true,OldVisualRegression=visual,OriginalCpuExecuted=false,RuntimeRequiresRom=false,RuntimeRequiresAudioRenderer=false,NoAudioDevice=true,NoGameWindow=true,PlayerFilesTouched=false,WholeDspMixParityProven=false,FullCampaignComplete=false};
    }
}
