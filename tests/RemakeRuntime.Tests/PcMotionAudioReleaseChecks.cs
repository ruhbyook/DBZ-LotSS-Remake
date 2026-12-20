using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;

internal static class PcMotionAudioReleaseChecks
{
    private static string Gameplay(PcSession game)
    {var node=JsonNode.Parse(game.Save())!;node.AsObject().Remove("MotionAudioRelease");return node.ToJsonString();}
    internal static object Run(PcContent content,PcAudioBank audio)
    {
        var checks=0;var futures=0;var tails=0;var soundFrames=0;var refusals=0;
        void Check(bool ok,string why){checks++;if(!ok)throw new InvalidOperationException(why);}
        string Json(object value)=>JsonSerializer.Serialize(value);
        var bank=content.Data.BattleArtwork!.Skills!;var groups=bank.Tracks.Where(t=>t.Scene==17).Select(t=>t.Clip).Distinct().GroupBy(i=>PcBattleAudioPlayback.Key(bank.Clips[i].Motion)).ToArray();
        Check(groups.Length==12,"Exactly12 already-qualified finite source clocks");
        foreach(var group in groups)
        {
            var index=group.First();var motion=bank.Clips[index].Motion;var cue=group.Key;var clip=audio.Clip(cue);var profile=PcMotionAudioReleaseData.Release(motion);PcMotionAudioReleaseData.ValidateReleaseBound(motion);
            Check(clip.Frames==profile.PcmFrames&&profile.PcmFrames-(long)motion.Frames.Length*PcAudioBank.SampleRate/60<260L*PcAudioBank.SampleRate/60,"TotalfinitePCM inclpadding expires before another17movie finishes");
            if(!PcMotionAudioReleaseData.HasAudibleRelease(motion)){Check(clip.Samples.Skip(motion.Frames.Length*PcAudioBank.SampleRate/60*2).All(s=>s==0),"Non-releasing clips have only quiet postmovie padding");continue;}
            tails++;
            // Isolated sound-only restoration boundary, explicitly assisted.
            // Actual public movie promotion is separately checked by the3cast
            // test. This fixture adds no battle, event, fighter or resources.
            var game=PcSession.New(content,skipOpening:true);game.State.TestAssisted=true;var gameplay=Gameplay(game);
            game.State.MotionAudioRelease=new(){Clip=index,Frame=motion.Frames.Length};Check(Gameplay(game)==gameplay,"Sound restore fixture changes only its optional audio field");
            var entry=game.Save();game=PcSession.Restore(content,entry);Check(game.Save()==entry,"Optional sound release saves canonically");
            void Reject(Action<PcSave> edit)
            {var state=JsonSerializer.Deserialize<PcSave>(entry)!;edit(state);try{_=PcSession.Restore(content,Json(state));}catch(InvalidDataException){refusals++;return;}throw new InvalidOperationException("Invalid finite sound restore accepted.");}
            Reject(s=>s.MotionAudioRelease!.Clip=-1);Reject(s=>s.MotionAudioRelease!.Frame=motion.Frames.Length-1);Reject(s=>s.MotionAudioRelease!.Frame=PcMotionAudioReleaseData.ReleaseEndFrame(motion));
            var pausedGame=PcSession.Restore(content,entry);var pausedMixer=new PcAudioMixer(audio){Volume=1,Paused=true};var pausedPlayback=new PcBattleAudioPlayback(audio,pausedMixer);pausedPlayback.Synchronize(pausedGame);var initial=pausedGame.MotionAudioReleasePosition!.Value;var shortBlock=new short[128];pausedMixer.Mix(shortBlock);
            Check(shortBlock.All(s=>s==0)&&pausedMixer.EffectPosition(cue)==initial&&pausedGame.Save()==entry,"Paused game-step and mixer hold the saved release");pausedMixer.Paused=false;pausedPlayback.Synchronize(pausedGame);pausedMixer.Mix(shortBlock);Check(shortBlock.AsSpan().SequenceEqual(clip.Samples.AsSpan(initial*2,shortBlock.Length)),"Unpause resumes without replaying the old impact");
            var tabGame=PcSession.Restore(content,entry);var tabMixer=new PcAudioMixer(audio){Volume=1,EffectSpeed=5};var tabPlayback=new PcBattleAudioPlayback(audio,tabMixer);tabPlayback.Synchronize(tabGame);var fast=new short[32];tabMixer.Mix(fast);
            Check(Enumerable.Range(0,16).All(i=>fast[i*2]==clip.Samples[(initial+i*5)*2]&&fast[i*2+1]==clip.Samples[(initial+i*5)*2+1]),"Existing5x mixer speed samples the same source tail");
            for(var n=0;n<5;n++)tabGame.TickMotionAudioRelease();Check(tabGame.State.MotionAudioRelease!.Frame==motion.Frames.Length+5&&Gameplay(tabGame)==gameplay,"Five explicit fast-forward game steps age sound only");
            var musicMixer=new PcAudioMixer(audio);musicMixer.SetMusic("music-2-01");var musicPosition=musicMixer.MusicPosition;new PcBattleAudioPlayback(audio,musicMixer).Synchronize(PcSession.Restore(content,entry));Check(musicMixer.Music=="music-2-01"&&musicMixer.MusicPosition==musicPosition,"Release synchronization preserves current music");
            var mixer=new PcAudioMixer(audio){Volume=1};var playback=new PcBattleAudioPlayback(audio,mixer);var sample=initial;var middle=(motion.Frames.Length+PcMotionAudioReleaseData.ReleaseEndFrame(motion))/2;var maximum=PcMotionAudioReleaseData.ReleaseEndFrame(motion)-motion.Frames.Length;
            for(var age=0;game.State.MotionAudioRelease is{} release;age++)
            {
                Check(age<=maximum,"Finite release reaches its source-owned end");var saved=game.Save();var position=game.MotionAudioReleasePosition!.Value;Check(position==sample&&Gameplay(game)==gameplay,"Ordinary menu/field sound clock does not alter gameplay or RNG");
                playback.Synchronize(game);var voices=mixer.EffectVoices;playback.Synchronize(game);Check(mixer.EffectVoices==voices&&mixer.EffectPosition(cue)==position,"Repeated synchronization does not duplicate or restart a release");
                if(age==0||release.Frame==middle||release.Frame==PcMotionAudioReleaseData.ReleaseEndFrame(motion)-1)
                {
                    var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved&&copy.MotionAudioReleasePosition==position,"Half-tail/last-tail canonical saved offset");
                    var restoredMixer=new PcAudioMixer(audio){Volume=1};var restoredPlayback=new PcBattleAudioPlayback(audio,restoredMixer);restoredPlayback.Synchronize(copy);var count=Math.Min(64,clip.Frames-position);var block=new short[count*2];restoredMixer.Mix(block);Check(block.AsSpan().SequenceEqual(clip.Samples.AsSpan(position*2,block.Length)),"Saved tail restores actual nontruncated source PCM");
                    game.TickMotionAudioRelease();copy.TickMotionAudioRelease();Check(game.Save()==copy.Save(),"Saved release has an exact audio-only future");futures++;
                }
                else game.TickMotionAudioRelease();
                var afterTick=game.Save();var end=Math.Min(clip.Frames,checked((int)((long)(release.Frame)*PcAudioBank.SampleRate/60)));var output=new short[(end-sample)*2];mixer.Mix(output);Check(output.AsSpan().SequenceEqual(clip.Samples.AsSpan(sample*2,output.Length)),"Natural postmovie PCM is preserved through every menu frame");soundFrames+=end-sample;sample=end;
                Check(game.Save()==afterTick&&Gameplay(game)==gameplay,"Mixing has no saved-state or gameplay mutation");
            }
            playback.Synchronize(game);Check(sample==clip.Frames&&mixer.EffectPosition(cue) is null&&game.MotionAudioReleaseCue is null&&Gameplay(game)==gameplay,"Finite source phrase expires naturally without cutting voices or waiting a movie");
        }
        Check(tails==8&&soundFrames>0,"All8 existing audible-release profiles covered");
        var clean=PcSession.New(content,skipOpening:true);var cleanSave=clean.Save();clean.TickMotionAudioRelease();Check(clean.Save()==cleanSave&&!cleanSave.Contains("MotionAudioRelease",StringComparison.Ordinal),"Null audio field preserves old canonical save shape");
        return new{Passed=true,Checks=checks,FiniteClocks=groups.Length,AudibleReleaseProfiles=tails,SourceStereoFrames=soundFrames,SavedAudioFutures=futures,MalformedAudioRefusals=refusals,AssistedAudioOnlyRestoreBoundaries=true,OriginalGameplayUntouched=true,MusicChanged=false,MovieFramesAdded=0,VoicesCut=0,AudioDeviceOpened=false,GameWindowOpened=false,PlayerFilesTouched=false};
    }
    internal static object NextOwner(PcSession source,PcAudioBank audio)
    {
        if(source.State.MotionAudioRelease is not{} initial)return new{Observed=false,Reason="No audible release on this actual result"};
        var saved=source.Save();var game=PcSession.Restore(source.Content,saved);var control=PcSession.Restore(source.Content,saved);control.State.MotionAudioRelease=null;
        void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
        string Domain(PcSession s){var node=JsonNode.Parse(s.Save())!;node.AsObject().Remove("MotionAudioRelease");return node.ToJsonString();}
        foreach(var owner in new[]{game,control})for(var n=0;owner.State.Battle is{} b&&b.EventCursor<b.Events.Count;n++){Check(n<100,"Finite next-owner event drain");owner.AdvanceEvent();}
        if(game.State.Phase!=PcPhase.Battle||game.State.Battle is null||game.PlanningPlayers.Count==0)
        {
            var prior=game.MotionAudioReleasePosition;game.TickMotionAudioRelease();control.TickMotionAudioRelease();Check(Domain(game)==Domain(control)&&game.MotionAudioReleasePosition>prior,"Ordinary field/story menu ages sound without modifying gameplay");
            return new{Observed=true,FollowingOwner="OrdinaryFieldOrStoryMenu",GameplayUnchanged=true,MovieFramesAdded=0,VoicesCut=0};
        }
        foreach(var owner in new[]{game,control})
        {var player=owner.PlanningPlayers.First();owner.CommitRound([new(player,0,0,0)]);Check(owner.State.Battle is{} next&&next.EventCursor<next.Events.Count,"Actual public next turn has a following picture owner");owner.BeginBattlePresentation();}
        var cue=game.MotionAudioReleaseCue!;var position=game.MotionAudioReleasePosition!.Value;var mixer=new PcAudioMixer(audio){Volume=1};var playback=new PcBattleAudioPlayback(audio,mixer);playback.Synchronize(game);var count=mixer.EffectVoices;playback.Synchronize(game);
        Check(mixer.EffectVoices==count&&mixer.EffectPosition(cue) is not null,"Following real owner retains the earlier finite voice without replay");var p=game.State.Battle!.Presentation!;var frames=p.Frames;
        game.TickMotionAudioRelease();control.TickMotionAudioRelease();game.TickBattlePresentation();control.TickBattlePresentation();
        Check(Domain(game)==Domain(control)&&p.Frame==1&&p.Frames==frames&&game.MotionAudioReleasePosition>position,"Sound ages once alongside next owner without delaying pictures or changing gameplay");
        var copy=PcSession.Restore(source.Content,game.Save());var restoredMixer=new PcAudioMixer(audio){Volume=1};new PcBattleAudioPlayback(audio,restoredMixer).Synchronize(copy);Check(restoredMixer.EffectVoices==count&&copy.Save()==game.Save(),"Next-owner and old release restore together canonically");
        return new{Observed=true,FollowingMovieFrames=frames,FollowingFrame=p.Frame,PriorReleaseFrame=initial.Frame,SourceReleasePosition=position,RestoredVoices=restoredMixer.EffectVoices,GameplayUnchanged=true,MovieFramesAdded=0,VoicesCut=0};
    }
}
