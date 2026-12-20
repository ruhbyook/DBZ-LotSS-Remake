using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Power;
using DbzLotss.RemakeCore.Random;

internal static class PcGravityTrainingChecks
{
    internal static string[] Run(PcContent content,byte[] rom)
    {
        var data=content.Data;var source=new OriginalEffectData(rom);var futures=0;var rewards=0;var attacks=0;var victories=0;
        void Check(bool yes,string why){if(!yes)throw new InvalidOperationException(why);}
        void Step(PcSession g,Action<PcSession> action)
        {var saved=g.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Gravity canonical save");action(g);action(copy);Check(g.Save()==copy.Save(),"Gravity saved future");_=PcSession.Restore(content,g.Save());futures++;}
        void Reject(PcSession g,Action<PcSave> change)
        {var s=JsonSerializer.Deserialize<PcSave>(g.Save())!;change(s);try{PcSession.Restore(content,JsonSerializer.Serialize(s));}catch(InvalidDataException){return;}throw new InvalidOperationException("Malformed gravity training accepted");}
        PcSession Fixture(int level=17,int setting=0,int day=0,bool second=false)
        {
            var g=PcSession.New(content,skipOpening:true);g.State.Map=61;g.State.RoomDoor=158;g.State.WorldPlayerGroup=0;g.State.X=128;g.State.Y=139;g.State.Facing=1;
            g.State.Party=[PcFighter.Create(data,57,0,level)];g.State.StoredParty=[PcFighter.Create(data,9,1,20)];g.State.GokuShipField=new(){NamekOrder=[1]};
            for(var bit=0;bit<8;bit++)if((day&(1<<bit))!=0)g.State.StoryFlags.Add($"quest:{128+bit}");if(second)g.State.StoryFlags.Add("quest:1");
            g.State.Story=new(){Stage=PcStoryStage.NamekGravitySetup,Gravity=new(){Setting=setting,Phase=PcGravityPhase.Entry,SceneRequested=true,StartDay=day}};
            return PcSession.Restore(content,g.Save());
        }
        void Enter(PcSession g)
        {for(var i=0;i<66;i++)Step(g,x=>x.TickStory());Check(g.InGravityTraining&&g.State.Phase==PcPhase.Battle&&g.State.Battle!.Encounter==g.GravityEncounter,"66-tick gravity entry reaches selected battle");}
        void Drain(PcSession g){while(g.State.Battle!.EventCursor<g.State.Battle.Events.Count)Step(g,x=>x.AdvanceEvent());}
        void Jump(PcSession g)
        {Step(g,x=>x.ChooseGravityCommand(0));var card=Enumerable.Range(0,5).First(i=>!g.State.Battle!.UsedCards.Contains(i));Step(g,x=>x.CommitGravityCard(card));Drain(g);}
        void Return(PcSession g,int ticks=44){for(var i=0;i<ticks;i++)Step(g,x=>x.TickStory());}
        Check(source.ReadByte(0x058E42)==0x20&&source.ReadWord(0x058E43)==0xC93A&&source.ReadByte(0x058E45)==0x20&&source.ReadWord(0x058E46)==0xC93A,"Original two-threshold gravity reward calls");
        for(var level=1;level<=47;level++)
        {
            var g=Fixture(level,level%10);Enter(g);var p=g.State.Party[0];p.Hp=5;p.Ki=1;
            var expected=PcReferenceCombat.GravityReward(rom,p.ToRecord(data));
            g.State.Battle!.Enemies[0].Hp=0;g.State.Phase=PcPhase.Victory;Step(g,x=>PcBattleDropChecks.FinishVictory(x));
            Check((p.Level,p.Hp,p.Ki,p.MaxHp,p.MaxKi,p.Bp,p.Experience)==(expected.Level,expected.Hp,expected.Ki,expected.MaxHp,expected.MaxKi,expected.Bp,expected.Experience),$"Source gravity reward at level{level}");
            Check(g.State.Story!.Gravity is{Phase:PcGravityPhase.Return,Won:true}&&g.GokuTravelDays==0,"Reward retains timed return without early day advance");
            for(var i=0;i<38;i++)Step(g,x=>x.TickStory());Check(g.GokuTravelDays==0,"No early source day increment");Step(g,x=>x.TickStory());Check(g.GokuTravelDays==1&&g.State.GokuShipField!.GravityWins[level%10]==1,"Source native51 increments day and chosen counter once");
            for(var i=39;i<44;i++)Step(g,x=>x.TickStory());Check(g.State.Story is null&&g.State.X==128&&g.State.Y==142,"Source normal training field return");rewards++;
        }
        var stopped=Fixture();Enter(stopped);var original=JsonSerializer.Serialize(stopped.State.Party);var xp=stopped.State.Party[0].Experience;
        Step(stopped,x=>x.ChooseGravityCommand(2));Step(stopped,x=>x.BackFromGravityMenu());Step(stopped,x=>x.ChooseGravityCommand(0));Step(stopped,x=>x.BackFromGravityMenu());
        Step(stopped,x=>x.ChooseGravityCommand(1));Step(stopped,x=>x.ConfirmGravityStop(false));Step(stopped,x=>x.ChooseGravityCommand(1));Step(stopped,x=>x.ConfirmGravityStop(true));Return(stopped);
        Check(stopped.State.Story is null&&stopped.State.Party[0].Experience==xp&&stopped.GokuTravelDays==0&&stopped.State.GokuShipField!.GravityWins.All(v=>v==0),"Manual stop gives no XP/day/win");
        var refill=Fixture();Enter(refill);refill.State.Party[0].Hp=refill.State.Party[0].MaxHp=60000;refill.State.Party[0].Bp=1;refill.State.Battle!.Enemies[0].Hp=refill.State.Battle.Enemies[0].MaxHp=60000;refill.State.Battle.Enemies[0].Bp=1;
        // Isolate card refill/no-timeout from the separate physical damage checks.
        refill.State.TestAssisted=true;refill.State.Party[0].Status=255;refill.State.Battle.Enemies[0].Status=255;
        for(var round=0;round<7;round++){Jump(refill);Check(refill.State.Phase==PcPhase.Battle,"Training has no King Kai timeout");}
        Check(refill.State.Battle!.UsedCards.Count==2,"Five consumed card slots refill for another cycle");
        var lost=Fixture();Enter(lost);lost.State.Party[0].Hp=1;lost.State.Party[0].Bp=1;lost.State.Battle!.Enemies[0].Bp=0xFFFFFF;
        for(var i=0;i<8&&lost.State.Phase==PcPhase.Battle;i++)Jump(lost);Check(lost.State.Phase==PcPhase.Defeat,"Actual gravity damage can defeat Goku");xp=lost.State.Party[0].Experience;Step(lost,x=>x.CompleteGravityAttempt());Return(lost);
        Check(lost.State.Party[0].Hp==6&&lost.State.Party[0].Experience==xp&&lost.GokuTravelDays==0,"Source six-HP loss recovery with no XP/day advance");
        foreach(var setting in Enumerable.Range(0,10))
        {
            var g=Fixture(17,setting);Enter(g);var stored=JsonSerializer.Serialize(g.State.StoredParty);g.State.Party[0].Bp=0xFFFFFF;g.State.Party[0].Hp=g.State.Party[0].MaxHp=60000;
            g.State.Battle!.Enemies[0].Hp=1;for(var round=0;g.State.Phase==PcPhase.Battle&&round<20;round++){for(var c=0;c<5;c++)g.State.Hand[c]=new(8,8,0);Jump(g);}
            Check(g.State.Phase==PcPhase.Victory,"Actual gravity card battle reaches victory");Step(g,x=>x.CompleteGravityAttempt());Return(g);Check(g.State.Story is null&&g.GokuTravelDays==1&&stored==JsonSerializer.Serialize(g.State.StoredParty.Where(p=>p.Curve!=0)),"Selected machine victory preserves stored Namek party");victories++;
        }
        foreach(var (day,second,phase) in new[]{(4,false,PcGravityPhase.PiccoloMapRequest),(9,true,PcGravityPhase.NamekReturnRequest)})
        {
            var g=Fixture(day:day,second:second);Enter(g);g.State.Battle!.Enemies[0].Hp=0;g.State.Phase=PcPhase.Victory;Step(g,x=>x.CompleteGravityAttempt());Return(g,50);
            Check(g.State.Story!.Gravity!.Phase==phase&&g.GokuTravelDays==day+1&&g.QuestFlag(0)&&g.StoryNeedsTicks&&!g.Move(0,1),"Real travel milestone retains next story request instead of skipping it");
            Reject(g,s=>s.Story!.Gravity!.Phase=PcGravityPhase.Training);
        }
        var sawHit=false;var sawMiss=false;
        foreach(var setting in Enumerable.Range(0,10))for(ushort seed=1;seed<=16;seed++)
        {
            var g=Fixture(setting:setting);Enter(g);g.State.Party[0].Hp=g.State.Party[0].MaxHp=60000;g.State.Party[0].Bp=100;g.State.Hand[0]=new(1,1,5);
            var e=g.State.Battle!.Enemies[0];e.Hp=e.MaxHp=60000;e.Bp=seed%2==0?1:90000;e.Attack=8;e.Defense=8;e.Style=6;g.State.AttackRandom=unchecked((ushort)(seed*4991+1357));
            var actor=e.ToRecord(data);var target=g.State.Party[0].ToRecord(data);target.CardAttack=1;target.CardDefense=1;target.Mode=5;target.Control=128;
            var action=data.ResolveEnemyAction(e.Id,0,8,6);actor.ActionId=action.ActionId;actor.ActionMetadata=action.Metadata;actor.ActionScale=action.Scale;
            var random=new OriginalRandomState(g.State.AttackRandom,g.State.DefenseRandom);Check(OriginalTurnPriority.Select([target],[actor],random).Actor is{Side:BattleSide.Opponent},"Gravity opponent acts first in source fixture");
            var attributes=Enumerable.Range(0,128).Select(i=>CardBattlePower.GetOriginalCardAttribute((byte)i)).ToArray();
            // Original03:8F62 marks non-Ki favorite cards before target setup.
            // Selection05:844E skips AutoTarget for that mark, even with one foe.
            if((actor.SlotFlags&16)==0 && !(actor.Mode!=5&&actor.Mode==actor.FavoriteCardStyle))
                OriginalAutomaticTarget.Select(data.Combat.TargetPolicies[e.Id],BattleSide.Opponent,actor,[target],data.Combat.TargetWeights,attributes,random);
            var latch=random.AdvanceAttack();var expected=PcReferenceCombat.Calculate(rom,actor,target,91+setting,0,latch,0,1,true);
            Step(g,x=>x.ChooseGravityCommand(0));Check(g.AvailableSkills(0,0).SequenceEqual([0]),"Even Ki-style cards only permit physical Jump");Step(g,x=>x.CommitGravityCard(0));var first=g.State.Battle.Events[0];var damage=expected.Hits==0||expected.Rank<2?0:Math.Min(60000,expected.Damage);
            Check(first.EnemyActor&&first.Action==0&&first.Damage==damage&&first.Missed==(expected.Hits==0),$"Exact pure-source gravity first physical damage setting{setting}/seed{seed}: actual={first} expected={expected},amount={damage},latch={latch},action={action}");Check(g.State.Party[0].Ki==data.Curves.Single(c=>c.Id==0).Levels.Single(l=>l.Level==17).Ki,"Jump spends no Ki");sawHit|=damage>0;sawMiss|=expected.Hits==0;attacks++;
        }
        Check(sawHit&&sawMiss,"Source gravity hit/miss coverage");
        var loop=Fixture();Enter(loop);
        for(var cycle=0;cycle<5;cycle++)
        {
            loop.State.Party[0].Bp=0xFFFFFF;loop.State.Party[0].Hp=loop.State.Party[0].MaxHp=60000;loop.State.Battle!.Enemies[0].Hp=1;
            for(var round=0;round<20&&loop.State.Phase==PcPhase.Battle;round++){for(var c=0;c<5;c++)loop.State.Hand[c]=new(8,8,0);Jump(loop);}
            Check(loop.State.Phase==PcPhase.Victory,"Repeated assisted gravity card victory");Step(loop,x=>x.CompleteGravityAttempt());Return(loop,cycle==4?50:44);
            Check(loop.GokuTravelDays==cycle+1,"Actual repeated training days");if(cycle==4)break;
            for(var i=0;i<4;i++)Step(loop,x=>x.Move(0,-1));Check(loop.State.PendingFieldScript==69,"Ordinary Up walking retriggers machine after returned training");
            Step(loop,x=>x.ContinuePendingStory());for(var i=0;i<3;i++)Step(loop,x=>x.AdvanceDialogue());for(var i=0;i<97;i++)Step(loop,x=>x.TickDialogue());Step(loop,x=>x.AdvanceDialogue());Step(loop,x=>x.ConfirmGravity());Enter(loop);
        }
        Check(loop.State.Story!.Gravity!.Phase==PcGravityPhase.PiccoloMapRequest&&loop.State.GokuShipField!.GravityWins[0]==5,"Five real assisted card victories retain actual Piccolo request");
        // The last parent now means46;this deliberately malformed historical fixture must identify actual21.
        const string legacyGravityContent="FF8A5731FC477959613A92191935A4D99641E3A9988F81184FEA4E01176E3451";Check(data.PreviousContentIdentities.Contains(legacyGravityContent),"Actual format21 identity retained");
        var old=Fixture(day:4);var node=System.Text.Json.Nodes.JsonNode.Parse(old.Save())!;node["Content"]=legacyGravityContent;
        var oldGravity=node["Story"]!["Gravity"]!.AsObject();foreach(var key in new[]{"Phase","Timer","StartDay","Won","Menu"})oldGravity.Remove(key);node["GokuShipField"]!.AsObject().Remove("GravityWins");
        var migrated=PcSession.Restore(content,node.ToJsonString());Check(migrated.State.Story!.Gravity is{Phase:PcGravityPhase.Entry,StartDay:4}&&migrated.State.GokuShipField!.GravityWins.Length==10,"Format21 selected-scene save resumes owned gravity entry with actual day");Enter(migrated);
        var malformed=Fixture();Enter(malformed);Reject(malformed,s=>s.Battle!.Encounter=90);Reject(malformed,s=>s.Story!.Gravity!.Timer=1);Reject(malformed,s=>s.Story!.Gravity!.Won=true);Reject(malformed,s=>s.GokuShipField!.GravityWins=[]);
        return [$"Independent gravity training:{rewards} exact source reward levels,{attacks} source physical first attacks,{victories} actual assisted machine victories and{futures} canonical saved futures pass. Entry,Jump/Stop/Menu,used-card refill,no timeout,loss6HP,chosen win/day counters,normal ship return,five assisted walking/retraining cycles,format21 migration and fifth/tenth-day story requests pass.",
            "Fixtures alter stats/results and are component evidence. Piccolo/Namek return owners,full source presentation/input/RNG/audio,later campaign and full-game acceptance remain unfinished;no ROM/core executes in player."];
    }
}
