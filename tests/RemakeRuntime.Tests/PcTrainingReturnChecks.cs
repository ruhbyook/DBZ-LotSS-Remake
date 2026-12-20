using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeDataCompiler;

internal static class PcTrainingReturnChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output,bool requireEarlierCounters=true)
    {
        var futures=0;var guards=0;var rounds=0;var vectors=0;var pages=0;var source=new OriginalEffectData(rom);var data=content.Data;
        void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
        void Step(PcSession g,Action<PcSession> action)
        {var saved=g.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Final training canonical save");action(g);action(copy);Check(g.Save()==copy.Save(),"Final training saved future");_=PcSession.Restore(content,g.Save());futures++;}
        void Reject(PcSession g,Action<PcSave> change)
        {var s=JsonSerializer.Deserialize<PcSave>(g.Save())!;change(s);try{PcSession.Restore(content,JsonSerializer.Serialize(s));}catch(InvalidDataException){guards++;return;}throw new InvalidOperationException("Malformed final training accepted");}
        string Namek(PcSession g)=>JsonSerializer.Serialize(g.State.StoredParty.Where(p=>p.Curve!=0).OrderBy(p=>p.Curve));
        string Items(PcSession g)=>JsonSerializer.Serialize(new{g.State.Inventory,g.State.Zeni});
        int Bonus(byte[] wins){var total=0;for(var i=0;i<10;i++)total=(total+wins[i]*source.ReadWord(0x03CDB1+i*2))&65535;return total;}
        void Compare(PcSession g,PcReferenceCombat.LevelResult expected)
        {var p=g.State.Party.Single();Check((p.Level,p.Hp,p.Ki,p.MaxHp,p.MaxKi,p.Bp,p.Experience)==(expected.Level,expected.Hp,expected.Ki,expected.MaxHp,expected.MaxKi,expected.Bp,expected.Experience),"Native52 wrapped XP and signed-source growth match unchanged pure progression");}
        Check(source.ReadWord(0x03B6A8+0x52*2)==0xCD2E&&source.ReadWord(0x03B6A8+0x37*2)==0xC63A,"Actual native52/native37 dispatch");
        for(var i=0;i<10;i++)Check(PcTrainingReturnState.Weights[i]==source.ReadWord(0x03CDB1+i*2),"All original per-setting weights");
        Check(source.ReadByte(0x01DB65)==0xA9&&source.ReadByte(0x01DB66)==0x60&&source.ReadByte(0x01DB6B)==0xCE,"Actual final narration callback96-to-negative countdown");
        var suffix=Convert.FromHexString("1B522D05550113A001101AA1011AD6011B3701");for(var i=0;i<suffix.Length;i++)Check(source.ReadByte(0x06DE69+i)==suffix[i],"Actual final growth/message341/map16/native37 order");
        foreach(var level in new[]{1,17,26,37,47})foreach(var counts in new[]{new byte[10],new byte[]{5,0,0,0,0,0,0,0,0,0},new byte[]{10,0,0,0,0,0,0,0,0,0},Enumerable.Range(1,10).Select(i=>(byte)i).ToArray(),Enumerable.Repeat((byte)255,10).ToArray()})foreach(var xp in new[]{-1,0x7FFFFF,0x800000,0xFFFFFF})
        {
            var g=PcSession.New(content,skipOpening:true);g.State.Map=61;g.State.RoomDoor=158;g.State.WorldPlayerGroup=0;g.State.X=128;g.State.Y=142;g.State.Party=[PcFighter.Create(data,57,0,level)];
            g.State.Party[0].Hp=5;g.State.Party[0].Ki=1;if(xp>=0)g.State.Party[0].Experience=xp;
            g.State.StoredParty=[PcFighter.Create(data,9,1,20)];g.State.GokuShipField=new(){NamekOrder=[1],GravityWins=counts.ToArray()};g.State.StoryFlags.UnionWith(["quest:0","quest:1","quest:129","quest:131"]);
            g.State.Story=new(){Stage=PcStoryStage.NamekGravitySetup,Gravity=new(){Phase=PcGravityPhase.NamekReturnRequest,SceneRequested=true,Won=true,StartDay=9}};
            g=PcSession.Restore(content,g.Save());var before=g.State.Party[0].Experience;var expected=PcReferenceCombat.LevelUp(rom,g.State.Party[0].ToRecord(data),0,(before+Bonus(counts))&0xFFFFFF);
            Step(g,x=>x.TickStory());Check(g.State.Story!.TrainingReturn!.Bonus==Bonus(counts),"Original16-bit bonus accumulation including wrap");Compare(g,expected);vectors++;
        }
        var game=PcSession.Restore(content,File.ReadAllText(PcCapturePaths.State(content,output,"zarbon-day6-training")));var namek=Namek(game);var items=Items(game);var firstWins=game.State.GokuShipField!.GravityWins.ToArray();
        if(requireEarlierCounters)Check(firstWins[0]==5&&firstWins.Skip(1).All(c=>c==0),"Earlier actual five wins survive Piccolo/Namek/Guru/Zarbon/space chapter switches");
        for(var day=5;day<10;day++)
        {
            Check(game.InGravityTraining&&game.GokuTravelDays==day,"Actual retained day/normal gravity battle");
            for(var guard=0;game.State.Phase==PcPhase.Battle&&guard<200;guard++)
            {
                Step(game,x=>x.ChooseGravityCommand(0));var card=Enumerable.Range(0,5).Where(i=>!game.State.Battle!.UsedCards.Contains(i)).Select(i=>{var trial=PcSession.Restore(content,game.Save());trial.CommitGravityCard(i);var score=(trial.State.Phase==PcPhase.Victory?1000000:trial.State.Phase==PcPhase.Defeat?-1000000:0)+(game.State.Battle!.Enemies[0].Hp-trial.State.Battle!.Enemies[0].Hp)*1000-(game.State.Party[0].Hp-trial.State.Party[0].Hp);return (Card:i,Score:score);}).OrderByDescending(c=>c.Score).First().Card;
                Step(game,x=>x.CommitGravityCard(card));while(game.State.Battle!.EventCursor<game.State.Battle.Events.Count)Step(game,x=>x.AdvanceEvent());rounds++;
            }
            Check(game.State.Phase==PcPhase.Victory,$"Ordinary10x training victory day{day+1},phase{game.State.Phase},Goku{game.State.Party[0].Hp}/{game.State.Party[0].Bp},foe{game.State.Battle!.Enemies[0].Hp}");
            var expected=PcReferenceCombat.GravityReward(rom,game.State.Party[0].ToRecord(data));Step(game,x=>x.CompleteGravityAttempt());Compare(game,expected);
            for(var i=0;i<(day==9?50:44);i++)Step(game,x=>x.TickStory());
            Check(game.GokuTravelDays==day+1&&game.State.GokuShipField!.GravityWins[0]==unchecked((byte)(firstWins[0]+day-4))&&Namek(game)==namek&&Items(game)==items,"Real ordinary victory preserves Namek/resources and advances day/counter once");
            if(day==9)break;
            for(var i=0;i<4;i++)Step(game,x=>x.Move(0,-1));Check(game.State.PendingFieldScript==69,"Ordinary machine reapproach after training");Step(game,x=>x.ContinuePendingStory());
            for(var i=0;i<3;i++)Step(game,x=>x.AdvanceDialogue());for(var i=0;i<97;i++)Step(game,x=>x.TickDialogue());Step(game,x=>x.AdvanceDialogue());Step(game,x=>x.ConfirmGravity());for(var i=0;i<66;i++)Step(game,x=>x.TickStory());
        }
        Check(game.State.Story!.Gravity!.Phase==PcGravityPhase.NamekReturnRequest&&game.StoryNeedsTicks,"Actual final victory continues instead of freezing at request");
        File.WriteAllText(PcCapturePaths.State(content,output,"goku-day10-growth-request"),game.Save());var p=game.State.Party[0];var beforeXp=p.Experience;var finalBonus=Bonus(game.State.GokuShipField!.GravityWins);var finalExpected=PcReferenceCombat.LevelUp(rom,p.ToRecord(data),0,(beforeXp+finalBonus)&0xFFFFFF);
        Step(game,x=>x.TickStory());Compare(game,finalExpected);Check(game.State.Dialogue?.Script==341&&game.State.Story!.TrainingReturn!.Bonus==finalBonus,"Original final growth is applied once before message0155");
        Reject(game,s=>s.Story!.TrainingReturn!.Bonus++);Reject(game,s=>s.Story!.TrainingReturn!.BaseExperience++);Reject(game,s=>s.Story!.TrainingReturn!.DestinationMap=22);Reject(game,s=>s.StoredGravityWins=new byte[10]);Reject(game,s=>s.Dialogue!.Script=293);
        var afterGrowth=game.Save();var identical=PcSession.Restore(content,afterGrowth);Check(identical.Save()==afterGrowth&&identical.State.Party[0].Experience==((beforeXp+finalBonus)&0xFFFFFF),"Reload cannot duplicate final bonus");
        var timed=0;for(var guard=0;game.State.Dialogue is not null;guard++)
        {
            Check(guard<110,"Bounded final narration");if(game.State.Dialogue.WaitTicks>0){Step(game,x=>x.TickDialogue());timed++;}else{pages++;Step(game,x=>x.AdvanceDialogue());}
        }
        Check(timed==97&&pages==3&&game.State.Story!.TrainingReturn!.Phase==PcTrainingReturnPhase.FadeOut,"Three actual final pages and event47's97-tick countdown complete");
        File.WriteAllText(PcCapturePaths.State(content,output,"goku-final-training-fade"),game.Save());
        for(var i=0;i<48;i++)Step(game,x=>x.TickStory());
        Check(game.State.Story!.TrainingReturn is{Phase:PcTrainingReturnPhase.TravelRequest,DestinationMap:16}&&game.StoryNeedsTicks&&!game.Move(0,1)&&Namek(game)==namek&&Items(game)==items,"Source native37 requests scene06/map16 while preserving actual records until destination initialization");
        Reject(game,s=>s.Story!.TrainingReturn!.Timer=1);Reject(game,s=>s.Story!.TrainingReturn!.Phase=PcTrainingReturnPhase.Dialogue);
        File.WriteAllText(PcCapturePaths.State(content,output,"goku-final-training-travel-request"),game.Save());
        return [$"Independent final Goku training:{rounds} ordinary card rounds win actual days6..10 without stat/card/outcome edits;{vectors} wrapped-bonus/signed-growth source vectors,{pages} final pages,97 narration ticks,{guards} malformed-owner guards and{futures} canonical saved futures pass. Earlier counters retained:{firstWins[0]};actual final bonus:{finalBonus}. Native37 reaches explicit scene06/map16 request.","Scene06 destination/Namek roster/caption/Ginyu introduction and following campaign remain unfinished. Controlled ancestral fixtures remain component evidence;no claim of earned uninterrupted campaign,complete choreography/audio/input/RNG/global-clock fidelity or PC parity."];
    }
}
