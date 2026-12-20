using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

internal static class PcFriezaFadeChecks
{
    internal static object Run(PcContent content,string introFixture,string audioPath,string profilePath)
    {
        var checks=0;var futures=0;var pages=0;var compared=0;
        void Check(bool value,string why){checks++;if(!value)throw new InvalidOperationException(why);}
        string Hash(string path)=>Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));
        var inputHash=Hash(introFixture);var profileHash=Hash(profilePath);
        Check(profileHash=="480F4DB2C94FB93D059B7B7C2C1503161049AA3B9ADECBABF936BF998CF13177","Pinned deterministic source41 metadata receipt");
        using var proof=JsonDocument.Parse(File.ReadAllText(profilePath));var root=proof.RootElement;
        Check(root.GetProperty("Passed").GetBoolean()&&root.GetProperty("DeterministicRepeat").GetBoolean()&&root.GetProperty("CanonicalFixedProfile").GetBoolean()&&root.GetProperty("Steps").GetInt32()==32&&root.GetProperty("PcmOutputs").GetInt32()==0,"Bounded metadata-only profile repeated without PCM output");
        var frames=root.GetProperty("Profile").GetProperty("Keyframes").EnumerateArray().Select(k=>(Sample:k.GetProperty("Sample").GetInt32(),Level:k.GetProperty("MusicLevel").GetInt32())).ToArray();
        Check(frames.Length==32&&frames[^1]==(89664,200)&&frames.Select((k,i)=>k.Level==200*(i+1)/32&&k.Sample>0&&(i==0||k.Sample>frames[i-1].Sample)).All(x=>x),"All32 ordered source fixed-point gain steps and completion");
        var bank=new PcAudioBank(audioPath);var clip=bank.Clip("music-2-01");
        var bytes=new byte[clip.Samples.Length*2];for(var i=0;i<clip.Samples.Length;i++)System.Buffers.Binary.BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(i*2),clip.Samples[i]);
        Check(Convert.ToHexString(SHA256.HashData(bytes)).Equals(root.GetProperty("MusicClip").GetProperty("Sha256").GetString(),StringComparison.OrdinalIgnoreCase),"Runtime reuses the unchanged qualified score1 PCM");
        var game=PcSession.Restore(content,File.ReadAllText(introFixture));var saved=game.Save();
        Check(game.State.Story?.Frieza?.Combat is{Phase:PcFriezaCombatPhase.SecondIntroduction}&&game.State.Dialogue?.Script==271,"Retained actual Frieza271 presentation owner");
        (PcAudioMixer Mixer,PcBattleAudioPlayback Playback) Start(PcSession g,string prior="music-2-01")
        {
            var mixer=new PcAudioMixer(bank){Volume=1};var playback=new PcBattleAudioPlayback(bank,mixer);
            mixer.SetMusic(prior);mixer.Mix(new short[2048]);Check(mixer.MusicPosition==1024,"Prior music genuinely advances before source41");
            mixer.SetMusic(PcAudioCues.ForSession(g));playback.Synchronize(g);
            Check(mixer.Music=="music-2-01"&&mixer.MusicPosition==0,"Source41 restarts once even when score1 was already playing");return(mixer,playback);
        }
        var (faded,playback)=Start(game);var fxOnly=new PcAudioMixer(bank){Volume=1};var (withFx,withFxPlayback)=Start(game,"music-2-02");
        Check(withFx.PlayEffect("menu-open-2")&&fxOnly.PlayEffect("menu-open-2"),"Existing independent effect stem starts normally");
        var total=frames[^1].Sample+256;var music=new short[total*2];var mixed=new short[music.Length];var effects=new short[music.Length];
        faded.Mix(music);withFx.Mix(mixed);fxOnly.Mix(effects);
        var step=0;
        for(var frame=0;frame<total;frame++)
        {
            while(step<frames.Length&&frame>=frames[step].Sample)step++;
            var level=step==0?0:frames[step-1].Level;
            for(var channel=0;channel<2;channel++)
            {
                var index=frame*2+channel;var expected=clip.Samples[index]*level/200;
                Check(music[index]==expected,"Native music matches every qualified sample-time gain step");
                Check(mixed[index]==(short)Math.Clamp(expected+effects[index],short.MinValue,short.MaxValue),"Music envelope leaves the existing effect stem unchanged");compared++;
            }
        }
        var at=faded.MusicPosition;for(var i=0;i<8;i++){faded.SetMusic(PcAudioCues.ForSession(game));playback.Synchronize(game);}
        Check(faded.MusicPosition==at,"Repeated owner synchronization does not restart a completed fade");
        var tail=new short[512];faded.Mix(tail);Check(tail.SequenceEqual(clip.Samples.AsSpan(at*2,tail.Length).ToArray()),"Completed fade returns to exact unscaled bundled PCM");

        var (preferences,prefsPlayback)=Start(game);var (control,controlPlayback)=Start(game);
        foreach(var mixer in new[]{preferences,control}){mixer.Volume=.37f;mixer.EffectSpeed=1.75;mixer.PlayEffect("menu-open-2");}
        preferences.Muted=true;preferences.Paused=true;var pausePosition=preferences.MusicPosition;var effectPosition=preferences.EffectPosition("menu-open-2");
        prefsPlayback.Synchronize(game);var silent=new short[1024];preferences.Mix(silent);
        Check(silent.All(x=>x==0)&&preferences.MusicPosition==pausePosition&&preferences.EffectPosition("menu-open-2")==effectPosition,"Pause freezes both gain/PCM cadence and effect voice");
        preferences.Paused=false;preferences.Mix(silent);control.Mix(new short[1024]);
        Check(silent.All(x=>x==0)&&preferences.MusicPosition==control.MusicPosition&&preferences.EffectPosition("menu-open-2")==control.EffectPosition("menu-open-2"),"Muted music and effects advance with the same clocks");
        preferences.Muted=false;var actual=new short[8192];var expectedNext=new short[8192];preferences.Mix(actual);control.Mix(expectedNext);
        Check(actual.SequenceEqual(expectedNext)&&preferences.Volume==.37f&&preferences.EffectSpeed==1.75&&!preferences.Paused&&!preferences.Muted,"Unmuting preserves the profile, effects and user preferences");
        Check(game.Save()==saved,"Profile mixing and cue polling are read-only for gameplay/save state");

        var restored=PcSession.Restore(content,saved);var (fresh,freshPlayback)=Start(restored);var (same,samePlayback)=Start(game);
        var a=new short[8192];var b=new short[8192];fresh.Mix(a);same.Mix(b);
        Check(a.SequenceEqual(b)&&restored.Save()==saved&&game.Save()==saved,"Fresh restored native host uses the same fixed profile without saved audio fields");futures++;
        while(game.State.Dialogue is not null)
        {
            Check(pages<32,"Bounded actual271 acknowledgement sequence");var copy=PcSession.Restore(content,game.Save());
            game.AdvanceDialogue();copy.AdvanceDialogue();Check(game.Save()==copy.Save(),"Actual acknowledgement preserves exact saved continuation");futures++;pages++;
            var previous=faded.MusicPosition;faded.SetMusic(PcAudioCues.ForSession(game));playback.Synchronize(game);
            Check(faded.MusicPosition==previous,"Dialogue pages and real battle resume retain the current score voice");
        }
        Check(game.State.Phase==PcPhase.Battle&&game.State.Battle?.Encounter==84,"Actual271 dialogue returns to encounter84 planning");
        var unrelated=new PcAudioMixer(bank){Volume=1};var unrelatedPlayback=new PcBattleAudioPlayback(bank,unrelated);
        unrelated.SetMusic("music-2-02");unrelatedPlayback.Synchronize(restored);
        Check(unrelated.Music=="music-2-02","A different host-selected cue cannot acquire the Frieza track");
        unrelated.SetMusic(null);unrelatedPlayback.Synchronize(restored);Check(unrelated.Music is null,"Title/silent ownership cannot start Frieza music");
        fresh.SetMusic("music-2-02");fresh.Mix(a);Check(a.SequenceEqual(bank.Clip("music-2-02").Samples.AsSpan(0,a.Length).ToArray()),"Changing music cancels the scoped gain for unrelated tracks");
        fresh.Stop();freshPlayback.Reset();fresh.SetMusic("music-2-01");fresh.Mix(a);Check(a.SequenceEqual(clip.Samples.AsSpan(0,a.Length).ToArray()),"Ordinary score1 remains unscaled without a Frieza transition owner");
        Check(Hash(introFixture)==inputHash&&Hash(profilePath)==profileHash,"Both retained fixtures stay read-only");
        return new{Passed=true,Checks=checks,ComparedStereoFrames=total,ComparedChannelSamples=compared,SourceSteps=32,CompletionSample=frames[^1].Sample,ExactSavedFutures=futures,RealAcknowledgements=pages,ProfileSha256=profileHash,UnchangedQualifiedPcm=true,CanonicalFixedProfile=true,Source41GainProfile=true,ArbitraryDspHistoryEquivalence=false,MusicPositionSerialized=false,NewSaveFields=0,OriginalCpuExecuted=false,SpcExecuted=false,AudioDeviceOpened=false,PlayerFilesTouched=false,CampaignComplete=false};
    }
}
