using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakePc;

internal static partial class PcInstallVerification
{
    // Developer-only read-only installed check. Normal startup takes no save.
    internal static void GuardCinematic(PcContent content,string input,string report)
    {
        var bytes=File.ReadAllBytes(input);var game=PcSession.Restore(content,System.Text.Encoding.UTF8.GetString(bytes));
        if(content.Data.NamekGuardCinematic is not{} scene||game.State.Story?.Guards is not{Phase:PcNamekGuardPhase.Cinematic,CinematicFrame:0})
            throw new InvalidDataException("Expected a saved guard cinematic entry.");
        string Resources(PcSession g)=>JsonSerializer.Serialize(new{Party=g.State.Party.Select(p=>new{p.Curve,p.Id,p.Level,p.Hp,p.Ki,p.Bp,p.Experience,p.MaxHp,p.MaxKi}),g.State.StoredParty,g.State.Inventory,g.State.Zeni,g.State.StoredGravityWins});
        if(game.State.Story.Guards.FullMovie){GuardFullFilm(content,game,input,report,bytes);return;}
        var resources=Resources(game);var ticks=0;var confirmations=0;var rendered=0;var futures=0;
        while(game.State.Story?.Guards is{Phase:PcNamekGuardPhase.Cinematic} guard)
        {
            if(ticks+confirmations>=500)throw new InvalidDataException("Installed guard cinematic stalled.");
            var frame=guard.CinematicFrame!.Value;
            if(!PcEarlyStoryRenderer.Render(game).AsSpan().SequenceEqual(content.Pixels(scene.Frames[frame])))
                throw new InvalidDataException("Installed guard picture differs.");
            rendered++;
            var confirmation=game.NamekStoryConfirmation;
            var checkpoint=frame==0||frame==scene.Frames.Length-1||confirmation;
            PcSession? copy=null;
            if(checkpoint)
            {
                var saved=game.Save();copy=PcSession.Restore(content,saved);
                if(copy.Save()!=saved)throw new InvalidDataException("Installed guard save changed.");
            }
            void Advance(PcSession g){if(confirmation)g.ContinueNamekStoryPage();else g.TickStory();}
            Advance(game);if(confirmation)confirmations++;else ticks++;
            if(copy is not null){Advance(copy);if(copy.Save()!=game.Save())throw new InvalidDataException("Installed guard saved future differs.");futures++;}
            if(Resources(game)!=resources)throw new InvalidDataException("Installed guard scene changed party resources.");
        }
        if(confirmations!=scene.Pauses.Length||game.State.Battle is not{Encounter:89,Round:1})
            throw new InvalidDataException("Installed guard cinematic did not enter fresh runner combat.");
        if(!bytes.SequenceEqual(File.ReadAllBytes(input)))throw new InvalidDataException("Installed guard check changed its input.");
        File.WriteAllText(report,JsonSerializer.Serialize(new{Passed=true,Mode="independent-pc-guard-cinematic",RuntimeVersion=Version(),SourceFrames=scene.Frames.Length,RenderedFrames=rendered,NativeTimedTicks=ticks,InteractiveConfirmations=confirmations,ExactSavedFutures=futures,FreshRunnerEncounter=89,SourceSaveReadOnly=true,Assemblies=Inspect(),NoRomRequired=true,NoEmulatorCore=true,NoGameWindow=true,NoAudioDevice=true,NoPlayerFilesChanged=true,CampaignComplete=false}));
    }
    private static void GuardFullFilm(PcContent content,PcSession game,string input,string report,byte[] source)
    {
        string Domain()=>JsonSerializer.Serialize(new{Party=game.State.Party.Select(p=>new{p.Id,p.Curve,p.Level,p.Hp,p.Ki,p.Bp,p.Experience,p.MaxHp,p.MaxKi}),game.State.StoredParty,game.State.Inventory,game.State.Hand,game.State.Zeni});
        var domain=Domain();var pictures=0;var futures=0;var confirmations=0;
        while(game.State.Story?.Guards?.Phase is PcNamekGuardPhase.Cinematic or PcNamekGuardPhase.RunnerEntry)
        {
            if(++pictures>1200)throw new InvalidDataException("Installed complete Freeza entrance stalled.");
            var saved=game.Save();var pixels=PcEarlyStoryRenderer.Render(game);var copy=PcSession.Restore(content,saved);
            if(pixels.Length!=256*239*4||game.Save()!=saved||copy.Save()!=saved||!pixels.SequenceEqual(PcEarlyStoryRenderer.Render(copy)))throw new InvalidDataException("Installed complete scene or saved picture differs.");
            var confirm=game.NamekStoryConfirmation;
            if(confirm)
            {
                for(var wait=0;wait<19;wait++){game.TickNamekStoryWait();copy.TickNamekStoryWait();if(game.Save()!=copy.Save()||Domain()!=domain)throw new InvalidDataException("Installed movie wait changed its future/resources.");futures++;}
                game.ContinueNamekStoryPage();copy.ContinueNamekStoryPage();confirmations++;
            }
            else{game.TickStory();copy.TickStory();}
            if(game.Save()!=copy.Save()||Domain()!=domain)throw new InvalidDataException("Installed complete movie handoff differs.");futures++;
        }
        if(confirmations!=5||pictures!=832||game.State.Battle is not{Encounter:89,Round:1}||game.State.Battle.Enemies.Single() is not{Id:100,Hp:1500})throw new InvalidDataException("Installed movie skipped or replayed the third-form encounter.");
        if(!source.SequenceEqual(File.ReadAllBytes(input)))throw new InvalidDataException("Installed check changed its saved input.");
        File.WriteAllText(report,JsonSerializer.Serialize(new{Passed=true,Mode="independent-pc-complete-guard-film",RenderedFrames=pictures,InteractiveConfirmations=confirmations,ExactSavedFutures=futures,FreshRunnerEncounter=89,SourceSaveReadOnly=true,NoRomRequired=true,NoEmulatorCore=true,NoGameWindow=true,NoAudioDevice=true,NoPlayerFilesChanged=true,CampaignComplete=false}));
    }

}
