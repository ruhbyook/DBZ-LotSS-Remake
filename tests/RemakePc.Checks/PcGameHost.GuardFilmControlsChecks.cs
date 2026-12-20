using System.Text.Json;
using DbzLotss.RemakeRuntime;
using Raylib_cs;
namespace DbzLotss.RemakePc;
internal sealed partial class PcGameHost
{
    internal static object VerifyGuardFilmControls(PcContent content,string directory)
    {
        var checks=0;var futures=0;var gates=0;var audio=0;
        void Check(bool value,string why){checks++;if(!value)throw new InvalidDataException(why);}
        var fixtures=new[]{"native-movie-pause-0","native-movie-pause-1","native-movie-pause-2","native-runner-pause-0","native-runner-pause-1"};
        foreach(var name in fixtures)
        {
            var path=Path.Combine(directory,name+".pcsave.json");var seed=File.ReadAllText(path);
            foreach(var controller in new[]{false,true})
            {
                using var host=new PcGameHost(content,"");host.title=false;host.session=PcSession.LoadSave(content,seed);var g=host.session;
                string Domain()=>JsonSerializer.Serialize(new{g.State.Party,g.State.StoredParty,g.State.Hand,g.State.Inventory,g.State.AttackRandom,g.State.DefenseRandom,g.State.StoryFlags,g.State.Zeni});
                var domain=Domain();var expected=PcSession.Restore(content,g.Save());var before=g.Save();
                Check(g.NamekStoryConfirmation&&g.NamekStoryWaitAnimating,"The restored page owns a real animated confirmation.");
                host.UpdateNamekStoryWaitInput(false,1.0/120,false);Check(g.Save()==before,"A half video tick does not advance early.");
                host.UpdateNamekStoryWaitInput(false,1.0/120,false);expected.TickNamekStoryWait();
                Check(g.Save()==expected.Save(),"Two half ticks match one exact saved future.");futures++;
                for(var tick=0;tick<130;tick++)
                {
                    var copy=PcSession.Restore(content,g.Save());copy.TickNamekStoryWait();host.UpdateNamekStoryWaitInput(false,1.0/60,false);
                    Check(g.Save()==copy.Save()&&Domain()==domain,"Waiting preserves the page,party,stock,cards and random seeds.");futures++;
                    if(tick%31==0){var saved=g.Save();Check(PcEarlyStoryRenderer.Render(g).SequenceEqual(PcEarlyStoryRenderer.Render(PcSession.Restore(content,saved)))&&g.Save()==saved,"Saved waiting picture is exact and drawing is pure.");}
                }
                bool Button(KeyboardKey key,PcControllerButton pad)
                {
                    if(!controller)return PcKeyboardBindings.Defaults().Pressed(key,k=>k==key);
                    host.controllerInput.Sample(true,PcControllerButton.None,0,0,1f/60,true);host.controllerInput.Sample(true,pad,0,0,1f/60,true);return host.ControllerPressed(key);
                }
                var acceptsCancel=g.NamekStoryCancelCanConfirm;var savedGate=g.Save();var resumed=PcSession.Restore(content,savedGate);resumed.ContinueNamekStoryPage();
                host.UpdateNamekStoryWaitInput(false,0,false,Button(KeyboardKey.G,PcControllerButton.East));
                Check(g.Save()==(acceptsCancel?resumed.Save():savedGate),"G/east follows the original phase3 B acknowledgement and phase2 A-only gate.");
                g=host.session=PcSession.Restore(content,savedGate);host.UpdateNamekStoryWaitInput(Button(KeyboardKey.H,PcControllerButton.South),0,false);
                Check(g.Save()==resumed.Save()&&Domain()==domain,"H/south acknowledges exactly once without spending resources.");futures++;
                Check(!host.opened&&!host.soundDevice,"No window or audio device was opened.");gates++;
            }
        }
        using(var host=new PcGameHost(content,""))
        {
            host.session=PcSession.LoadSave(content,File.ReadAllText(Path.Combine(directory,"native-first-movie-pause.pcsave.json")));var g=host.session;
            var start=g.GuardCinematicAudio!;Check(start.TransformationFrame is null&&start.Confirmations==0,"The blast phrase does not start before the first acknowledgement.");audio++;
            g.ContinueNamekStoryPage();Check(g.GuardCinematicAudio is{TransformationFrame:0,Confirmations:1,LastConfirmationAge:0},"The first actual confirmation starts the retained transformation phrase.");audio++;
            for(var i=0;i<31;i++)g.TickStory();Check(g.GuardCinematicAudio is{TransformationFrame:31,Confirmations:1},"The phrase cursor follows the longer corrected movie timeline.");audio++;
        }
        return new{Passed=true,Checks=checks,SavedFutures=futures,PageControlBranches=gates,AudioSchedulingChecks=audio,Keyboard="H=A,G=B",Controller="South=A,East=B",NoGameWindow=true,NoAudioDevice=true,NoPlayerWrites=true,FullPcmParityClaim=false};
    }
}
