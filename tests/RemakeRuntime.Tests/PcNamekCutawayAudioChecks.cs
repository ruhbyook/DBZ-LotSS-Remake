using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

internal static class PcNamekCutawayAudioChecks
{
    internal static object Run(PcContent content,string requestFixture,string audioPath,string report)
    {
        var checks=0;var futures=0;var contexts=0;var ticks=0;var confirmations=0;var holds=0;var continuedClick=false;
        void Check(bool value,string why){checks++;if(!value)throw new InvalidOperationException(why);}
        string Hash(string path)=>Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));
        var inputHash=Hash(requestFixture);var game=PcSession.Restore(content,File.ReadAllText(requestFixture));
        Check(content.Data.NamekCutawayAudio&&game.State.Story?.Cutaway is{Phase:PcNamekCutawayPhase.ActionRequest},"Retained cutaway request enters the tagged audio owner without replaying training");
        Check(content.Data.NamekCutaway.ReturnPauses.SequenceEqual(new[]{new PcNamekReturnPause(148,149),new PcNamekReturnPause(552,553)}),"Both source page gates remain live native input boundaries");
        var resources=JsonSerializer.Serialize(new{game.State.Party,game.State.StoredParty,game.State.Inventory,game.State.Hand,game.State.Zeni,game.State.AttackRandom,game.State.DefenseRandom,game.State.StoryFlags,game.State.PiccoloField});
        var bank=new PcAudioBank(audioPath);PcNamekCutawayAudio.ValidateBank(content.Data,bank);
        using var receipt=JsonDocument.Parse(File.ReadAllText(Path.ChangeExtension(audioPath,".export.json")));
        var proof=receipt.RootElement.GetProperty("SourceNamekCutawayAudio");
        Check(proof.GetProperty("RejectedReinforcement130Reuse").GetBoolean()&&proof.GetProperty("MusicBank").GetInt32()==2&&proof.GetProperty("MusicCommand").GetInt32()==1&&proof.GetProperty("MusicStopCommand").GetInt32()==132&&proof.GetProperty("MusicStopReturnFrame").GetInt32()==561,"Source31 at returned18 prevents false reinforcement reuse; final84 belongs to the real story exit");
        var phrases=proof.GetProperty("Phrases").EnumerateArray().ToArray();
        var repairedPrefix=phrases.Single(p=>p.GetProperty("Id").GetString()==PcNamekCutawayAudio.Prefix);
        Check(repairedPrefix.GetProperty("ScoreInstrumentContext").GetInt32()==1&&repairedPrefix.GetProperty("ComponentPcmReusedExactly").GetBoolean()&&!repairedPrefix.GetProperty("MusicNotesBaked").GetBoolean(),"Cutaway attack uses the source score1 instrument context without importing music notes");
        foreach(var part in repairedPrefix.GetProperty("Parts").EnumerateArray())
        {
            var id=part.GetProperty("Cue").GetString()!;var hash=part.GetProperty("PcmSha256").GetString()!;
            Check(content.Data.BattleEffectAudio!.Commands.SelectMany(c=>c.Parts).Any(p=>p.Cue==id&&p.PcmSha256==hash)&&bank.Checksum(id).Equals(hash,StringComparison.OrdinalIgnoreCase),"Attack phrase reuses the qualified score1 effect samples exactly");
        }
        var expectedPrefix=new[]{(0,128),(115,4),(448,28),(466,28),(484,28),(502,28),(519,29),(551,29),(676,28),(746,128),(746,17),(799,31),(843,128),(861,31)};
        foreach(var (cue,ticksToGate,expected) in new[]{(PcNamekCutawayAudio.Prefix,991,expectedPrefix),(PcNamekCutawayAudio.Middle,403,new[]{(0,2),(172,142),(172,30)})})
        {
            var phrase=phrases.Single(p=>p.GetProperty("Id").GetString()==cue);var clip=bank.Clip(cue);
            var cues=phrase.GetProperty("Cues").EnumerateArray().Select(c=>(c.GetProperty("Frame").GetInt32(),c.GetProperty("Command").GetInt32())).ToArray();
            Check(cues.SequenceEqual(expected)&&phrase.GetProperty("DeterministicRepeat").GetBoolean()&&!phrase.GetProperty("MusicPortTouched").GetBoolean(),"Exact ordered source requests retain their program2 effect-only phrase");
            var end=phrase.GetProperty("QualifiedReleaseEnd").GetInt32();
            Check(clip.Frames==ticksToGate*32000L/60&&clip.LoopStart is null&&phrase.GetProperty("NaturalReleaseBeforeLivePage").GetBoolean()&&end<=clip.Frames&&clip.Samples.Skip(end*2).All(s=>s==0),"Every phrase naturally releases before its variable player-held page");
        }
        // A tiny deliberately incomplete bank exercises the marker contract
        // without loading a second copy of the large retained audio bank.
        var missingPath=report+".missing-audio.pcaudio";var raw=new byte[]{1,0,1,0};
        using(var zip=ZipFile.Open(missingPath,ZipArchiveMode.Create))
        {
            using(var pcm=zip.CreateEntry("pcm/test.pcm").Open())pcm.Write(raw);
            using var catalog=zip.CreateEntry("audio.json").Open();catalog.Write(JsonSerializer.SerializeToUtf8Bytes(new{Format="lotss-pc-audio-1",SampleRate=32000,Channels=2,Bits=16,Clips=new[]{new{Id="test",Entry="pcm/test.pcm",Frames=1,Sha256=Convert.ToHexString(SHA256.HashData(raw))}}}));
        }
        var missing=new PcAudioBank(missingPath);var refused=false;
        try{PcNamekCutawayAudio.ValidateBank(content.Data,missing);}catch(InvalidDataException){refused=true;}
        Check(refused,"Tagged content refuses missing mandatory cutaway PCM");
        game.TickStory();ticks++;Check(game.CutawayAudio==new PcNamekCutawayAudioCursor(PcNamekCutawayAudio.Prefix,0),"Public native request starts prefix frame0 once");
        var markedSave=game.Save();content.Data.NamekCutawayAudio=false;
        try
        {
            PcNamekCutawayAudio.ValidateBank(content.Data,missing);var legacy=PcSession.Restore(content,markedSave);var oldMixer=new PcAudioMixer(missing);var oldPlayback=new PcBattleAudioPlayback(missing,oldMixer);oldPlayback.Synchronize(legacy);
            Check(legacy.CutawayAudio is null,"Untagged content requests no new cutaway PCM cursor");
            Check(legacy.State.PiccoloField is not null&&PcAudioCues.ForSession(legacy)==PcFieldMusicRules.Select(2,legacy.State.RoomDoor is not null).Id,"Untagged content preserves its existing frozen Piccolo-field music0-09 routing");
            Check(legacy.Save()==markedSave&&oldMixer.EffectVoices==0,"Untagged content preserves old saves/banks without requesting new effects");
        }
        finally{content.Data.NamekCutawayAudio=true;}
        var uploadMixer=new PcAudioMixer(bank){Volume=.75f};uploadMixer.SetMusic("music-2-01");uploadMixer.Mix(new short[32]);var musicPosition=uploadMixer.MusicPosition;uploadMixer.PlayEffect("menu-open");new PcBattleAudioPlayback(bank,uploadMixer).Synchronize(game);
        Check(uploadMixer.Music=="music-2-01"&&uploadMixer.MusicPosition==musicPosition&&uploadMixer.Volume==.75f&&uploadMixer.EffectVoices==1,"Actual initial80 retires prior effects while retaining source music and user preferences");
        var mixer=new PcAudioMixer(bank){Volume=1};var playback=new PcBattleAudioPlayback(bank,mixer);
        while(game.CutawayAudio is{} cursor)
        {
            Check(ticks<1600,"Bounded cutaway source sequence reaches its next native caption");
            var saved=game.Save();
            if(cursor.Cue==PcNamekCutawayAudio.Prefix&&cursor.Frame is 145 or 861 or 991||cursor.Cue==PcNamekCutawayAudio.Middle&&cursor.Frame==403)
                File.WriteAllText(report+"."+(cursor.Cue==PcNamekCutawayAudio.Prefix?"prefix":"middle")+"-"+cursor.Frame+".pcsave.json",saved);
            playback.Synchronize(game);var clip=bank.Clip(cursor.Cue);var position=checked((int)((long)cursor.Frame*32000/60));
            Check(game.Save()==saved&&PcAudioCues.ForSession(game)==(PcNamekCutawayAudio.MusicActive(game)?"music-2-01":null),"Audio cursor/music polling is read-only and retains only source-proven score ownership");
            if(game.NamekStoryConfirmation)
            {
                Check(cursor.Cue==PcNamekCutawayAudio.Prefix&&cursor.Frame==991||cursor.Cue==PcNamekCutawayAudio.Middle&&cursor.Frame==403,"Live acknowledgement owns the exact finite phrase boundary");
                Check(playback.ActiveCue is null&&playback.SamplePosition is null&&!game.StoryNeedsTicks,"Both active effect phrases have completed before a page can wait indefinitely");
                var restored=PcSession.Restore(content,saved);var restoredMixer=new PcAudioMixer(bank);var restoredPlayback=new PcBattleAudioPlayback(bank,restoredMixer);restoredPlayback.Synchronize(restored);
                Check(restored.CutawayAudio==cursor&&restoredPlayback.ActiveCue is null,"Reloading a held page cannot replay its completed effects");
                for(var hold=0;hold<120;hold++){var silence=new short[512];mixer.Mix(silence);Check(silence.All(s=>s==0)&&game.Save()==saved,"Variable page wait adds no fixed recorded hold or gameplay clock");holds++;}
                game.ContinueNamekStoryPage();restored.ContinueNamekStoryPage();Check(game.Save()==restored.Save(),"Actual acknowledgement preserves canonical saved continuation");confirmations++;futures++;continue;
            }
            Check(position<clip.Frames&&playback.ActiveCue==cursor.Cue&&playback.SamplePosition==position,"Native scene and PCM cursor remain aligned across every phase");
            var voices=mixer.EffectVoices;playback.Synchronize(game);playback.Synchronize(game);
            Check(mixer.EffectVoices==voices&&playback.SamplePosition==position&&game.Save()==saved,"Repeated polling cannot duplicate or restart a cutaway phrase");
            var selected=cursor.Frame==0||(cursor.Frame&31)==0||cursor.Cue==PcNamekCutawayAudio.Prefix&&new[]{745,746,798,799,842,843,861,990}.Contains(cursor.Frame)||cursor.Cue==PcNamekCutawayAudio.Final&&cursor.Frame is 8 or 9 or 40;
            PcSession? copy=null;
            if(selected)
            {
                copy=PcSession.Restore(content,saved);var copyMixer=new PcAudioMixer(bank){Volume=1};var copyPlayback=new PcBattleAudioPlayback(bank,copyMixer);copyPlayback.Synchronize(copy);var count=Math.Min(512,clip.Samples.Length-position*2);var samples=new short[count];copyMixer.Mix(samples);
                Check(copy.Save()==saved&&copy.CutawayAudio==cursor&&samples.SequenceEqual(clip.Samples.AsSpan(position*2,count).ToArray()),"Saved attack/impact/gate/final-click samples restore exactly without new audio save fields");contexts++;
            }
            if(cursor.Cue==PcNamekCutawayAudio.Final&&cursor.Frame==9){Check(game.State.Story?.FieldReturn is{Phase:PcNamekFieldReturnPhase.FadeOut,Timer:1}&&mixer.EffectVoices==1,"Final click continues at9 across native owner replacement instead of retriggering at0");continuedClick=true;}
            var next=checked((int)((long)(cursor.Frame+1)*32000/60));var output=new short[(next-position)*2];mixer.Mix(output);
            Check(output.SequenceEqual(clip.Samples.AsSpan(position*2,output.Length).ToArray()),"Continuous native PCM retains exact queue echoes, real resets and all qualified release samples");
            game.TickStory();ticks++;
            if(copy is not null){copy.TickStory();Check(copy.Save()==game.Save(),"Audio integration preserves exact native saved futures");futures++;}
        }
        var terminal=game.Save();playback.Synchronize(game);var after=new short[2048];mixer.Mix(after);
        Check(game.State.Story?.FieldReturn is{Phase:PcNamekFieldReturnPhase.Caption}&&game.State.Dialogue?.Script==130&&playback.ActiveCue is null&&after.All(s=>s==0),"Actual next caption starts only after the reused final click's qualified release");
        Check(game.CutawayAudio is null&&PcAudioCues.ForSession(game) is null,"Caption130 retains the source music stop after the separate41-tick effect cursor ends");
        Check(confirmations==2&&continuedClick&&JsonSerializer.Serialize(new{game.State.Party,game.State.StoredParty,game.State.Inventory,game.State.Hand,game.State.Zeni,game.State.AttackRandom,game.State.DefenseRandom,game.State.StoryFlags,game.State.PiccoloField})==resources&&game.Save()==terminal,"Both live gates and scene handoff preserve all earned player resources/forms/grants");
        Check(Hash(requestFixture)==inputHash,"Retained native request fixture remains read-only");
        var result=new{Passed=true,Checks=checks,NativeTicks=ticks,ExactSavedFutures=futures,RestoredPcmContexts=contexts,LiveAcknowledgements=confirmations,SilentHoldPolls=holds,FinalClickContinuesIntoFieldReturn=continuedClick,NewPcmPhrases=2,ExistingClickReused=true,Reinforcement130Reused=false,NoNewAudioSaveFields=true,FixedVisualTimelineClock=true,SourceAttackInitialClock=2061,SourceImpactInitialClock=1,GlobalClockParityAccepted=false,OriginalCpuExecuted=false,RuntimeSoundEngine=false,GameWindowOpened=false,AudioDeviceOpened=false,PlayerFilesTouched=false,CampaignComplete=false};
        File.WriteAllText(report,JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true}));return result;
    }
}
