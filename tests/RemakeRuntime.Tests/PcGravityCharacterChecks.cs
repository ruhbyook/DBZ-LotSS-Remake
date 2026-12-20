using System.Text.Json;
namespace DbzLotss.RemakeRuntime.Tests;

public static class PcGravityCharacterChecks
{
    public static object Run(PcContent content,string fixtures,string output)
    {
        Directory.CreateDirectory(output);var checks=0;var edits=0;var guards=0;var pictures=0;var futures=0;var movies=0;
        void Check(bool ok,string why){if(!ok)throw new InvalidDataException(why);checks++;}
        void Refuse(PcSession g)
        {
            Check(!g.CanOpenCharacterTools,"Active training sequences cannot open Characters.");var before=g.Save();
            try{g.EditCharactersForTesting([new(0,1,0,0)]);}catch(InvalidOperationException){Check(g.Save()==before,"Refused training edit is atomic.");guards++;return;}
            throw new InvalidDataException("Active training accepted a manual character edit.");
        }
        foreach(var setting in Enumerable.Range(1,10))
        {
            var initial=File.ReadAllText(Path.Combine(fixtures,$"gravity-{setting}-TrainingCommands.pcsave.json"));
            foreach(var command in Enumerable.Range(0,4))
            {
                var g=PcSession.Restore(content,initial);Check(g.InGravityTraining,"Retained fixture is real gravity training.");
                if(command>0)g.ChooseGravityCommand(command-1);
                var mode=command switch{0=>PcBattleUiMode.TrainingCommands,1=>PcBattleUiMode.Cards,2=>PcBattleUiMode.TrainingStop,_=>PcBattleUiMode.TrainingMenu};
                var view=new PcBattleUiSelection(mode,0,0,0,0,0,[]);
                var before=g.Save();var info=g.CharacterTestInfo;
                Check(g.CanOpenCharacterTools&&info.Count==1&&info[0].Editable&&g.State.Party[0].Id==57,"Characters is available for Goku in each stable ship-training menu.");
                Check(!g.CanOpenBattleItems,"Character access does not enable training items.");
                Check(g.Save()==before,"Reading Characters does not change the session.");
                var p=g.State.Party[0];var change=new PcCharacterEdit(0,p.MaxHp,p.MaxKi,Math.Max(0,(info[0].NextLevelExperience??p.Experience+1)-1));
                var expected=JsonSerializer.Deserialize<PcSave>(before)!;expected.Party[0].Hp=change.Hp;expected.Party[0].Ki=change.Ki;expected.Party[0].Experience=change.Experience;expected.TestAssisted=true;
                g.EditCharactersForTesting([change]);edits++;
                Check(g.Save()==PcSession.Restore(content,JsonSerializer.Serialize(expected)).Save(),"Only requested HP/Ki/XP and assisted marker change; no BP, level, time, RNG, cards, training progress or stored party changes.");
                var saved=g.Save();var image=PcBattleUiRenderer.Render(g,view);var copy=PcSession.Restore(content,saved);
                Check(PcBattleUiRenderer.Render(copy,view).SequenceEqual(image),"Edited training menu survives save/load with identical pixels.");
                var label=$"gravity-{setting}-menu-{command}";File.WriteAllBytes(Path.Combine(output,label+".rgba"),image);File.WriteAllText(Path.Combine(output,label+".pcsave.json"),saved);pictures++;
                if(command>0){g.BackFromGravityMenu();copy.BackFromGravityMenu();Check(g.Save()==copy.Save(),"Closing the training submenu has the same saved future.");}
                g.ChooseGravityCommand(1);copy.ChooseGravityCommand(1);g.ConfirmGravityStop(true);copy.ConfirmGravityStop(true);Refuse(g);
                for(var tick=0;tick<44;tick++){g.TickStory();copy.TickStory();}
                Check(g.Save()==copy.Save()&&g.State.Battle is null&&g.State.RoomDoor==158,"Character edits retain the exact normal Stop return to the ship.");futures++;
            }
        }
        // A genuine Jump after healing, including its captions and both finite movies.
        var active=PcSession.Restore(content,File.ReadAllText(Path.Combine(fixtures,"gravity-1-TrainingCommands.pcsave.json")));
        var hero=active.State.Party[0];active.EditCharactersForTesting([new(0,hero.MaxHp,hero.MaxKi,hero.Experience)]);
        active.ChooseGravityCommand(0);active.CommitGravityCard(0);Refuse(active);
        while(active.State.Battle!.EventCursor<active.State.Battle.Events.Count)
        {
            var b=active.State.Battle;var index=b.EventCursor;
            if(b.SkillVisuals?.TryGetValue(index,out var visual)!=true||visual.Flags!=16){active.AdvanceEvent();continue;}
            active.BeginBattlePresentation();Refuse(active);PcTrainingHandChecks.FinishCaption(active);Refuse(active);
            var clock=b.Presentation!;var saved=active.Save();var copy=PcSession.Restore(content,saved);active.TickBattlePresentation();copy.TickBattlePresentation();Check(active.Save()==copy.Save(),"A blocked movie edit leaves an exact saved continuation.");futures++;
            for(var frame=1;frame<clock.Frames;frame++)active.TickBattlePresentation();PcTrainingHandChecks.FinishCaption(active);movies++;
            Check(b.EventCursor==index+1,"The healed trainee completes each real Jump movie.");
        }
        Check(movies==2,"Both training movie sides finish after a character edit.");
        if(active.State.Phase==PcPhase.Battle)Check(active.CanOpenCharacterTools,"Characters reopens only after all Jump events finish.");
        else Refuse(active);
        return new{Passed=true,Checks=checks,Settings=10,StableMenus=4,AppliedEdits=edits+1,GuardedSequences=guards,Pictures=pictures,SavedFutures=futures,ActualJumpMovies=movies,TestAssisted=true,EarnedCampaignEvidence=false,NoGameWindow=true,NoAudioDevice=true,PlayerFilesTouched=false};
    }
}
