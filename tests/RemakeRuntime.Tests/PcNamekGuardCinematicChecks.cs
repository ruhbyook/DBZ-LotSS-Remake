using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

internal static class PcNamekGuardCinematicChecks
{
    internal static object Run(PcContent content,string runnerFixture,string media,string report)
    {
        var checks=0;var futures=0;var guards=0;var pictures=0;var confirmations=0;var ticks=0;
        void Check(bool ok,string why){checks++;if(!ok)throw new InvalidOperationException(why);}
        string Json(object value)=>JsonSerializer.Serialize(value);
        void Canonical(PcSession game){var save=game.Save();Check(PcSession.Restore(content,save).Save()==save,"Guard cinematic canonical save");futures++;}
        void Step(PcSession game,Action<PcSession> action)
        {var copy=PcSession.Restore(content,game.Save());action(game);action(copy);Check(game.Save()==copy.Save(),"Guard cinematic exact saved future");Canonical(game);}
        void Reject(PcSession game,Action<PcSave> edit)
        {var state=JsonSerializer.Deserialize<PcSave>(game.Save())!;edit(state);try{PcSession.Restore(content,Json(state));}catch(InvalidDataException){guards++;return;}throw new InvalidOperationException("Malformed guard cinematic accepted");}
        var sourceHash=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(runnerFixture)));
        var scene=content.Data.NamekGuardCinematic??throw new InvalidDataException("Missing guard cinematic content.");
        Check(scene.Frames.Length==425&&scene.Pauses.Length>0,"Qualified425-frame scene has real confirmation gates");
        using var archive=ZipFile.OpenRead(media);using var metadata=archive.GetEntry("manifest.json")!.Open();
        var manifest=JsonSerializer.Deserialize<PcNamekGuardCinematicData>(metadata)!;
        Check(manifest.Frames.SequenceEqual(scene.Frames)&&manifest.Pauses.SequenceEqual(scene.Pauses),"Bundled timeline and real acknowledgements retain qualified media contract");
        foreach(var frame in new[]{0,424}.Concat(scene.Pauses.SelectMany(p=>new[]{p.Frame,p.ResumeFrame})).Distinct())
        {
            using var input=archive.GetEntry("images/"+scene.Frames[frame]+".rgba")!.Open();using var bytes=new MemoryStream();input.CopyTo(bytes);
            Check(content.Pixels(scene.Frames[frame]).AsSpan().SequenceEqual(bytes.ToArray()),"Qualified endpoint/page raster preserved in bundled content");pictures++;
        }
        var game=PcSession.Restore(content,File.ReadAllText(runnerFixture));var state=JsonSerializer.Deserialize<PcSave>(game.Save())!;
        Check(state.Story?.Guards is{Wave:3,Phase:PcNamekGuardPhase.Runner},"Retained runner predecessor belongs to the actual guard chapter");
        // Isolated scene-entry component: reuse its real party/resources, then
        // restore the preceding source message276 boundary without replaying
        // the three completed guard battles or crediting an earned campaign.
        state.TestAssisted=true;state.Phase=PcPhase.Field;state.Battle=null;state.Dialogue=new(){Script=276};
        state.Story!.Scene=new(){Kind=PcEarlySceneKind.NamekGuards};var guard=state.Story.Guards!;
        guard.Phase=PcNamekGuardPhase.Transformation;guard.CinematicFrame=null;guard.Preview=PcFighter.Create(content.Data,54);guard.Timer=0;guard.Runner=null;guard.RunnerRounds=0;
        game=PcSession.Restore(content,Json(state));var prelude=game.Save();
        void Intro(PcSession play)
        {for(var i=0;play.State.Dialogue is not null;i++){Check(i<16,"Guard introduction terminates");Step(play,s=>s.AdvanceDialogue());}}
        Intro(game);Check(game.State.Story!.Guards is{Phase:PcNamekGuardPhase.Cinematic,CinematicFrame:0}&&game.State.Battle is null,"Message276 starts cinematic1A before any fresh runner combat");
        string Resources(PcSession play)=>Json(new{Party=play.State.Party.Select(p=>new{p.Curve,p.Id,p.Level,p.Hp,p.Ki,p.Bp,p.Experience,p.MaxHp,p.MaxKi}),play.State.StoredParty,play.State.Inventory,play.State.Zeni,play.State.StoredGravityWins});
        File.WriteAllText(report+".entry.pcsave.json",game.Save());
        var resources=Resources(game);Reject(game,s=>s.Story!.Guards!.CinematicFrame=-1);Reject(game,s=>s.Story!.Guards!.CinematicFrame=425);
        Reject(game,s=>s.Story!.Guards!.CinematicFrame=null);Reject(game,s=>s.Story!.Guards!.Timer=1);
        Reject(game,s=>s.Story!.Guards!.Phase=PcNamekGuardPhase.AfterEscape);Reject(game,s=>s.Dialogue=new(){Script=154});
        while(game.State.Story?.Guards is{Phase:PcNamekGuardPhase.Cinematic} active)
        {
            Check(ticks+confirmations<500,"Guard animation has a bounded native continuation");
            Check(!game.CanOpenFieldItems&&!game.CanOpenCharacterTools&&!game.CanOpenPartyStatus,"Guard scene owns gameplay control");
            var frame=active.CinematicFrame!.Value;var picture=PcEarlyStoryRenderer.Render(game);
            Check(picture.AsSpan().SequenceEqual(content.Pixels(scene.Frames[frame])),"Native guard renderer selects the saved finite frame");
            if(game.NamekStoryConfirmation)
            {
                Check(!game.StoryNeedsTicks,"Source page waits for an actual player acknowledgement");
                var before=game.Save();try{game.TickStory();throw new Exception("Guard page advanced without confirmation");}catch(InvalidOperationException){}
                Check(game.Save()==before,"Refused timed tick cannot consume a page");
                var expected=scene.Pauses.Single(p=>p.Frame==frame).ResumeFrame;
                Step(game,s=>s.ContinueNamekStoryPage());Check(game.State.Story!.Guards!.CinematicFrame==expected,"Acknowledgement resumes at its source continuation frame");confirmations++;
            }
            else{Check(game.StoryNeedsTicks,"Guard animation owns each timed frame");Step(game,s=>s.TickStory());ticks++;}
            if(game.State.Story?.Guards?.Phase==PcNamekGuardPhase.Cinematic)Check(Resources(game)==resources,"Movie cannot change party stats, stock, XP, economy or stored training");
        }
        Check(confirmations==scene.Pauses.Length&&game.State.Story?.Guards is{Phase:PcNamekGuardPhase.Runner,CinematicFrame:null}&&game.State.Battle is{Encounter:89,Round:1},"All acknowledgements lead once to fresh encounter89");
        Check(Resources(game)==resources,"Scene to runner grants no fake Frieza victory, reward, healing or growth");Canonical(game);
        File.WriteAllText(report+".runner.pcsave.json",game.Save());
        // The optional data extension does not change preserved older packs.
        content.Data.NamekGuardCinematic=null;
        try{var old=PcSession.Restore(content,prelude);Intro(old);Check(old.State.Battle?.Encounter==89&&old.State.Story!.Guards!.CinematicFrame is null,"Older content retains its existing runner handoff");Canonical(old);}
        finally{content.Data.NamekGuardCinematic=scene;}
        Check(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(runnerFixture)))==sourceHash,"Retained input is read-only");
        var result=new{Passed=true,Checks=checks,ExactSavedFutures=futures,MalformedStatesRejected=guards,QualifiedRasters=pictures,InteractiveConfirmations=confirmations,NativeTimedTicks=ticks,SourceFrames=425,FreshRunnerEncounter=89,AssistedSceneEntry=true,CampaignComplete=false,OriginalCpuExecuted=false,PlayerFilesTouched=false,GameWindowOpened=false,AudioDeviceOpened=false,HumanKiSessionsUsed=0};
        File.WriteAllText(report,JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true}));return result;
    }
}
