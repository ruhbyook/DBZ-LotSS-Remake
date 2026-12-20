using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeGame;

internal static class PcNamekPiccoloChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var data=content.Data;var source=new OriginalEffectData(rom);var futures=0;var entries=0;var victories=0;
        void Check(bool yes,string why){if(!yes)throw new InvalidOperationException(why);}
        void Step(PcSession g,Action<PcSession> action)
        {var saved=g.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Piccolo canonical save");action(g);action(copy);Check(g.Save()==copy.Save(),"Piccolo saved future");_=PcSession.Restore(content,g.Save());futures++;}
        void Reject(PcSession g,Action<PcSave> change)
        {var s=JsonSerializer.Deserialize<PcSave>(g.Save())!;change(s);try{PcSession.Restore(content,JsonSerializer.Serialize(s));}catch(InvalidDataException){return;}throw new InvalidOperationException("Malformed Piccolo interlude accepted");}
        PcSession Fixture(int level=6,int dead=0)
        {
            var g=PcSession.New(content,skipOpening:true);g.State.Map=61;g.State.RoomDoor=158;g.State.X=128;g.State.Y=142;g.State.Facing=1;g.State.WorldPlayerGroup=0;g.State.KingKaiStage=3;
            g.State.Party=[PcFighter.Create(data,57,0,27)];g.State.StoredParty=[PcFighter.Create(data,9,1,20),PcFighter.Create(data,1,2,level)];
            g.State.StoredParty[1].Hp=0;g.State.StoredParty[1].Ki=1;g.State.StoredParty[1].Unavailable=true;
            foreach(var c in Enumerable.Range(3,4)){var p=PcFighter.Create(data,c==3?3:c==4?5:c==5?6:7,c,12);if((dead&(1<<(c-3)))!=0){p.Hp=0;p.Unavailable=true;}g.State.StoredParty.Add(p);}
            g.State.GokuShipField=new(){NamekOrder=[1,3,4,5,6]};g.State.GokuShipField.GravityWins[0]=5;
            g.State.StoryFlags.UnionWith(["quest:0","quest:8","quest:29","quest:64","quest:128","quest:130","quest:197"]);
            g.State.Story=new(){Stage=PcStoryStage.NamekGravitySetup,Gravity=new(){Phase=PcGravityPhase.PiccoloMapRequest,SceneRequested=true,StartDay=4,Won=true}};
            return PcSession.Restore(content,g.Save());
        }
        void Entry(PcSession g,bool raster=false)
        {
            for(var i=0;i<81;i++)Step(g,x=>x.TickStory());Check(g.State.Story is null&&g.State.PiccoloField is not null&&g.State.Map==1&&g.State.RoomDoor is null&&g.State.X==112&&g.State.Y==128,"81-tick source Piccolo map entry");
            if(raster)File.WriteAllBytes(Path.Combine(output,"piccolo10915-map.rgba"),PcFieldRenderer.Render(g));
        }
        void FaceKai(PcSession g)
        {for(var i=0;i<40;i++)Step(g,x=>x.Move(0,-1));for(var i=0;i<16;i++)Step(g,x=>x.Move(1,0));for(var i=0;i<10;i++)Step(g,x=>x.Move(0,-1));Step(g,x=>x.Move(1,0));Check(g.State.X==117&&g.State.Y==78&&g.State.Facing==3,$"Actual Piccolo route to Kai:{g.State.X}/{g.State.Y}/{g.State.Facing}");}
        void Pages(PcSession g){for(var count=0;g.State.Dialogue is not null;count++){Check(count<12,"Piccolo dialogue completes");Step(g,x=>x.AdvanceDialogue());}}
        void StartTraining(PcSession g)
        {Step(g,x=>x.Talk());Check(g.State.Dialogue?.Script==335,"Actual Kai intro script14F");Pages(g);Check(g.StoryNeedsTicks,"Native health gate permits training");for(var i=0;i<66;i++)Step(g,x=>x.TickStory());Check(g.State.Dialogue is{Script:301}&&g.State.Dialogue.Money==g.PiccoloCardLimit,"Source training card limit introduction");Pages(g);Check(g.InPiccoloTraining&&g.State.Battle is{Encounter:26},"Piccolo type2 training context");}
        void Drain(PcSession g){while(g.State.Battle!.EventCursor<g.State.Battle.Events.Count)Step(g,x=>x.AdvanceEvent());}
        void Jump(PcSession g){if(g.State.Phase!=PcPhase.Battle){File.WriteAllText(PcCapturePaths.State(content,output,"piccolo-jump-unexpected"),g.Save());throw new InvalidOperationException($"Training card expected battle: phase{g.State.Phase},round{g.State.Battle?.Round},HP{g.State.Party[0].Hp}/{g.State.Battle?.Enemies[0].Hp}");}Step(g,x=>x.ChoosePiccoloTrainingCommand(0));var card=Enumerable.Range(0,5).First(i=>!g.State.Battle!.UsedCards.Contains(i));Step(g,x=>x.CommitPiccoloTrainingCard(card));Drain(g);}
        Check(source.ReadWord(0x03EA55+2)==0xEAC4&&source.ReadByte(0x03EAC4)==0x22,"Original map1 initializer");
        var script=Convert.FromHexString("13A20E20134016010B0019DF054F01161B50");for(var i=0;i<script.Length;i++)Check(source.ReadByte(0x06DEF1+i)==script[i],"Original script4C health/training branch");
        foreach(var level in new[]{1,6,13,14,46,47})foreach(var dead in new[]{0,3,15})
        {
            var g=Fixture(level,dead);var goku=JsonSerializer.Serialize(g.State.Party[0]);var allies=JsonSerializer.Serialize(g.State.StoredParty.Where(p=>p.Curve!=2));var p=g.State.StoredParty.Single(p=>p.Curve==2);var record=p.ToRecord(data);record.CurrentHp=record.MaxHp;record.CurrentKi=record.MaxKi;record.SlotFlags=192;
            var expected=PcReferenceCombat.LevelUp(rom,record,2,p.Experience,(13-level)&255);var resources=JsonSerializer.Serialize(new{g.State.Hand,g.State.Inventory,g.State.Zeni,g.State.AttackRandom,g.State.DefenseRandom});
            Entry(g,level==6&&dead==3);var active=g.State.Party.Single();Check((active.Level,active.Hp,active.Ki,active.MaxHp,active.MaxKi,active.Bp,active.Experience)==(expected.Level,expected.Hp,expected.Ki,expected.MaxHp,expected.MaxKi,expected.Bp,expected.Experience),"Exact original stored-Piccolo revive/fill/wrapped grant");
            Check(goku==JsonSerializer.Serialize(g.State.StoredParty.Single(p=>p.Curve==0)),"Earned Goku stored intact");Check(allies==JsonSerializer.Serialize(g.State.StoredParty.Where(p=>p.Curve is not(0 or 2))),"Namek allies retained in order");
            Check(resources==JsonSerializer.Serialize(new{g.State.Hand,g.State.Inventory,g.State.Zeni,g.State.AttackRandom,g.State.DefenseRandom})&&g.GokuTravelDays==5&&g.QuestFlag(197)&&!g.QuestFlag(0)&&!g.QuestFlag(29),"Entry resets low map flags only and preserves resources/day");
            for(var c=3;c<=6;c++)Check(g.QuestFlag(c)==((dead&(1<<(c-3)))!=0),"Afterlife NPC availability follows stored roster");
            Check(g.State.PiccoloField!.Ship.GravityWins[0]==5&&g.State.PiccoloField.TrainingStage==0,"Retained ship history and distinct new training count");entries++;
        }
        var game=Fixture();Entry(game);Step(game,x=>Check(x.ToggleFlight(),"Piccolo field flight enters a valid PC save"));Step(game,x=>Check(x.ToggleFlight(),"Piccolo returns to walking"));FaceKai(game);var namek=JsonSerializer.Serialize(game.State.StoredParty.Where(p=>p.Curve is not(0 or 2)));var savedGoku=JsonSerializer.Serialize(game.State.StoredParty.Single(p=>p.Curve==0));
        for(var stage=0;stage<3;stage++)
        {
            StartTraining(game);Check(game.PiccoloCardLimit==new[]{10,6,3}[stage],"Original three card limits");var xp=game.State.Party[0].Experience;
            game.State.Party[0].Hp=game.State.Party[0].MaxHp=60000;game.State.Party[0].Bp=0xFFFFFF;game.State.Battle!.Enemies[0].Hp=1;
            for(var round=0;round<3&&game.State.Phase==PcPhase.Battle;round++){for(var c=0;c<5;c++)game.State.Hand[c]=new(8,8,5);Jump(game);}
            Check(game.State.Phase==PcPhase.Victory,"Actual assisted Piccolo training card victory");Step(game,x=>PcBattleDropChecks.FinishVictory(x));Check(game.State.Party[0].Experience==xp+750&&game.State.PiccoloField!.TrainingStage==stage,"Type2 earns750XP before timed stage return");
            for(var i=0;i<42;i++)Step(game,x=>x.TickStory());Check(game.State.Story is null&&game.State.PiccoloField!.TrainingStage==stage+1&&game.QuestFlag(0)==(stage==2),"Third-success source flag and field return");victories++;
        }
        game.State.Party[0].Hp=game.State.Party[0].MaxHp;Step(game,x=>x.Talk());Check(game.State.Dialogue?.Script==336,"Original Nappa/Raditz offer");Pages(game);Check(game.State.Battle is{Encounter:82}&&game.State.Battle.Enemies.Select(p=>p.Id).SequenceEqual([14,2])&&game.QuestFlag(2),"Actual story opponents and offered flag");
        var storyXp=game.State.Party[0].Experience;game.State.Party[0].Hp=game.State.Party[0].MaxHp=60000;game.State.Party[0].Bp=0xFFFFFF;foreach(var e in game.State.Battle!.Enemies)e.Hp=1;
        for(var round=0;round<12&&game.State.Phase==PcPhase.Battle;round++){game.State.Hand[0]=new(8,8,5);var target=game.State.Battle!.Enemies.FindIndex(p=>p.Hp>0);Step(game,x=>x.CommitRound([new(0,0,0,target)]));Drain(game);}
        Check(game.State.Phase==PcPhase.Victory,"Actual assisted Nappa/Raditz victory");Step(game,x=>PcBattleDropChecks.FinishVictory(x));Check(game.State.Party[0].Experience==storyXp+1100&&!game.QuestFlag(1),"Source1100XP before post-story return flag");for(var i=0;i<39;i++)Step(game,x=>x.TickStory());Check(game.QuestFlag(1)&&game.State.Story is null,"Post-story win flag only after return");
        var actor=game.State.Party[0];var expectedFarewell=PcReferenceCombat.LevelUp(rom,actor.ToRecord(data),2,actor.Experience,20);Step(game,x=>x.Talk());Check(game.State.Dialogue?.Script==338,"Original farewell dialogue");Pages(game);
        Check(game.State.Story!.Piccolo!.Phase==PcNamekPiccoloPhase.PartyPreparationRequest&&(actor.Level,actor.Hp,actor.Ki,actor.MaxHp,actor.MaxKi,actor.Bp,actor.Experience)==(expectedFarewell.Level,expectedFarewell.Hp,expectedFarewell.Ki,expectedFarewell.MaxHp,expectedFarewell.MaxKi,expectedFarewell.Bp,expectedFarewell.Experience),"Original20 parameter grant and explicit native67 request");
        Check(savedGoku==JsonSerializer.Serialize(game.State.StoredParty.Single(p=>p.Curve==0))&&namek==JsonSerializer.Serialize(game.State.StoredParty.Where(p=>p.Curve is not(0 or 2)))&&game.GokuTravelDays==5,"Stored Goku/Namek progress/day survive whole interlude");Check(!game.Move(0,1),"Unfinished party preparation is not skipped");
        var stop=Fixture();Entry(stop);FaceKai(stop);StartTraining(stop);var oldXp=stop.State.Party[0].Experience;Step(stop,x=>x.ChoosePiccoloTrainingCommand(2));Step(stop,x=>x.BackFromPiccoloTrainingMenu());Step(stop,x=>x.ChoosePiccoloTrainingCommand(1));Step(stop,x=>x.ConfirmPiccoloTrainingStop(false));Step(stop,x=>x.ChoosePiccoloTrainingCommand(1));Step(stop,x=>x.ConfirmPiccoloTrainingStop(true));for(var i=0;i<42;i++)Step(stop,x=>x.TickStory());Check(stop.State.Party[0].Experience==oldXp&&stop.State.PiccoloField!.TrainingStage==0,"Manual stop gives no reward/stage");
        var timeout=Fixture();Entry(timeout);FaceKai(timeout);StartTraining(timeout);oldXp=timeout.State.Party[0].Experience;timeout.State.Party[0].Hp=timeout.State.Party[0].MaxHp=60000;timeout.State.Party[0].Bp=1;timeout.State.Battle!.Enemies[0].Hp=timeout.State.Battle.Enemies[0].MaxHp=60000;timeout.State.Battle.Enemies[0].Bp=1;
        // Isolate the ten-card timeout from low-BP damage overflow/follow-ups.
        // Both sides retain source status turns; combat victory is tested above.
        timeout.State.TestAssisted=true;timeout.State.Party[0].Status=255;timeout.State.Battle.Enemies[0].Status=255;
        for(var i=0;i<10;i++)Jump(timeout);Check(timeout.State.Phase==PcPhase.TrainingTimeout,"Piccolo card limit ends session");Step(timeout,x=>x.CompletePiccoloTraining());for(var i=0;i<42;i++)Step(timeout,x=>x.TickStory());Check(timeout.State.Party[0].Experience==oldXp+32&&timeout.State.PiccoloField!.TrainingStage==0,"Timeout partial32XP without stage gain");
        var lost=Fixture();Entry(lost);FaceKai(lost);StartTraining(lost);lost.State.Party[0].Hp=1;lost.State.Party[0].Bp=1;lost.State.Battle!.Enemies[0].Bp=0xFFFFFF;for(var i=0;i<3&&lost.State.Phase==PcPhase.Battle;i++)Jump(lost);Check(lost.State.Phase==PcPhase.Defeat,"Actual Piccolo training defeat");Step(lost,x=>x.CompletePiccoloTraining());Check(lost.State.Party[0].Hp==6,"Piccolo loss six-HP recovery");for(var i=0;i<42;i++)Step(lost,x=>x.TickStory());Check(lost.State.PiccoloField!.TrainingStage==0,"Loss cannot earn a training success");
        var refusal=Fixture();Entry(refusal);FaceKai(refusal);refusal.State.Party[0].Hp=((refusal.State.Party[0].MaxHp/10)&255)*3;Step(refusal,x=>x.Talk());Pages(refusal);Check(refusal.State.Story is null&&refusal.State.Battle is null&&!refusal.QuestFlag(8),"Strict source health gate refuses at equality");
        var healXp=lost.State.Party[0].Experience;lost.State.Party[0].Ki=1;
        for(var i=0;i<20;i++)Step(lost,x=>x.Move(0,1));for(var i=0;i<75;i++)Step(lost,x=>x.Move(1,0));
        for(var i=0;i<20&&lost.State.RoomDoor is null;i++)Step(lost,x=>x.Move(0,-1));Check(lost.State.RoomDoor==22&&lost.State.Map==48,"Actual walking enters King Kai house");
        for(var i=0;i<100;i++)Step(lost,x=>x.Move(0,-1));Step(lost,x=>x.Talk());Check(lost.State.Dialogue?.Script==40,"Actual house recovery message");
        for(var count=0;lost.State.Dialogue is not null;count++){Check(count<200,"Recovery service finishes");if(lost.State.Dialogue.WaitTicks>0)Step(lost,x=>x.TickDialogue());else Step(lost,x=>x.AdvanceDialogue());}
        Check(lost.State.Party[0].Hp==lost.State.Party[0].MaxHp&&lost.State.Party[0].Ki==lost.State.Party[0].MaxKi&&lost.State.Party[0].Experience==healXp&&lost.State.PiccoloField!.TrainingStage==0,"House recovery supports training retry without XP/stage gain");
        for(var i=0;i<120&&lost.State.RoomDoor is not null;i++)Step(lost,x=>x.Move(0,1));Check(lost.State.Map==1&&lost.State.PiccoloField is not null&&lost.State.RoomDoor is null,"House exit preserves Piccolo interlude");
        lost.State.PendingFieldScript=4;Step(lost,x=>Check(!x.ContinuePendingStory(),"Unimplemented afterlife NPC does not invoke Earth script4"));Check(lost.State.Story is null&&lost.State.PendingFieldScript==4,"Other NPC request stays saveable and explicit");
        Reject(game,s=>s.Story!.Piccolo!.Timer=1);Reject(game,s=>s.PiccoloField!.TrainingStage=4);Reject(game,s=>s.Story!.Gravity=new());Reject(game,s=>s.Map=7);Reject(game,s=>s.StoryFlags.Remove("quest:1"));Reject(game,s=>s.StoryFlags.Remove("quest:0"));Reject(game,s=>s.Story!.Piccolo!.Won=true);
        return [$"Independent Piccolo interlude:{entries} source entry/grant/roster cases,{victories} actual assisted training victories,Nappa/Raditz1100XP victory and{futures} canonical saved futures pass. Actual Kai walking/Talk,10/6/3 card limits,750XP stages,stop,timeout32XP,loss6HP,walking house recovery/retry,health gate,post-story return and native38 grant pass.",
            "Native67 party preparation/scene07/Namek return,full source choreography/input/RNG/audio,other menu/field branches and full campaign acceptance remain unfinished. These altered-stat/result fixtures are component evidence;no ROM/core runs in the player."];
    }
}
