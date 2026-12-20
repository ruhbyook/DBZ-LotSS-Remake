using System.IO.Compression;
using System.Text.Json;
using System.Security.Cryptography;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeDataCompiler;
internal static class PcBattleSoundChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string audioPath,string baseAudioPath)
    {
        var bank=new PcAudioBank(audioPath);var source=new OriginalEffectData(rom);var count=0;var serviceFrames=0;var keys=new HashSet<string>();
        void Check(bool yes,string why){if(!yes)throw new InvalidOperationException(why);count++;}
        using var trace=JsonDocument.Parse(File.ReadAllText(Path.ChangeExtension(audioPath,".export.json")));
        Check(trace.RootElement.GetProperty("OfflineSpcExecuted").GetBoolean()&&!trace.RootElement.GetProperty("OriginalCpuExecuted").GetBoolean()&&!trace.RootElement.GetProperty("AudioDeviceOpened").GetBoolean(),"Audio is resolved offline, not delegated to a player sound engine");
        var sounds=trace.RootElement.GetProperty("SourceMotionAudio");
        foreach(var stem in sounds.EnumerateArray())
        {
            var id=stem.GetProperty("Id").GetString()!;var indices=stem.GetProperty("SourceClips").EnumerateArray().Select(v=>v.GetInt32()).ToArray();
            foreach(var index in indices){var motion=content.Data.BattleArtwork!.Motion!.Clips.Concat(content.Data.BattleArtwork.Skills?.Clips.Select(c=>c.Motion)??[]).ElementAt(index);Check(PcBattleAudioPlayback.Key(motion)==id,"Native timeline key exactly matches the exported source-cue asset");keys.Add(id);}
            var echo=stem.GetProperty("FrameEchoes").EnumerateArray().Select(v=>v.GetByte()).ToArray();var cues=stem.GetProperty("Cues").Deserialize<PcMotionCue[]>()!;
            var expected=PcBattleSoundReference.Dispatch(source,cues,echo);var actual=stem.GetProperty("PortWrites").EnumerateArray().Select(v=>(v.GetProperty("Frame").GetInt32(),v.GetProperty("Command").GetInt32())).ToArray();
            Check(expected.SequenceEqual(actual),"Offline audio queue/echo/retrigger/stop writes match the existing original frame-service producer");serviceFrames+=echo.Length;
            var clip=bank.Clip(id);Check(clip.LoopStart is null&&clip.Frames==stem.GetProperty("RenderedFrames").GetInt32()&&clip.Frames>=stem.GetProperty("AnimationFrames").GetInt32()*32000L/60,"A complete finite effect stem preserves sustained sounds and their source stop; no loop was invented");
        }
        Check(bank.Ids.Count==17+keys.Count&&keys.Count==sounds.GetArrayLength(),"All retained base clips and exact unique source effect timelines are present");
        // Source-score PCM must stay byte-identical when adding effects.
        Check(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(baseAudioPath))).Equals(trace.RootElement.GetProperty("BasePackSha256").GetString(),StringComparison.OrdinalIgnoreCase),"The unchanged parent audio pack is the declared source");
        using(var old=ZipFile.OpenRead(baseAudioPath))
        {
            using var doc=JsonDocument.Parse(old.GetEntry("audio.json")!.Open());
            foreach(var item in doc.RootElement.GetProperty("Clips").EnumerateArray())
            {
                var descriptor=bank.Clip(item.GetProperty("Id").GetString()!);var raw=new byte[descriptor.Samples.Length*2];Buffer.BlockCopy(descriptor.Samples,0,raw,0,raw.Length);
                Check(Convert.ToHexString(SHA256.HashData(raw)).Equals(item.GetProperty("Sha256").GetString(),StringComparison.OrdinalIgnoreCase),"Existing field/music/menu PCM remains exact");
            }
        }
        var game=PcSession.New(content,skipOpening:true);game.State.TestAssisted=true;game.BeginBattle(74);
        foreach(var e in game.State.Battle!.Enemies){e.Hp=1;e.Bp=1;e.Ki=0;}for(var i=0;i<5;i++)game.State.Hand[i]=new(8,8,0);
        game.CommitRound(game.PlanningPlayers.Select((p,c)=>new PcOrder(p,c,0,0)).ToArray());game.BeginBattlePresentation();
        for(var i=0;i<20;i++)game.TickBattlePresentation();
        var saved=game.Save();var restored=PcSession.Restore(content,saved);var mixer=new PcAudioMixer(bank){Volume=1};var playback=new PcBattleAudioPlayback(bank,mixer);playback.Synchronize(restored);
        Check(playback.ActiveCue is not null&&playback.SamplePosition==20*32000/60,"An existing mid-battle save resumes audio at its native frame instead of replaying the first hit");
        var clipNow=bank.Clip(playback.ActiveCue!);var expectedSamples=clipNow.Samples.AsSpan(playback.SamplePosition!.Value*2,2048).ToArray();var output=new short[2048];mixer.Mix(output);
        Check(output.SequenceEqual(expectedSamples),"Resumed effect PCM is the exact exported segment");var position=playback.SamplePosition;playback.Synchronize(restored);Check(playback.SamplePosition==position&&mixer.EffectVoices==1,"Polling the same owner does not restart or duplicate sounds");
        mixer.Paused=true;mixer.Mix(output);Check(output.All(x=>x==0)&&playback.SamplePosition==position,"Pause freezes effect samples");mixer.Paused=false;
        mixer.EffectSpeed=5;position=playback.SamplePosition;mixer.Mix(output);Check(playback.SamplePosition==position+1024*5,"Tab rate advances attached effect audio with game speed");
        Check(restored.Save()==saved&&game.Save()==saved,"Audio attachment/mixing changes no HP,Ki,XP,items,money,RNG or story state");
        var skillSaves=0;
        if(content.Data.BattleArtwork?.Skills is{} skills)foreach(var t in skills.Tracks.Where(t=>t.Scene==0&&!t.Enemy&&!t.Air&&t.Flags==0).DistinctBy(t=>(t.Actor,t.Action)))
        {
            var b=game.State.Battle!;b.Presentation=null;b.PhysicalVisuals=null;b.SkillVisuals=new(){[0]=new(t.Action,t.Result,t.Flags,t.Air,t.Actor,21)};b.Events=[new(0,false,0,t.Action,100,t.Result==0,false,t.Action is 44 or 51?PcBattleEventKind.PowerBoost:PcBattleEventKind.Damage)];b.EventCursor=0;game.BeginBattlePresentation();
            b.Presentation!.Frame=100;var resumed=PcSession.Restore(content,game.Save());var skillMixer=new PcAudioMixer(bank){Volume=1};var sound=new PcBattleAudioPlayback(bank,skillMixer);sound.Synchronize(resumed);
            Check(sound.ActiveCue==PcBattleAudioPlayback.Key(skills.Clips[t.Clip].Motion)&&sound.SamplePosition==100*32000/60,"A saved native beam resumes the exact PCM timeline/cursor");skillSaves++;
        }
        var music=PcAudioCues.ForSession(restored);mixer.SetMusic(music);Check(mixer.Music==music,"Effect playback does not replace battle music");
        return [$"Native battle audio:{count} checks,{keys.Count} source PCM timelines,{serviceFrames} original queue/echo service frames,exact retained parent clips,{skillSaves} mid-skill save cursors,mid-motion save cursor,PCM parity,pause,Tab rate and unchanged gameplay. No ROM/SPC/renderer/audio device/window at playback. Full scene/skill effects,physical audio acceptance and complete game remain unfinished."];
    }
}
