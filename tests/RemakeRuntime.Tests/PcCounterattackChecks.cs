using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeCore.Random;

internal static class PcCounterattackChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var data=content.Data;var gates=0;var formulas=0;var rounds=0;var futures=0;var witnesses=0;
        void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
        void Step(PcSession g,Action<PcSession> command){var saved=g.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Counter canonical save");command(g);command(copy);Check(g.Save()==copy.Save(),"Counter exact saved future");_=PcSession.Restore(content,g.Save());futures++;}
        BattleRecord Record(int id=10)=>new(){CardId=(byte)id,SlotFlags=192,CurrentHp=5000,MaxHp=60000,CurrentKi=1000,MaxKi=1000,BaseBattlePower=1000,Level=20,CardAttack=8,CardDefense=1,Mode=5,FavoriteCardStyle=3,Defense=30,DefenseScale=30,ActionId=0,ActionMetadata=16,ActionScale=10,Control=128};
        void Gate(BattleRecord actor,BattleRecord defender,BattleResultState result,byte effect,byte latch,byte mode,byte flow,byte staged)
        {Check(PcCounterattacks.Permitted(actor,defender,result,effect,latch,mode,flow,staged)==PcCounterReference.Gate(rom,actor,defender,result,effect,latch,mode,flow,staged),"Original counter gate readiness,weak hit,queued action,status,form,power,latch andflow rules");gates++;}
        foreach(var id in data.Actors.Select(a=>a.Id))foreach(var other in new[]{10,17,83})foreach(var enemy in new[]{false,true})
        {
            var a=Record(id);var d=Record(other);var expected=PcCounterReference.PhysicalEffect(rom,a,d,enemy);var actual=PcCounterattacks.PhysicalGateEffect(a,d,enemy);
            Check(expected<32?actual<32:actual==expected,"Original physical effect family preserves83 andspecial-form counter exclusions");gates++;
        }
        foreach(var id in data.Actors.Select(a=>a.Id))foreach(var power in new[]{999L,1000L,1001L})foreach(byte latch in new byte[]{0,1,2,3})foreach(byte mode in new byte[]{0,1})
        {var a=Record();var d=Record(id);a.BaseBattlePower=power;Gate(a,d,new(0,0,100),31,latch,mode,0,0);}
        foreach(byte status in new byte[]{0,127,128,255})foreach(byte action in new byte[]{0,1})foreach(byte effect in new byte[]{18,31,32})foreach(var hit in new[]{0,1})foreach(var rank in new[]{0,1,2})foreach(byte mode in new byte[]{0,1,2,3})foreach(byte flow in new byte[]{0,8})foreach(byte staged in new byte[]{0,2})
        {var a=Record();a.ActionId=action;var d=Record();d.StatusCounter=status;Gate(a,d,new(hit,rank,100),effect,0,mode,flow,staged);}
        foreach(byte flags in new byte[]{128,192})foreach(var hp in new[]{0,1})foreach(var enemy in new[]{false,true})
        {var a=Record();var d=Record();(enemy?a:d).SlotFlags=flags;(enemy?a:d).CurrentHp=hp;Gate(a,d,new(0,0,100),31,0,0,0,0);}
        foreach(var id in data.Actors.Where(a=>a.Skills.Any(s=>s.Slot==0)).Select(a=>a.Id))foreach(var enemy in new[]{false,true})foreach(var variant in Enumerable.Range(0,6))
        {
            var a=Record(id);var d=Record(variant>=4?15:9);a.CardAttack=(byte)(variant%2==0?1:8);a.CardDefense=(byte)(variant%2==0?8:1);a.Mode=(byte)(variant==2?7:5);a.ActionId=19;a.ActionMetadata=250;a.ActionScale=250;
            a.BaseBattlePower=variant==2?0xFFFF00:variant==3?100:1000;d.BaseBattlePower=variant==2?0x800000:2000;var modifier=(byte)(variant%2);var rage=(byte)(variant==3?64:0);var encounter=variant>=4?52+variant:variant==3?5:37;var staged=(byte)(variant==3?1:0);var repeat=variant%2+1;
            var before=JsonSerializer.Serialize(a);var expected=PcCounterReference.Damage(rom,a,d,modifier,rage,enemy,encounter,staged,repeat);var actual=PcCounterattacks.Calculate(data,a,d,modifier,rage,enemy,encounter,staged,repeat);
            Check((actual.HitCount,actual.Rank,actual.Damage24)==(expected.HitCount,expected.Rank,expected.Damage24),$"Original defense-card counter formula actor{id}/case{variant}/side{enemy}: {actual.Rank}/{actual.Damage24} vs{expected.Rank}/{expected.Damage24}");Check(JsonSerializer.Serialize(a)==before,"Counter formula preserves queued action,metadata,scale,cards andKi");formulas++;
        }
        PcSession Fixture(bool playerFirst,int level=20)
        {
            var g=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;g.State.Party=[PcFighter.Create(data,10,3,level)];var p=g.State.Party[0];p.Hp=p.MaxHp=60000;p.Ki=p.MaxKi=1000;p.Bp=playerFirst?100:5000;
            g.BeginBattle(74);var e=PcFighter.Create(data,24);e.FormationSlot=0;e.Hp=e.MaxHp=60000;e.Ki=e.MaxKi=1000;e.Bp=playerFirst?5000:100;e.Attack=(byte)(playerFirst?1:8);e.Defense=(byte)(playerFirst?8:1);e.Style=(byte)(playerFirst?5:0);g.State.Battle!.Enemies=[e];g.State.EnemyCardIdentities[0]=24;
            g.State.Hand[0]=new((byte)(playerFirst?8:1),8,(byte)(playerFirst?0:5));return g;
        }
        foreach(var kind in new[]{0,1,2,3})
        {
            var found=false;
            for(var seed=0;seed<512&&!found;seed++)
            {
                var g=Fixture(kind!=1,kind>=2?45:20);if(kind>=2){g.State.Party[0].Bp=10;g.State.Battle!.Enemies[0].Bp=50000;g.State.Hand[0]=new(8,8,5);if(kind==3)g.State.Party[0].Hp=1;}
                g.State.AttackRandom=(ushort)seed;var skill=kind==1?4:kind>=2?1:0;var initialKi=g.State.Party[0].Ki;var expectedCost=g.SkillCost(0,0,skill);var before=g.Save();var candidate=PcSession.Restore(content,before);candidate.CommitRound([new(0,0,skill,0)]);
                var events=candidate.State.Battle!.Events;var index=events.FindIndex(e=>e.Kind==PcBattleEventKind.Counterattack&&e.EnemyActor==(kind!=1));if(index<0)continue;
                if(kind>=2&&!events.Take(index).Any(e=>!e.EnemyActor&&e.Kind==PcBattleEventKind.FollowUp))continue;
                if(kind==0&&!events.Skip(index+1).Any(e=>e.EnemyActor&&e.Kind==PcBattleEventKind.Damage&&e.Action!=0))continue;
                if(kind==1&&!events.Skip(index+1).Any(e=>!e.EnemyActor&&e.Action==19))continue;
                Step(g,x=>x.CommitRound([new(0,0,skill,0)]));rounds++;events=g.State.Battle!.Events;var counter=events[index];
                Check(counter.Actor==0&&counter.Target==0&&counter.Action==0&&!counter.Missed,"Actual counter reverses side,keeps physical actor/target andsupplies onehit");
                Check(g.State.Party[0].Ki==initialKi-expectedCost,"Counter leaves original chosen Ki debit once anddoesnot spend defender Ki");
                var source=PcSession.Restore(content,before);var counterActor=(counter.EnemyActor?source.State.Battle!.Enemies[0]:source.State.Party[0]).ToRecord(data);var target=(counter.EnemyActor?source.State.Party[0]:source.State.Battle!.Enemies[0]).ToRecord(data);
                counterActor.CardDefense=counter.EnemyActor?counterActor.CardDefense:source.State.Hand[0].Defense;target.CardDefense=counter.EnemyActor?source.State.Hand[0].Defense:target.CardDefense;
                var weak=events[index-1];var modifier=(byte)(weak.Missed?1:0);if(kind>=2)modifier=(byte)(events[0].Missed?1:0);
                var expected=PcCounterReference.Damage(rom,counterActor,target,modifier,0,counter.EnemyActor,74,0,1);var remaining=(counter.EnemyActor?source.State.Party[0].Hp:source.State.Battle!.Enemies[0].Hp)-events.Take(index).Where(e=>e.EnemyActor==counter.EnemyActor&&e.Target==0).Sum(e=>e.Damage);
                Check(counter.Damage==(expected.Rank<2?0:Math.Min(remaining,expected.Damage24)),"Actual counter event equals unchanged original defense-card damage");
                if(kind==3)
                {
                    Check(counter.Ko&&g.State.Phase==PcPhase.Defeat&&g.State.Battle.Enemies[0].Ki==1000,"Counter KO stops queued enemy action while original Ki remains paid once");
                    var rng=new OriginalRandomState((ushort)seed,source.State.DefenseRandom);rng.AdvanceAttack();rng.GenerateCompactCard(data.HandProfile);
                    Check((g.State.AttackRandom,g.State.DefenseRandom)==(rng.Attack,rng.Defense),"Counter/physical continuation use one original latch;only normal replacement hand card draws follow it");
                }
                File.WriteAllText(PcCapturePaths.State(content,output,$"counter-{kind}"),g.Save());while(g.State.Battle is{} b&&b.EventCursor<b.Events.Count)Step(g,x=>x.AdvanceEvent());found=true;witnesses++;
            }
            Check(found,$"Actual native counter witness{kind}: enemy/player/after-Ki-followup");
        }
        var group=Fixture(true);var first=group.State.Battle!.Enemies[0];group.State.Battle.Enemies=[];
        for(var i=0;i<3;i++){var e=PcFighter.Create(data,24);e.FormationSlot=i;e.Hp=e.MaxHp=60000;e.Ki=0;e.Bp=5000;e.Attack=1;e.Defense=8;e.Style=0;group.State.Battle.Enemies.Add(e);group.State.EnemyCardIdentities[i]=24;}
        group.State.Hand[0]=new(8,8,7);Step(group,x=>x.CommitRound([new(0,0,0,PcSession.AllBattleTargets)]));rounds++;
        Check(group.State.Battle.Events.Any(e=>e.Kind==PcBattleEventKind.GroupAttack)&&!group.State.Battle.Events.Any(e=>e.EnemyActor&&e.Kind==PcBattleEventKind.Counterattack),"Group casts do not open enemy counter windows");File.WriteAllText(PcCapturePaths.State(content,output,"counter-group-suppressed"),group.Save());
        return [$"Independent counterattacks: {gates} unchanged-source eligibility gates,{formulas} original defense-card/physical-side formulas,{rounds} actual native rounds,{witnesses} enemy/player/after-Ki/KO witnesses and{futures} exact saved futures pass. Queued moves andonce-only Ki remain owned bythe original turn;counter damage reverses side without RNG advancement. Altered stats/seeds are assisted components,not earned campaign orpresentation/audio acceptance."];
    }
}
