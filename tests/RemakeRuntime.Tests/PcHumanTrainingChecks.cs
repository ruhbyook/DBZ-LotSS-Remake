using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

internal static class PcHumanTrainingChecks
{
    internal static object Run(PcContent content,string sourceRoot,string earlySource,string report,string? audioPath=null)
    {
        var checks=0;var rasters=0;var futures=0;var guards=0;var routes=0;
        void Check(bool ok,string why){checks++;if(!ok)throw new InvalidOperationException(why);}
        PcSession Fixture(int speed=0)
        {
            var g=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;g.SetTextSpeed(speed);
            g.State.Party.Single(p=>p.Curve==0).Hp=0;
            g.State.Story=new(){Stage=PcStoryStage.RaditzAftermath,Scene=new(){Kind=PcEarlySceneKind.HumanTraining}};
            return PcSession.Restore(content,g.Save());
        }
        string Resources(PcSession g)=>JsonSerializer.Serialize(new{g.State.Party,g.State.StoredParty,g.State.Inventory,g.State.Zeni,g.State.AttackRandom,g.State.DefenseRandom});
        void Future(PcSession g,Action<PcSession> action)
        {
            var save=g.Save();var copy=PcSession.Restore(content,save);Check(copy.Save()==save,"Canonical training save");
            action(g);action(copy);Check(g.Save()==copy.Save(),"Exact training saved future");
            Check(PcEarlyStoryRenderer.Render(g).AsSpan().SequenceEqual(PcEarlyStoryRenderer.Render(copy)),"Exact training saved raster");futures++;
        }
        void Reject(PcSession g,Action<PcSave> edit)
        {
            var s=JsonSerializer.Deserialize<PcSave>(g.Save())!;edit(s);
            try{PcSession.Restore(content,JsonSerializer.Serialize(s));}catch(InvalidDataException){guards++;return;}
            throw new InvalidOperationException("Malformed training playback accepted");
        }
        void Compare(string path,int speed)
        {
            using var doc=JsonDocument.Parse(File.ReadAllText(path));var root=doc.RootElement;
            var captures=root.GetProperty("Captures").EnumerateArray().ToArray();var prompts=root.GetProperty("Prompts").EnumerateArray().Select(x=>x.GetProperty("Frame").GetInt32()).ToHashSet();
            var g=Fixture(speed);var resources=Resources(g);Check(g.HumanTrainingActive,"Native training owns scene");
            Check(PcAudioCues.ForSession(g)=="music-2-07","Training uses original bank2 music7");
            foreach(var capture in captures)
            {
                var frame=capture.GetProperty("Frame").GetInt32();
                if(frame>0)
                {
                    if(prompts.Contains(frame))Check(g.ConfirmHumanTrainingDialogue(),"Source-scheduled input acknowledges a ready page");
                    if(frame%31==0||prompts.Contains(frame))Future(g,x=>x.TickStory());else g.TickStory();
                }
                Check(g.HumanTrainingActive,$"Native scene remains active at source frame{frame}");
                var pixels=PcEarlyStoryRenderer.Render(g);var actual=Convert.ToHexString(SHA256.HashData(pixels));var expected=capture.GetProperty("Sha256").GetString();
                if(actual!=expected)
                {
                    var prefix=Path.Combine(Path.GetDirectoryName(report)!,"human-mismatch-"+speed+"-"+frame);
                    File.WriteAllBytes(prefix+".rgba",pixels);File.WriteAllText(prefix+".pcsave.json",g.Save());
                    throw new InvalidOperationException($"Training source raster mismatch: speed{speed}/frame{frame}, actual{actual}, expected{expected}");
                }
                rasters++;
                Check(Resources(g)==resources,"Presentation preserves earned records, inventory, money and RNG");
            }
            Check(g.HumanTrainingConfirmations==4,"Exactly four actual confirmations");
            Future(g,x=>x.TickStory());Check(g.State.Story?.Scene is{Kind:PcEarlySceneKind.Caption,Step:4},"Training exits to original caption4");
            for(var i=0;g.State.Dialogue is not null&&i<20;i++)g.AdvanceDialogue();
            Check(g.State.Story is null&&g.State.Map==3&&g.State.Party.Single().Curve==1&&g.State.Party[0].Level==5,"Caption hands off to Gohan training field");
            Check(PcSession.Restore(content,g.Save()).Save()==g.Save(),"Gohan field canonical save");routes++;
        }
        for(var speed=0;speed<5;speed++)Compare(Path.Combine(sourceRoot,$"speed-{speed}","source.json"),speed);
        Compare(earlySource,0);
        var held=Fixture();var initial=PcEarlyStoryRenderer.Render(held);for(var i=0;i<80;i++)held.TickStory();
        Check(held.CanAdvanceHumanTraining&&!initial.AsSpan(0,167*1024).SequenceEqual(PcEarlyStoryRenderer.Render(held).AsSpan(0,167*1024)),"Fighters move while caption waits");
        for(var i=0;i<2000;i++)held.TickStory();Check(held.State.Story!.Scene!.HumanTraining!.Phase==0&&held.CanAdvanceHumanTraining&&held.HumanTrainingConfirmations==0,"Long idle never auto-confirms");
        var arrows=new HashSet<string>();for(var i=0;i<32;i++){Future(held,x=>x.TickStory());arrows.Add(Convert.ToHexString(SHA256.HashData(PcEarlyStoryRenderer.Render(held))));}Check(arrows.Count==2,"Ready-page arrow keeps blinking");
        var slow=Fixture(4);for(var i=0;i<35;i++)slow.TickStory();Check(slow.HumanTrainingTextRevealing,"Slow text is visibly revealing");
        var before=slow.State.Story!.Scene!.HumanTraining!.Text;Future(slow,x=>x.ConfirmDialogue());Check(slow.HumanTrainingTextRevealing&&slow.HumanTrainingConfirmations==0&&slow.State.Story.Scene.HumanTraining.Fast,"Early press accelerates without consuming the page");
        for(var i=0;i<64&&slow.HumanTrainingTextRevealing;i++)slow.TickStory();Check(slow.CanAdvanceHumanTraining,"Accelerated text reaches input gate");
        Future(slow,x=>x.SetTextSpeed(1));Future(slow,x=>x.AdvanceDialogue());Future(slow,x=>x.TickStory());Check(slow.HumanTrainingConfirmations==1,"One real input produces one confirmation");
        Reject(held,s=>s.Story!.Scene!.HumanTraining!.Phase=4);Reject(held,s=>s.Story!.Scene!.HumanTraining!.Motion=-1);Reject(held,s=>s.Story!.Scene!.HumanTraining!.Text=-1);Reject(held,s=>s.Story!.Scene!.HumanTraining!.TextSpeed=5);Reject(held,s=>s.Story!.Scene!.HumanTraining!.Closing=99);Reject(held,s=>s.Story!.Scene!.HumanTraining!.Transition=0);Reject(held,s=>s.Story!.Scene!.HumanTraining!.Clock++);Reject(held,s=>s.Story!.Scene!.HumanTraining!.Confirmations=1);Reject(held,s=>s.Story!.Scene!.Kind=PcEarlySceneKind.Caption);Reject(held,s=>s.Story!.Scene!.Step=1);
        var legacy=Fixture();legacy.State.Story!.Scene!.HumanTraining=null;legacy.State.Story.Scene.Timer=32;legacy.State.Story.Scene.Frames=32;
        var repaired=PcSession.Restore(content,legacy.Save());Check(repaired.HumanTrainingActive&&repaired.State.Story!.Scene!.Frames==0&&repaired.State.Story.Scene.Timer==0,"Exact older static scene migrates to native playback");
        Reject(legacy,s=>s.Story!.Scene!.Frames=31);
        var unrelated=PcSession.New(content,skipOpening:true);Check(PcSession.Restore(content,unrelated.Save()).Save()==unrelated.Save(),"Unrelated saves retain canonical shape");
        var pcmChecks=0;
        if(audioPath is not null)
        {
            var bank=new PcAudioBank(audioPath);var g=Fixture();var mixer=new PcAudioMixer(bank){Volume=1};var audio=new PcBattleAudioPlayback(bank,mixer);
            audio.Synchronize(g);Check(mixer.EffectVoices==0,"No confirmation sound at scene entry");pcmChecks++;
            g.ConfirmDialogue();audio.Synchronize(g);Check(mixer.EffectVoices==0,"An intro/typing press cannot make a confirmation sound");pcmChecks++;
            while(!g.CanAdvanceHumanTraining)g.TickStory();g.ConfirmHumanTrainingDialogue();audio.Synchronize(g);Check(mixer.EffectVoices==0,"Pending input does not play before its scene tick");pcmChecks++;
            g.TickStory();audio.Synchronize(g);Check(audio.ActiveCue=="menu-open-2"&&audio.SamplePosition==0,"Actual acknowledgement starts original bank2 command2 PCM");pcmChecks++;
            var samples=new short[64];mixer.Mix(samples);Check(samples.AsSpan().SequenceEqual(bank.Clip("menu-open-2").Samples.AsSpan(0,64)),"Original confirmation PCM samples");pcmChecks++;
            audio.Synchronize(g);Check(mixer.EffectVoices==1&&audio.SamplePosition==32,"Repeated host synchronization cannot replay the click");pcmChecks++;
            mixer.Paused=true;var position=audio.SamplePosition;mixer.Mix(samples);Check(samples.All(x=>x==0)&&audio.SamplePosition==position,"Pause retains confirmation PCM position");pcmChecks++;
            for(var i=0;i<5;i++)g.TickStory();var copy=PcSession.Restore(content,g.Save());var restoredMixer=new PcAudioMixer(bank){Volume=1};var restored=new PcBattleAudioPlayback(bank,restoredMixer);restored.Synchronize(copy);
            var offset=5*PcAudioBank.SampleRate/60;Check(restored.ActiveCue=="menu-open-2"&&restored.SamplePosition==offset,"Saved acknowledgement resumes its finite PCM tail");pcmChecks++;
            restoredMixer.Mix(samples);Check(samples.AsSpan().SequenceEqual(bank.Clip("menu-open-2").Samples.AsSpan(offset*2,64)),"Saved acknowledgement PCM samples");pcmChecks++;
            Reject(g,s=>s.Story!.Scene!.HumanTraining!.LastConfirmationClock=s.Story.Scene.HumanTraining.Clock+1);
            var entry=Fixture();entry.State.Story!.Scene=new(){Kind=PcEarlySceneKind.Caption,Step=3};entry.State.Dialogue=new(){Script=content.Data.EarlyStory.Captions[3]};entry=PcSession.Restore(content,entry.Save());
            while(entry.State.Dialogue is not null)entry.AdvanceDialogue();Check(entry.HumanTrainingActive&&entry.State.Story!.Scene!.HumanTraining!.Clock==0,"Actual caption3 transition initializes the native scene");
        }
        return new{Passed=true,Checks=checks,SourceRasters=rasters,SavedFutures=futures,MalformedGuards=guards,Routes=routes,TextSpeeds=5,RealInputGates=4,LongIdleTicks=2000,NativePlaybackConnected=true,OriginalCpuExecuted=false,RuntimeRequiresRom=false,PlayerFilesTouched=false,FullCampaignComplete=false,ConfirmationPcmChecks=pcmChecks,ImpactAudioQualified=false};
    }
}
