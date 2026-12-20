using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

internal static class PcEarnedPiccoloRouteChecks
{
    internal static string[] Run(PcContent content,string sourcePath,string output)
    {
        var original=File.ReadAllBytes(sourcePath);var game=PcSession.LoadSave(content,System.Text.Encoding.UTF8.GetString(original));
        var root=PcCapturePaths.Root(content,output);var steps=0;var futures=0;var rounds=0;var wins=0;
        void Check(bool value,string why){if(!value)throw new InvalidOperationException(why);}
        Check(!game.State.TestAssisted&&game.State.PiccoloField is not null&&game.InPiccoloTraining,"Resume actual earned Piccolo training checkpoint");
        void Capture(string label)
        {var save=game.Save();Check(PcSession.Restore(content,save).Save()==save,"Earned route checkpoint is canonical");File.WriteAllText(Path.Combine(root,label+".pcsave.json"),save);}
        void Step(string label,Action<PcSession> input)
        {
            Check(++steps<15000,"Earned Piccolo route input limit");
            try
            {
                if(steps%64==0)
                {var copy=PcSession.Restore(content,game.Save());input(game);input(copy);Check(copy.Save()==game.Save(),"Earned Piccolo input has exact saved future");futures++;}
                else input(game);
                Check(!game.State.TestAssisted,"Actual route never changes stats or flags directly");
            }
            catch{Capture("earned-piccolo-route-failure");throw;}
        }
        void Service()
        {
            for(var count=0;count<10000;count++)
            {
                if(game.State.Dialogue is{} d)
                {
                    Check(d.UnportedEvent is null,"Dialogue has a native event owner: "+d.UnportedEvent);
                    if(d.WaitTicks>0)Step("dialogue-wait",s=>s.TickDialogue());
                    else if(d.Choice is not null)Step("dialogue-choice",s=>s.ChooseDialogue(0));
                    else if(d.PendingGift is not null)Step("gift",s=>s.ReplaceForGift(s.State.Inventory.FindIndex(PcSession.CanDiscard)));
                    else Step("dialogue",s=>s.AdvanceDialogue());
                    continue;
                }
                if(game.State.Battle is{} battle)
                {
                    if(battle.EventCursor<battle.Events.Count||battle.RewardReceipt is not null){Step("battle-event",s=>s.AdvanceEvent());continue;}
                    if(game.CanCompletePiccoloTraining)
                    {var won=game.State.Phase==PcPhase.Victory;Step("training-result",s=>s.CompletePiccoloTraining());if(won)wins++;Capture("earned-piccolo-training-result-"+wins);continue;}
                    if(game.State.Phase==PcPhase.Victory){Step("story-victory",s=>s.CompleteVictory());wins++;Capture("earned-piccolo-story-win");continue;}
                    Check(game.State.Phase!=PcPhase.Defeat,"Actual Piccolo was defeated; retain the stopped checkpoint instead of changing stats");
                    Check(++rounds<70,"Actual Piccolo combat limit");
                    if(game.InPiccoloTraining)
                    {
                        Step("training-jump",s=>s.ChoosePiccoloTrainingCommand(0));
                        var card=Enumerable.Range(0,5).Where(i=>!game.State.Battle!.UsedCards.Contains(i)).OrderByDescending(i=>game.State.Hand[i].Attack).First();
                        Step("training-card",s=>s.CommitPiccoloTrainingCard(card));continue;
                    }
                    var best=Enumerable.Range(0,5).OrderByDescending(i=>game.State.Hand[i].Attack).First();
                    var skill=game.AvailableSkills(0,best).Where(s=>s>0&&new[]{2,5,6,8,9,10,12,14,17,25,29,32,38,43,48,52,63}.Contains(content.Data.ResolveAction(game.State.Party[0].Id,s,game.State.Hand[best].Attack).ActionId)).OrderByDescending(s=>game.SkillCost(0,best,s)).FirstOrDefault();
                    var targets=game.BattleOrderTargets(0,best,skill);var target=targets.Contains(PcSession.AllBattleTargets)?PcSession.AllBattleTargets:targets.OrderByDescending(i=>battle.Enemies[i].Hp).First();
                    Step("story-card",s=>s.CommitRound([new(0,best,skill,target)]));continue;
                }
                if(game.NamekStoryConfirmation){Step("story-confirm",s=>s.ContinueNamekStoryPage());continue;}
                if(game.StoryNeedsTicks){Step("story-tick",s=>s.TickStory());continue;}
                if(game.State.PendingFieldScript is not null){Step("field-request",s=>Check(s.ContinuePendingStory(),"Pending field script has a native owner"));continue;}
                Check(game.State.Story is null,"Unexpected story boundary: "+game.State.Story?.Stage);return;
            }
            throw new InvalidOperationException("Actual Piccolo story service exceeded its input bound.");
        }
        Service();
        for(var attempt=0;attempt<8&&game.State.PiccoloField is not null;attempt++)
        {
            Check(game.State is{Map:1,RoomDoor:null,Story:null},"Actual training returns King Kai field control");
            if(game.State.Party[0].Hp<=game.State.Party[0].MaxHp/3)
            {
                // Reach the existing healer through normal movement, exactly
                // as a player does. Never grant healing in the test driver.
                for(var i=0;i<20;i++)Step("house-south",s=>s.Move(0,1));
                for(var i=0;i<75;i++)Step("house-east",s=>s.Move(1,0));
                for(var i=0;i<30&&game.State.RoomDoor is null;i++)Step("house-door",s=>s.Move(0,-1));
                Check(game.State.RoomDoor==22,"Piccolo enters the real recovery house");
                for(var i=0;i<100;i++)Step("house-walk",s=>s.Move(0,-1));
                Step("house-talk",s=>s.Talk());Service();Check(game.State.Party[0].Hp==game.State.Party[0].MaxHp,"House restores actual Piccolo HP");
                for(var i=0;i<120&&game.State.RoomDoor is not null;i++)Step("house-exit",s=>s.Move(0,1));
                for(var i=0;i<120&&game.State.Y<98;i++)Step("kai-south",s=>s.Move(0,1));
                for(var i=0;i<100&&game.State.X>117;i++)Step("kai-west",s=>s.Move(-1,0));
                for(var i=0;i<100&&game.State.Y>78;i++)Step("kai-north",s=>s.Move(0,-1));
                Step("kai-face",s=>s.Move(1,0));
            }
            Console.WriteLine($"Actual Kai stage {game.State.PiccoloField!.TrainingStage},HP{game.State.Party[0].Hp},level{game.State.Party[0].Level}");
            Step("kai-talk",s=>s.Talk());Service();Capture("earned-piccolo-field-"+attempt);
        }
        Capture("earned-namek-return");
        Check(game.State.PiccoloField is null&&game.State.Map==11&&game.State.NamekField is not null&&game.State.Story is null,"Actual Piccolo training,story battle,cutaway andNamek return release control");
        Check(wins>=3&&game.GokuTravelDays==5,"Three earned training wins plus retained travel days");
        Check(SHA256.HashData(File.ReadAllBytes(sourcePath)).SequenceEqual(SHA256.HashData(original)),"Original earned checkpoint unchanged");
        return [$"Earned Piccolo continuation:{steps} native inputs/{futures} saved futures/{rounds} card rounds/{wins} victories. Three actual training stages,story fight,cutaway andNamek field return pass without stat/flag edits,ROM/core,player writes,window,audio device orhuman Ki sessions. Captures:{root}","Continues actual imported Namek progress;not uninterrupted full native campaign acceptance."];
    }
}
