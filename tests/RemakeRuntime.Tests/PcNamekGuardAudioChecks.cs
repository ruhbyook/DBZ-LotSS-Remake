using System.Text.Json;
using DbzLotss.RemakeRuntime;

internal static class PcNamekGuardAudioChecks
{
    internal static object Run(PcContent content,string entryFixture,string audioPath,string report)
    {
        var checks=0;var futures=0;var restoredPcm=0;var confirmations=0;
        void Check(bool value,string why){checks++;if(!value)throw new InvalidOperationException(why);}
        var original=File.ReadAllText(entryFixture);var game=PcSession.Restore(content,original);
        Check(game.State.Story?.Guards is{Phase:PcNamekGuardPhase.Cinematic,CinematicFrame:0},"Qualified isolated guard scene entry");
        // Retained native1416 and1420 still own scene03/message276 with
        // bank2/score1; only initialized native1430 changes to bank0/score0B.
        var before=JsonSerializer.Deserialize<PcSave>(original)!;before.TestAssisted=true;
        before.Story!.Guards!.Phase=PcNamekGuardPhase.Transformation;before.Story.Guards.CinematicFrame=null;
        before.Story.Guards.Preview=PcFighter.Create(content.Data,54);before.Dialogue=new(){Script=276};
        var prelude=PcSession.Restore(content,JsonSerializer.Serialize(before));
        Check(PcAudioCues.ForSession(prelude)=="music-2-01","Message276 retains its captured prior program2 score");
        for(var i=0;prelude.State.Dialogue is not null;i++){Check(i<16,"Bounded real preview acknowledgement");prelude.AdvanceDialogue();}
        Check(prelude.GuardCinematicAudio is{Clock:0}&&PcAudioCues.ForSession(prelude)==PcNamekGuardAudio.MusicCue,"Actual preview acknowledgement switches to scene1A's own score");
        var bank=new PcAudioBank(audioPath);PcAudioCues.ValidateGameBank(bank);PcNamekGuardAudio.ValidateBank(content.Data,bank);
        var music=bank.Clip(PcNamekGuardAudio.MusicCue);var phrase=bank.Clip(PcNamekGuardAudio.TransformationCue);
        Check(music.LoopStart is not null&&music.LoopEnd>music.LoopStart&&music.Samples.Any(v=>v!=0),"Guard music retains its observed source loop");
        Check(phrase.LoopStart is null&&phrase.Samples.Any(v=>v!=0)&&phrase.Frames<=271L*PcAudioBank.SampleRate/60,"Finite guard phrase releases naturally before the next input gate");
        using var receipt=JsonDocument.Parse(File.ReadAllText(Path.ChangeExtension(audioPath,".export.json")));
        var source=receipt.RootElement.GetProperty("SourceNamekGuardAudio");
        Check(source.GetProperty("Bank").GetInt32()==0&&source.GetProperty("SourceQueueDrainFrame").GetInt32()==269&&source.GetProperty("DrainClearsPendingOnly").GetBoolean()&&source.GetProperty("NaturalReleaseBeforeNextPage").GetBoolean(),"Source scene bank and queue-only drain provenance");
        var cues=source.GetProperty("Cues").EnumerateArray().Select(c=>(c.GetProperty("Frame").GetInt32(),c.GetProperty("Command").GetInt32())).ToArray();
        Check(cues.SequenceEqual(new[]{(0,2),(13,14),(25,14),(37,128),(77,14),(89,14),(101,14),(113,128),(161,14),(173,14),(185,14),(201,128)}),"All exact source shape/retrigger/reset requests converted");
        var mixer=new PcAudioMixer(bank);var playback=new PcBattleAudioPlayback(bank,mixer);
        var nativeClock=0;var pcmChecks=new HashSet<int>{0,18,20,33,57,121,221,269,291,320,343,350,424};
        while(game.GuardCinematicAudio is{} audio)
        {
            var frame=game.State.Story!.Guards!.CinematicFrame!.Value;
            Check(audio.Clock==nativeClock,"Saved media frame supplies the native audio clock without recorded idle holds");
            Check(PcAudioCues.ForSession(game)==(frame==424?null:PcNamekGuardAudio.MusicCue),"Program0 score continues through all text gates and stops at source83");
            var saved=game.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved&&copy.GuardCinematicAudio==audio,"Audio state is canonical from existing saved movie ownership");futures++;
            mixer.SetMusic(PcAudioCues.ForSession(game));playback.Synchronize(game);
            if(pcmChecks.Contains(frame))
            {
                // Restored presentation positions use converted PCM only. Compare
                // two independently restored owners, including late click tails.
                var first=new PcAudioMixer(bank);var second=new PcAudioMixer(bank);var a=new PcBattleAudioPlayback(bank,first);var b=new PcBattleAudioPlayback(bank,second);
                a.Synchronize(game);b.Synchronize(copy);
                Check(a.ActiveCue==b.ActiveCue&&a.SamplePosition==b.SamplePosition,"Saved cue and exact PCM cursor restored");
                var left=new short[2048];var right=new short[2048];first.Mix(left);second.Mix(right);Check(left.SequenceEqual(right),"Saved guard effect PCM continuation is deterministic");restoredPcm++;
                if(audio.TransformationFrame is{} elapsed&&elapsed*PcAudioBank.SampleRate/60<phrase.Frames&&audio.Confirmations==1)
                    Check(a.SamplePosition==elapsed*PcAudioBank.SampleRate/60+1024,"Transform cursor follows the source motion frame");
            }
            if(game.NamekStoryConfirmation)
            {
                Check(mixer.Music==PcNamekGuardAudio.MusicCue,"A live dialogue hold retains the guard score");
                var cue=playback.ActiveCue;var voices=mixer.EffectVoices;var cursor=mixer.MusicPosition;
                playback.Synchronize(game);playback.Synchronize(game);
                Check(playback.ActiveCue==cue&&mixer.EffectVoices==voices&&game.Save()==saved,"Polling a waiting page does not retrigger clicks or change gameplay");
                mixer.Mix(new short[2048]);Check(mixer.MusicPosition!=cursor&&game.Save()==saved,"Music advances while an arbitrary player acknowledgement remains pending");
                game.ContinueNamekStoryPage();copy.ContinueNamekStoryPage();confirmations++;
            }
            else{game.TickStory();copy.TickStory();}
            Check(game.Save()==copy.Save(),"Audio integration preserves exact saved gameplay futures");nativeClock++;
            // A rational per-tick block avoids adding timing drift at32000/60.
            var begin=(long)(nativeClock-1)*PcAudioBank.SampleRate/60;var end=(long)nativeClock*PcAudioBank.SampleRate/60;
            mixer.Mix(new short[(int)(end-begin)*2]);
            Check(nativeClock<=425,"Bounded guard audio continuation");
        }
        mixer.SetMusic(PcAudioCues.ForSession(game));playback.Synchronize(game);
        Check(confirmations==3&&game.State.Battle is{Encounter:89,Round:1}&&mixer.Music=="music-2-01","Real inputs hand off to fresh runner and ordinary program2 battle music");
        Check(game.GuardCinematicAudio is null&&mixer.EffectPosition(PcNamekGuardAudio.TransformationCue) is null,"Guard-specific audio owner releases at battle boundary");
        Check(PcAudioCues.ForSession(PcSession.New(content,skipOpening:true))=="music-0-03","Unrelated ordinary field score retains its original selection");
        Check(File.ReadAllText(entryFixture)==original,"Retained scene fixture is read-only");
        var result=new{Passed=true,Checks=checks,CanonicalFutures=futures,RestoredPcmContexts=restoredPcm,InteractiveConfirmations=confirmations,NativeClock=nativeClock,SourceBank=0,SourceMusic=11,SourceEffect=14,SourceMusicStop=131,OriginalCpuExecuted=false,RuntimeSoundEngine=false,AudioDeviceOpened=false,GameWindowOpened=false,PlayerFilesTouched=false,CampaignComplete=false};
        File.WriteAllText(report,JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true}));return result;
    }
}
