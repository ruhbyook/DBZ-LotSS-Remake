using System.Text.Json;
using System.Security.Cryptography;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeGame;
internal static class PcSuperSaiyanPlaybackChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string inputPath,string audioPath,string output)
    {
        using var inputs=JsonDocument.Parse(File.ReadAllText(inputPath));var bank=new PcAudioBank(audioPath);
        var checks=0;var futures=0;var guards=0;var frames=0;var waits=0;var confirms=0;var rasters=0;var pcm=0;var rounds=0;
        void Check(bool yes,string why){checks++;if(!yes)throw new InvalidOperationException(why);}
        string Json(object value)=>JsonSerializer.Serialize(value);
        void Step(PcSession s,Action<PcSession> action)
        {var save=s.Save();var copy=PcSession.Restore(content,save);Check(copy.Save()==save,"Canonical movie save");action(s);action(copy);Check(s.Save()==copy.Save(),"Exact movie saved future");_=PcSession.Restore(content,s.Save());futures++;}
        void Reject(PcSession s,Action<PcSave> edit)
        {var d=JsonSerializer.Deserialize<PcSave>(s.Save())!;edit(d);try{PcSession.Restore(content,Json(d));}catch(InvalidDataException){guards++;return;}throw new Exception("Malformed Super Saiyan movie accepted.");}
        void Refuse(PcSession s,Action<PcSession> action)
        {var save=s.Save();try{action(s);}catch(InvalidOperationException){Check(s.Save()==save,"Refused movie command has no side effects");guards++;return;}throw new Exception("Illegal movie command accepted.");}
        string Domain(PcSession s)=>Json(new{s.State.Party,s.State.StoredParty,s.State.Inventory,s.State.Zeni,s.State.AttackRandom,s.State.DefenseRandom,s.State.Story,s.State.Phase,Enemies=s.State.Battle!.Enemies,Round=s.State.Battle.Round});
        foreach(var variant in new[]{57,58,0})
        {
            var path=inputs.RootElement.GetProperty(variant==58?"Saved58":"Saved57").GetString()!;var sourceBytes=File.ReadAllBytes(path);var s=PcSession.Restore(content,System.Text.Encoding.UTF8.GetString(sourceBytes));var b=s.State.Battle!;
            while(b.Events[b.EventCursor].Kind!=PcBattleEventKind.SuperSaiyan)s.AdvanceEvent();
            if(variant==0){s.State.TestAssisted=true;b.SuperSaiyanVisuals![b.EventCursor]=new(0,127);}
            var request=b.SuperSaiyanVisuals![b.EventCursor];var domain=Domain(s);
            Step(s,x=>x.BeginBattlePresentation());var p=b.Presentation!;var track=s.ActiveSuperSaiyan!;
            Check(track.Player==request.Player&&track.KnockoutMask==request.KnockoutMask&&p.Frames==track.Captions.Length,"Actual request selects matching finite movie");
            File.WriteAllText(PcCapturePaths.State(content,output,$"super-saiyan-{variant}-start"),s.Save());
            // Directed source comparison for the newly connected owner only.
            // The unchanged381-context asset catalogue is not re-run here.
            var expected=new List<string>();
            PcRaditzSceneReference.BuildSuperSaiyan(new OriginalEffectData(rom),new OriginalBattleGraphics(rom),request.Player,56,false,1,
                (pixels,size,depth)=>{using var h=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);h.AppendData(pixels);if(depth is not null)h.AppendData(depth);return "battle/super-saiyan/"+Convert.ToHexString(h.GetHashAndReset());},
                (frame,m,v,layers)=>expected.Add(Convert.ToHexString(SHA256.HashData(layers.Reference(m,v,actors:true,fill:layers.Flashed||layers.TerrainMask(m)==0)))),(byte)request.KnockoutMask);
            Check(expected.Count==p.Frames,"Native movie length matches directed original projection");
            var mixer=new PcAudioMixer(bank){Volume=1};var sound=new PcBattleAudioPlayback(bank,mixer);sound.Synchronize(s);var cue=sound.ActiveCue!;Check(cue==PcBattleAudioPlayback.Key(content.Data.BattleArtwork!.Skills!.Clips[track.Clip].Motion),"Native scene starts its qualified PCM timeline");
            Refuse(s,x=>x.ConfirmSuperSaiyanCaption());Refuse(s,x=>x.AdvanceEvent());Refuse(s,x=>x.CommitRound([]));
            Reject(s,x=>x.Battle!.Presentation!.SuperSaiyanTrack=content.Data.SuperSaiyan!.Tracks.Length);Reject(s,x=>x.Battle!.Presentation!.ConfirmedGates=-1);Reject(s,x=>x.Battle!.Presentation!.ConfirmedGates=track.Gates.Length+1);
            Reject(s,x=>x.Battle!.Presentation!.Frame=-1);Reject(s,x=>x.Battle!.Presentation!.PlayerIdentity=59);Reject(s,x=>x.Battle!.Presentation!.SkillClip=track.Clip);
            while(s.BattlePresentationActive)
            {
                p=s.State.Battle!.Presentation!;var frame=p.Frame;
                var pixels=PcBattleRenderer.Render(s,includeTerrain:false);Check(Convert.ToHexString(SHA256.HashData(pixels))==expected[frame],"Connected source/native Super Saiyan arena frame"+frame);rasters++;
                Check(PcSuperSaiyanRenderer.Caption(s)==track.Captions[frame],"Native caption uses resolved source timeline");
                Check(Domain(s)==domain,"Movie ticks/confirmations do not alter gameplay resources or RNG");
                if(frame==p.Frames/2)File.WriteAllText(PcCapturePaths.State(content,output,$"super-saiyan-{variant}-middle"),s.Save());
                if(s.SuperSaiyanNeedsConfirmation)
                {
                    var gate=p.ConfirmedGates;File.WriteAllText(PcCapturePaths.State(content,output,$"super-saiyan-{variant}-gate{gate}"),s.Save());
                    Reject(s,x=>x.Battle!.Presentation!.Frame=frame+1);if(gate>0)Reject(s,x=>x.Battle!.Presentation!.ConfirmedGates=0);
                    var before=s.Save();for(var tick=0;tick<24;tick++){Step(s,x=>x.TickBattlePresentation());waits++;}Check(s.Save()==before,"Caption cannot auto-advance while waiting");
                    sound.Synchronize(s);var hold=s.SuperSaiyanAudioHold!.Value;var silent=new short[4096];for(var i=0;i<128&&sound.SamplePosition<hold;i++)mixer.Mix(silent);
                    Check(sound.SamplePosition==hold,"PCM cannot run into the unconfirmed next cue");mixer.Mix(silent);Check(silent.All(v=>v==0),"Held scene PCM is silent without muting background music");
                    var music=new PcAudioMixer(bank){Volume=1};music.SetMusic("music-2-06");var waitSound=new PcBattleAudioPlayback(bank,music);waitSound.Synchronize(s);music.Mix(silent);Check(music.MusicPosition==silent.Length/2&&waitSound.SamplePosition==hold,"Music continues while scene PCM waits");pcm++;
                    Step(s,x=>x.ConfirmSuperSaiyanCaption());confirms++;sound.Synchronize(s);Refuse(s,x=>x.ConfirmSuperSaiyanCaption());
                }
                // A fresh mixer at a saved frame must seek the same canonical
                // PCM point; confirmed gate frames resume at the next sample.
                var fresh=new PcAudioMixer(bank){Volume=1};var playback=new PcBattleAudioPlayback(bank,fresh);playback.Synchronize(s);
                var offset=(frame+(track.Gates.Any(g=>g.Frame==frame)?1:0))*PcAudioBank.SampleRate/60;var samples=new short[64];fresh.Mix(samples);var clip=bank.Clip(playback.ActiveCue!);
                Check(samples.AsSpan().SequenceEqual(clip.Samples.AsSpan(offset*2,samples.Length)),"Saved movie PCM segment uses canonical frame offset");pcm++;
                Step(s,x=>x.TickBattlePresentation());frames++;
            }
            Check(s.State.Battle!.EventCursor==b.Events.FindIndex(e=>e.Kind==PcBattleEventKind.SuperSaiyan)+1,"Movie completion advances its event once");
            Check(Domain(s)==domain,"Completed scene retains already-resolved battle state");
            while(s.State.Battle.EventCursor<s.State.Battle.Events.Count)Step(s,x=>x.AdvanceEvent());
            if(s.State.Phase==PcPhase.Battle)
            {
                var player=s.PlanningPlayers.First();Step(s,x=>x.CommitRound([new(player,0,0,0)]));rounds++;
                Check(!s.State.Battle!.Events.Any(e=>e.Kind==PcBattleEventKind.SuperSaiyan),"Following actual round never repeats transformed Goku request");
                while(s.State.Battle.EventCursor<s.State.Battle.Events.Count)Step(s,x=>x.AdvanceEvent());
            }
            File.WriteAllText(PcCapturePaths.State(content,output,$"super-saiyan-{variant}-after"),s.Save());Check(sourceBytes.SequenceEqual(File.ReadAllBytes(path)),"Earlier source save stays read-only");
        }
        return [$"Native Super Saiyan playback:{checks} checks,{frames} movie ticks,{waits} held ticks,{confirms} confirmations,{rasters} directed source/native arena frames,{pcm} saved/held PCM segments,{futures} exact saved futures,{guards} refusals and{rounds} following actual rounds. Two retained57/58 requests and a staged ordinary/all-deaths context.","Native movie,input gates,caption pixels and bounded PCM are connected. Held visuals/PCM currently pause;arbitrary-wait original idle animation/sustained sound and global cadence are not source-qualified. No original CPU/machine,game window,audio device or player-file write. Full campaign remains unfinished."];
    }
}
