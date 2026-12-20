using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeDataCompiler;

internal static class PcLateGokuChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string inputsPath,string audioPath,string output)
    {
        using var inputs=JsonDocument.Parse(File.ReadAllText(inputsPath));var path=inputs.RootElement.GetProperty("Surrogate").GetString()!;var original=File.ReadAllBytes(path);
        var g=PcSession.Restore(content,System.Text.Encoding.UTF8.GetString(original));var checks=0;var futures=0;var guards=0;var pcm=0;var rasters=0;
        void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);checks++;}
        string Json(object value)=>JsonSerializer.Serialize(value);
        void Step(Action<PcSession> action)
        {
            var saved=g.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Late Goku canonical save");action(g);action(copy);Check(g.Save()==copy.Save(),"Late Goku exact saved future");_=PcSession.Restore(content,g.Save());futures++;
        }
        void Reject(Action<PcSave> edit)
        {
            var saved=JsonSerializer.Deserialize<PcSave>(g.Save())!;edit(saved);try{PcSession.Restore(content,Json(saved));}catch(InvalidDataException){guards++;return;}throw new InvalidOperationException("Malformed late Goku movie accepted");
        }
        Check(g.State.Story?.ThirdFrieza is{Phase:PcThirdFriezaPhase.SurrogateBattle}&&g.State.Battle is{Encounter:110,Round:2},"Retained native surrogate checkpoint");
        // Explicit callback fixture at the already-qualified surviving round4
        // boundary. This tests the new movie owner, not another combat strategy.
        g.State.TestAssisted=true;g.State.Battle!.Round=5;g.State.Battle.Events.Clear();g.State.Battle.EventCursor=0;
        // Retained legacy saves still use the old finite owner. New callbacks and
        // their interactive return are qualified separately by PcGokuReturnChecks.
        var completeReturn=content.Data.LateGoku!.Return;content.Data.LateGoku.Return=null;
        try{typeof(PcSession).GetMethod("TryThirdFriezaArrival",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.Invoke(g,null);}
        finally{content.Data.LateGoku.Return=completeReturn;}
        Check(g.State.Dialogue?.Script==135&&g.State.Party.Count==1,"Native arrival callback stores allies and selects Goku/caption135");_=PcSession.Restore(content,g.Save());
        while(g.State.Dialogue is not null)Step(s=>s.AdvanceDialogue());
        Check(g.LateGokuMovieActive&&g.StoryNeedsTicks&&g.State.Story!.ThirdFrieza!.ArrivalFrame==0,"Caption starts finite native movie instead of skipping it");
        File.WriteAllText(PcCapturePaths.State(content,output,"late-goku-movie-start"),g.Save());
        var start=g.Save();var stored=Json(g.State.StoredParty);var resources=Json(new{g.State.Inventory,g.State.Hand,g.State.Zeni,g.State.AttackRandom});
        var beforeGoku=JsonSerializer.Deserialize<PcFighter>(Json(g.State.Party[0]))!;var opponent=Json(g.State.Story!.ThirdFrieza!.SurrogateOpponent!);var order=g.State.Story.ThirdFrieza.ReadyOrder.ToArray();
        Reject(s=>s.Story!.ThirdFrieza!.ArrivalFrame=-1);Reject(s=>s.Story!.ThirdFrieza!.ArrivalFrame=915);Reject(s=>s.Story!.ThirdFrieza!.ArrivalFrame=null);Reject(s=>s.Story!.ThirdFrieza!.SurrogateRound=3);Reject(s=>s.Story!.ThirdFrieza!.ReadyOrder=[]);Reject(s=>s.Dialogue=new(){Script=135});Reject(s=>s.Phase=PcPhase.Battle);
        using var media=ZipFile.OpenRead(inputs.RootElement.GetProperty("Media").GetString()!);using var json=JsonDocument.Parse(media.GetEntry("manifest.json")!.Open());var rows=json.RootElement.GetProperty("Frames");
        var bank=new PcAudioBank(audioPath);var voice=new PcAudioMixer(bank){Volume=1};var sound=new PcBattleAudioPlayback(bank,voice);sound.Synchronize(g);Check(sound.ActiveCue==content.Data.LateGoku!.AudioCue&&voice.EffectVoices==1,"Movie PCM starts once");
        for(var frame=0;frame<915;frame++)
        {
            Check(g.State.Story!.ThirdFrieza!.ArrivalFrame==frame&&Json(g.State.StoredParty)==stored&&Json(new{g.State.Inventory,g.State.Hand,g.State.Zeni,g.State.AttackRandom})==resources&&Json(g.State.Party[0])==Json(beforeGoku),"Saved movie frame cannot mutate fighters, resources or RNG");
            var locked=g.Save();Check(!g.Move(1,0)&&!g.CanOpenFieldItems&&g.Save()==locked,"Movie owns field commands");
            if(frame%64==0||frame==914)
            {
                var pixels=PcEarlyStoryRenderer.Render(g);using var source=media.GetEntry("images/"+rows[frame+62].GetProperty("Image").GetString()+".rgba")!.Open();using var bytes=new MemoryStream();source.CopyTo(bytes);
                Check(pixels.Length==256*239*4&&pixels.SequenceEqual(bytes.ToArray()),"Connected native image equals exported original frame");rasters++;
                var restored=PcSession.Restore(content,g.Save());var mixer=new PcAudioMixer(bank){Volume=1};var playback=new PcBattleAudioPlayback(bank,mixer);playback.Synchronize(restored);var at=frame*PcAudioBank.SampleRate/60;
                Check(playback.ActiveCue==content.Data.LateGoku.AudioCue&&playback.SamplePosition==at,"Saved arrival resumes exact converted PCM frame");var samples=new short[512];mixer.Mix(samples);Check(samples.SequenceEqual(bank.Clip(content.Data.LateGoku.AudioCue).Samples.AsSpan(at*2,512).ToArray()),"Restored movie PCM matches the native bank");pcm++;
                File.WriteAllBytes(Path.Combine(PcCapturePaths.Root(content,output),$"late-goku-{frame}.rgba"),pixels);
                if(frame==128)File.WriteAllText(PcCapturePaths.State(content,output,"late-goku-movie-middle"),g.Save());
            }
            sound.Synchronize(g);Check(voice.EffectVoices==1,"Synchronizing the same movie never retriggers its audio");Step(s=>s.TickStory());
        }
        Check(!g.LateGokuMovieActive&&g.State.Story is null&&g.State.X==1968&&g.State.Y==864&&g.State.Party.Count==1,"Movie finishes at the original solo-Goku field");
        var expected=PcReferenceCombat.LevelUp(rom,beforeGoku.ToRecord(content.Data),0,beforeGoku.Experience,grant:(49-beforeGoku.Level)&255);var hero=g.State.Party[0];
        Check((hero.Level,hero.Hp,hero.Ki,hero.MaxHp,hero.MaxKi,hero.Bp,hero.Experience)==(expected.Level,expected.Hp,expected.Ki,expected.MaxHp,expected.MaxKi,expected.Bp,expected.Experience)&&hero.BodyFlags==beforeGoku.BodyFlags,"Original growth applies once after the movie, preserving readiness");
        Check(Json(g.State.StoredParty)==stored&&Json(new{g.State.Inventory,g.State.Hand,g.State.Zeni,g.State.AttackRandom})==resources&&Json(g.State.LateFriezaField!.Opponent)==opponent&&g.State.LateFriezaField.ReadyOrder.SequenceEqual(order),"Waiting records, living Frieza and resources stay exact");
        Check(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)))==Convert.ToHexString(SHA256.HashData(original)),"Retained input save stays unchanged");
        File.WriteAllText(PcCapturePaths.State(content,output,"late-goku-movie-field"),g.Save());
        foreach(var cap in new[]{false,true})
        {
            g=PcSession.Restore(content,start);var heroCase=PcFighter.Create(content.Data,57,0,cap?content.Data.Curves.Single(c=>c.Id==0).Levels.Max(l=>l.Level):36);heroCase.Hp=cap?5:0;heroCase.Ki=1;heroCase.BodyFlags=128;g.State.Party[0]=heroCase;g.State.Story!.ThirdFrieza!.ArrivalFrame=914;
            var expectedCase=PcReferenceCombat.LevelUp(rom,heroCase.ToRecord(content.Data),0,heroCase.Experience,grant:(49-heroCase.Level)&255);Step(s=>s.TickStory());var grown=g.State.Party[0];
            Check((grown.Level,grown.Hp,grown.Ki,grown.MaxHp,grown.MaxKi,grown.Bp,grown.Experience)==(expectedCase.Level,expectedCase.Hp,expectedCase.Ki,expectedCase.MaxHp,expectedCase.MaxKi,expectedCase.Bp,expectedCase.Experience)&&grown.BodyFlags==128,"Movie end preserves original cap/KO growth and readiness rules");
        }
        return [$"Late Goku native movie: {checks} checks,staged native round4 callback,915 movie frames,{futures} exact saved futures,{guards} malformed refusals,{rasters} original-image comparisons and{pcm} saved PCM segments. Waiting records/opponent and once-only growth preserved. Controlled component, not earned campaign acceptance."];
    }
}
