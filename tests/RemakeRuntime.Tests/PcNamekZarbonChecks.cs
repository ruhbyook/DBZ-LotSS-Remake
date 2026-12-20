using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Power;
using DbzLotss.RemakeCore.Random;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeDataCompiler;
internal static class PcNamekZarbonChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var data=content.Data;var futures=0;var vectors=0;var motion=0;var images=0;var attacks=0;
        void Check(bool v,string why){if(!v)throw new InvalidOperationException(why);}
        void Step(PcSession g,Action<PcSession> action)
        {var save=g.Save();var copy=PcSession.Restore(content,save);Check(copy.Save()==save,"Zarbon canonical save");action(g);action(copy);Check(copy.Save()==g.Save(),"Zarbon exact saved future");_=PcSession.Restore(content,g.Save());futures++;}
        void Reject(PcSession g,Action<PcSave> edit)
        {var s=JsonSerializer.Deserialize<PcSave>(g.Save())!;edit(s);try{PcSession.Restore(content,JsonSerializer.Serialize(s));}catch(InvalidDataException){return;}throw new InvalidOperationException("Malformed Zarbon save accepted");}
        void Until(PcSession g,Func<bool> done,int cap=1000)
        {var i=0;while(!done()){Check(++i<cap,"Zarbon phase did not terminate");if(g.State.Dialogue is not null)Step(g,x=>x.AdvanceDialogue());else Step(g,x=>x.TickStory());}}
        void Walk(PcSession g,int dx,int dy,bool fast=false)=>Step(g,x=>{x.State.EncounterDelay=59;x.Move(dx,dy,fast);});
        void Drain(PcSession g){while(g.State.Battle!.EventCursor<g.State.Battle.Events.Count)Step(g,x=>x.AdvanceEvent());}
        var g=PcSession.Restore(content,File.ReadAllText(PcCapturePaths.State(content,output,"guru-connected-departed")));
        var stored=JsonSerializer.Serialize(g.State.StoredParty);var party=JsonSerializer.Serialize(g.State.Party);var money=g.State.Zeni;
        Check(g.State.Map==11&&g.State.X==896&&g.State.Y==544&&g.QuestFlag(2)&&g.QuestFlag(27),"Connected post-Guru world boundary");
        Step(g,x=>x.ToggleFlight());for(var i=0;i<18;i++)Walk(g,0,-1,true);for(var i=0;i<74;i++)Walk(g,-1,0,true);Step(g,x=>x.ToggleFlight());
        Check(g.State.X==600&&g.State.Y==472&&!g.State.Flying,"Actual reverse flight reaches western passage mouth");
        for(var i=0;i<30&&g.State.Map==11;i++)Walk(g,0,-1);Check(g.State.Map==19,"Ordinary walking re-enters western passage");
        for(var i=0;i<480&&g.State.Map==19;i++)Walk(g,0,-1);Check(g.State.Map==8&&g.State.X==1496&&g.State.Y==896,"Earned Guru157 substitutes physical8 for the old guard map15");
        foreach(var route in new[]{(0,-1,8),(-1,0,88),(0,-1,4),(-1,0,16),(0,-1,4),(-1,0,80),(0,-1,4),(-1,0,8),(0,-1,8),(-1,0,8),(0,-1,8),(-1,0,8),(0,-1,88),(-1,0,8),(0,-1,8),(-1,0,256),(0,1,4),(-1,0,8),(0,1,88),(-1,0,8),(0,1,8),(-1,0,8),(0,1,8),(-1,0,8),(0,1,8),(-1,0,320),(0,1,8),(-1,0,32),(0,-1,4),(-1,0,16),(0,-1,4),(-1,0,80),(0,-1,4),(-1,0,8),(0,-1,8),(-1,0,8),(0,-1,8),(-1,0,8),(0,-1,616),(1,0,36),(0,-1,4),(1,0,48),(0,-1,4),(1,0,8),(0,-1,8),(1,0,8),(0,-1,8),(1,0,8),(0,-1,204),(1,0,12)})for(var i=0;i<route.Item3&&g.State.Map==8;i++)Walk(g,route.Item1,route.Item2);
        Check(g.State.Map==26&&g.State.X==32&&g.State.Y==896,"Actual northern passage uses earned159 substitution to physical26");
        foreach(var route in new[]{(0,-1,12),(1,0,28),(0,-1,4),(1,0,240),(0,-1,4),(1,0,8),(0,-1,24),(1,0,8),(0,-1,8),(1,0,8),(0,-1,8),(1,0,40),(0,-1,8),(1,0,8),(0,-1,304),(1,0,900),(0,1,156),(1,0,4),(0,1,8),(1,0,8),(0,1,8),(1,0,4),(0,1,416),(1,0,4),(0,1,8),(1,0,8),(0,1,8),(1,0,8),(0,1,8),(1,0,96),(0,1,8),(1,0,260),(0,1,372)})for(var i=0;i<route.Item3&&g.State.Map==26;i++)Walk(g,route.Item1,route.Item2);
        Check(g.State.Map==11&&g.State.X==856&&g.State.Y==984&&g.State.Story?.Zarbon?.Phase==PcZarbonPhase.BeforeArrival,"Actual south warp/reconstruction starts source2E without walking-trigger shortcut");
        Check(JsonSerializer.Serialize(g.State.Party)==party&&JsonSerializer.Serialize(g.State.StoredParty)==stored&&g.State.Zeni==money,"Approach keeps earned Guru stats,stored companions and currency");
        var origin=g.Save();File.WriteAllText(PcCapturePaths.State(content,output,"zarbon-arrival-request"),origin);
        Reject(g,s=>s.Story!.Zarbon!.OriginX++);Reject(g,s=>s.Map=9);Reject(g,s=>s.StoryFlags.Remove("quest:2"));Reject(g,s=>s.Story!.Zarbon!.Victories=1);Reject(g,s=>s.Story!.Guru=new());
        var before=g.State.Inventory.ToArray();g.State.Inventory.Insert(0,new(19,data.Items.Single(i=>i.Id==19).Attributes));g.State.Inventory.Add(new(19,data.Items.Single(i=>i.Id==19).Attributes));
        var count=g.State.Inventory.Count(i=>i.Id==19);Until(g,()=>g.State.Story?.Zarbon?.Phase==PcZarbonPhase.ArrivalSetup);Check(g.State.Inventory.Count(i=>i.Id==19)==count&&!g.QuestFlag(31),"Original32-tick lead clears31 before native25 consumes anything");
        var source=new EffectVmMemory(new byte[0x20000]);Step(g,x=>x.TickStory());PcZarbonReference.Arrival(source,unchecked((int)(g.State.Ticks-1)));
        Check(source.ReadWord(0x167A)-source.ReadWord(0x1673)==256,"Native25 parks its shadow one screen to the right");
        Check(g.State.Inventory.Count(i=>i.Id==19)==count-1,"Native25 removes exactly one Vegeta support card");
        while(g.State.Story!.Zarbon!.Phase!=PcZarbonPhase.BeforeDialogue)
        {
            Step(g,x=>x.TickStory());var done=PcZarbonReference.Arrival(source,unchecked((int)(g.State.Ticks-1)));var z=g.State.Story!.Zarbon!;
            Check(z.ActorX==source.ReadWord(0x1673)&&z.ActorY==source.ReadWord(0x1675)&&z.BlinkVisible==(source.ReadByte(0x1678)>=128)&&done==(z.Phase==PcZarbonPhase.BeforeDialogue),"Every native25 motion/wait/blink/landing position matches source projection");motion++;
            if(motion==12)File.WriteAllBytes(Path.Combine(PcCapturePaths.Root(content,output),"zarbon-arrival.rgba"),PcFieldRenderer.Render(g));
        }
        Until(g,()=>g.State.Dialogue?.Script==235);File.WriteAllBytes(Path.Combine(PcCapturePaths.Root(content,output),"zarbon-dialogue.rgba"),PcFieldRenderer.Render(g));
        Check(g.State.Party.All(p=>p.Curve!=7),"Vegeta has not joined before his actual introduction ends");
        Until(g,()=>g.State.Phase==PcPhase.Battle);
        if(data.Transformations!.Tracks.Any(t=>t.From==30)){Check(g.State.Dialogue?.Script==236,"Original locked EC opening precedes first Zarbon planning");Until(g,()=>g.State.Story!.Zarbon!.Phase==PcZarbonPhase.FirstBattle);}
        var v=g.State.Party.Last();var expected=PcGuruReference.Construct(rom,7,25);
        Check((v.Id,v.Level,v.Hp,v.Ki,v.MaxHp,v.MaxKi,v.Bp,v.Experience)==(expected.Id,expected.Level,expected.Hp,expected.Ki,expected.MaxHp,expected.MaxKi,(long)expected.Bp,expected.Xp),"Original curve7/input25 Vegeta joins with exact source stats");
        Check(g.State.Battle is{Encounter:56}&&g.State.Battle.Enemies[0].Hp==232&&g.State.Battle.Enemies[0].Ki==160&&g.State.Story!.Zarbon!.Victories==0,"Actual first-form Zarbon232HP/160Ki encounter56");
        var first=g.Save();File.WriteAllText(PcCapturePaths.State(content,output,"zarbon-first-battle"),first);
        Reject(g,s=>s.Battle!.Encounter=57);Reject(g,s=>s.Story!.Zarbon!.Victories=1);Reject(g,s=>s.Dialogue=new(){Script=235});
        foreach(var identity in new[]{30,31})foreach(var attack in Enumerable.Range(1,8))foreach(var ki in new[]{0,1,3,4,7,8,9,160})foreach(var cursor in Enumerable.Range(0,6))foreach(var mode in new byte[]{0,5})foreach(var latch in new byte[]{0,1})
        {
            var actor=data.CreateActor(identity);actor.CardAttack=(byte)attack;actor.Mode=mode;actor.CurrentKi=ki;actor.ActionCursor=(byte)cursor;
            var actual=PcEnemyActions.Resolve(data,actor,latch);var e=PcReferenceCombat.EnemyAction(rom,identity,(byte)attack,mode,actor.CurrentHp,ki,(byte)cursor,latch);
            Check((actual.ActionId,actual.Metadata,actual.Scale,actor.ActionCursor,actor.Control)==(e.Action,e.Metadata,e.Scale,e.Cursor,e.Control),$"Actual Zarbon resolver identity{identity},attack{attack},Ki{ki},cursor{cursor},mode{mode},latch{latch}");vectors++;
        }
        foreach(var pose in new[]{(52,0,1),(52,1,1),(52,2,1),(52,3,1),(3,2,0),(52,4,0),(52,5,0),(19,4,1)})
        {
            var id=data.Zarbon.Image(pose.Item1,pose.Item2,pose.Item3);var image=content.Image(id);var bytes=content.Pixels(id);var actual=new byte[256*224*4];
            for(var y=0;y<image.Height;y++)for(var x=0;x<image.Width;x++){var from=(y*image.Width+x)*4;if(bytes[from+3]==0)continue;var xx=128-image.OriginX+x;var yy=112-image.OriginY+y;if(xx>=0&&yy>=0&&xx<256&&yy<224)bytes.AsSpan(from,4).CopyTo(actual.AsSpan((yy*256+xx)*4,4));}
            Check(actual.SequenceEqual(PcZarbonReference.ActorPixels(rom,pose.Item1,pose.Item2,pose.Item3)),"Converted Zarbon actor pixels match unchanged pure source layout/OAM writer");images++;
        }
        for(var form=0;form<2;form++)
        {
            Check(g.State.Battle!.Encounter==(form==0?56:57),"Original sequential Zarbon encounters");var rounds=0;
            while(g.State.Phase==PcPhase.Battle)
            {
                Check(++rounds<30,"Assisted Zarbon fight terminates");var living=g.PlanningPlayers;var slots=Enumerable.Range(0,5).Where(i=>!g.State.Battle.UsedCards.Contains(i)).ToArray();
                Step(g,x=>x.CommitRound(living.Take(slots.Length).Select((p,i)=>new PcOrder(p,slots[i],0,0)).ToArray()));Drain(g);
            }
            Check(g.State.Phase==PcPhase.Victory,"Actual assisted Zarbon victory");
            var reward=form==0?3600:4100;var expectedStats=g.State.Party.Where(p=>p.Hp>0&&!p.Unavailable).Select(p=>(p.Curve,Expected:PcReferenceCombat.LevelUp(rom,p.ToRecord(data),p.Curve!.Value,p.Experience+reward))).ToArray();
            Step(g,x=>PcBattleDropChecks.FinishVictory(x));
            foreach(var e in expectedStats){var p=g.State.Party.Single(p=>p.Curve==e.Curve);var a=e.Expected;Check((p.Level,p.Hp,p.Ki,p.MaxHp,p.MaxKi,p.Bp,p.Experience)==(a.Level,a.Hp,a.Ki,a.MaxHp,a.MaxKi,(long)a.Bp,a.Experience),"Source3600/4100 XP and actual post-combat level/recovery values apply once");}
            if(form==0){if(data.Transformations!.Tracks.Any(t=>t.From==30))Until(g,()=>g.State.Story!.Zarbon!.Phase==PcZarbonPhase.SecondBattle);Check(g.State.Phase==PcPhase.Battle&&g.State.Battle!.Enemies[0].Id==31&&g.State.Battle.Enemies[0].Hp==320&&g.State.Story!.Zarbon!.Victories==1,"Earned first victory transforms Zarbon into original320HP second encounter");File.WriteAllText(PcCapturePaths.State(content,output,"zarbon-second-battle"),g.Save());}
        }
        Check(g.State.Dialogue?.Script==237&&g.State.Story!.Zarbon!.Victories==2,"Both actual victories lead to original nine-page cooperation dialogue");
        Until(g,()=>g.State.Story!.Zarbon!.Phase==PcZarbonPhase.FlightRequest);Check(g.StoryNeedsTicks&&g.State.Map==11,"Actual following flight request resumes its independent PC aftermath owner");File.WriteAllText(PcCapturePaths.State(content,output,"zarbon-return-flight-request"),g.Save());
        foreach(var form in new[]{0,1})foreach(var seed in new ushort[]{1,17,64,127})
        {
            var fight=PcSession.Restore(content,File.ReadAllText(PcCapturePaths.State(content,output,form==0?"zarbon-first-battle":"zarbon-second-battle")));
            var hero=fight.State.Party[0];hero.Level=1;hero.Experience=0;hero.Hp=hero.MaxHp=60000;hero.Bp=100;hero.Ki=hero.MaxKi=100;
            foreach(var ally in fight.State.Party.Skip(1)){ally.Hp=0;ally.Unavailable=true;}
            var enemy=fight.State.Battle!.Enemies[0];enemy.Hp=enemy.MaxHp=60000;enemy.Bp=50000;enemy.Ki=enemy.MaxKi=160;enemy.Attack=5;enemy.Defense=8;enemy.Style=5;fight.State.Hand[0]=new(1,8,0);fight.State.AttackRandom=seed;
            enemy.ActionCursor=(byte)Enumerable.Range(0,6).First(c=>{var a=enemy.ToRecord(data);a.ActionCursor=(byte)c;return PcEnemyActions.Resolve(data,a,(byte)seed).ActionId==3;});
            var actor=enemy.ToRecord(data);var target=hero.ToRecord(data);target.CardAttack=1;target.CardDefense=8;target.Mode=0;target.Control=128;
            _=PcEnemyActions.Resolve(data,actor,(byte)seed);var random=new OriginalRandomState(seed,fight.State.DefenseRandom);
            Check(OriginalTurnPriority.Select([target],[actor],random).Actor is{Side:BattleSide.Opponent,Index:0},"Original Zarbon priority selects the first Ki attack");
            var attributes=Enumerable.Range(0,128).Select(i=>CardBattlePower.GetOriginalCardAttribute((byte)i)).ToArray();OriginalAutomaticTarget.Select(data.Combat.TargetPolicies[actor.CardId],BattleSide.Opponent,actor,[target],data.Combat.TargetWeights,attributes,random);
            var latch=random.AdvanceAttack();var attr=CardBattlePower.GetOriginalCardAttribute(target.CardId);var modifier=(byte)(attr>=128?1:(latch&15)<3?1:(latch&15)<9?2:(latch&15)<13?3:4);
            var e=PcReferenceCombat.Calculate(rom,actor,target,form==0?56:57,0,latch,modifier,1,true);var amount=e.Hits==0||e.Rank<2?0:Math.Min(target.CurrentHp,e.Damage);
            Step(fight,x=>x.CommitRound([new(0,0,0,0)]));var hit=fight.State.Battle!.Events[0];
            Check(hit.EnemyActor&&hit.Action==3&&hit.Damage==amount&&hit.Missed==(e.Hits==0),"Both actual Zarbon Energy Waves match pure source first-hit damage/hit result");
            var events=fight.State.Battle.Events.Where(v=>v.EnemyActor&&v.Kind==PcBattleEventKind.Damage).ToArray();Check(fight.State.Battle.Enemies[0].Ki==160-events.Sum(v=>data.Actions.Single(a=>a.Id==v.Action).KiCost),"Zarbon pays real Ki once per selected attack");Drain(fight);attacks++;
        }
        var lethal=false;
        foreach(var seed in new ushort[]{1,17,64,127})
        {
            var death=PcSession.Restore(content,first);var gohan=death.State.Party[0];gohan.Level=1;gohan.Experience=0;gohan.Bp=1;gohan.Hp=1;gohan.Ki=0;
            var vegeta=death.State.Party.Last();vegeta.Bp=1;vegeta.Hp=vegeta.MaxHp=60000;vegeta.Ki=0;
            var foe=death.State.Battle!.Enemies[0];foe.Hp=foe.MaxHp=60000;foe.Bp=0x700000;foe.Attack=8;foe.Defense=8;foe.Style=0;death.State.AttackRandom=seed;death.State.Hand[0]=new(1,8,0);death.State.Hand[1]=new(1,8,0);
            Step(death,x=>x.CommitRound([new(0,0,0,0),new(x.State.Party.Count-1,1,0,0)]));Drain(death);
            if(death.State.Party[0].Hp!=0||death.State.Party.Last().Hp==0)continue;
            Check(death.State.Battle!.Events.Any(e=>e.EnemyActor&&e.Target==0&&e.Ko)&&death.State.Phase==PcPhase.Defeat&&death.State.Story!.Zarbon!.Victories==0&&death.State.Party[0].Experience==0,"Real enemy KO of Gohan ends Zarbon despite living Vegeta,without XP or transformation");
            File.WriteAllText(PcCapturePaths.State(content,output,"zarbon-gohan-ko"),death.Save());lethal=true;break;
        }
        Check(lethal,"A real enemy hit verifies mandatory Gohan survival");
        var lost=PcSession.Restore(content,first);lost.State.Party[0].Hp=0;lost.State.Party[0].Unavailable=true;var other=lost.State.Party.Last();Check(other.Hp>0&&PcZarbonReference.Defeat(rom,data,lost.State),"Source Gohan predicate defeats the party despite living Vegeta");var xp=other.Experience;
        Step(lost,x=>x.CommitRound([new(x.State.Party.Count-1,0,0,0)]));Drain(lost);Check(lost.State.Phase==PcPhase.Defeat&&lost.State.Story!.Zarbon!.Victories==0&&lost.State.Party.Last().Experience==xp,"Actual round uses source defeat precedence and grants no XP/transformation");
        return [$"Independent Zarbon:{vectors} pure-source AI cases,{attacks} actual first-hit Energy Wave comparisons,{motion} source native25 motion frames,{images} exact actor rasters and{futures} canonical saved futures pass. Actual post-Guru flight/passage substitution/return gate,Vegeta-card consumption/introduction/recruitment,both real encounters/source XP/defeat and cooperation dialogue connect to the retained return-flight request.","Assisted predecessor/component inputs do not establish earned uninterrupted campaign acceptance. Original aftermath takeoff/routes/Bulma/relocation/scene08 successor,full battle/transition/audio/input/RNG/clock cadence,other venues/combat/items,later Namek/finale/endings and PC parity remain unfinished."];
    }
}
