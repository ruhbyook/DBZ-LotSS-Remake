using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Actions;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeCore.Battle.Power;
using DbzLotss.RemakeCore.Random;

internal static class PcGroupAttackChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var data=content.Data;var groups=0;var costs=0;var gates=0;var rounds=0;var futures=0;var guards=0;
        void Check(bool value,string why){if(!value)throw new InvalidOperationException(why);}
        void Step(PcSession game,Action<PcSession> command){var saved=game.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Group canonical save");command(game);command(copy);Check(game.Save()==copy.Save(),"Group exact saved future");_=PcSession.Restore(content,game.Save());futures++;}
        void Refuse(PcSession game,Action command){var saved=game.Save();try{command();}catch(ArgumentException){Check(game.Save()==saved,"Invalid group order isatomic");guards++;return;}throw new InvalidOperationException("Invalid all-target order accepted");}
        BattleRecord Actor()=>new(){SlotFlags=192,CardId=10,CurrentHp=1000,MaxHp=1000,CurrentKi=100,MaxKi=100,BaseBattlePower=1000,Control=136,Level=20,CardAttack=5,CardDefense=5,ActionMetadata=16,ActionScale=10};
        foreach(var enemy in new[]{false,true})foreach(var count in new[]{1,2,3,5})foreach(byte flags in new byte[]{192,208})foreach(byte control in new byte[]{0,7,8,128,136,143})foreach(var mask in new[]{0,1,5,15,31})
        {
            var actor=Actor();actor.SlotFlags=flags;actor.Control=control;var targets=Enumerable.Range(0,count).Select(i=>new BattleRecord{SlotFlags=(byte)((mask&(1<<i))!=0?192:128),CardId=9,CurrentHp=1,Control=(byte)(i%2==0?128:127)}).ToArray();
            var expected=PcGroupReference.Setup(rom,actor,targets,enemy);var eligible=PcAttackGroups.Eligible(targets,enemy);
            Check(expected.Count==eligible.Length&&expected.Group==(PcAttackGroups.Marked(actor)&&eligible.Length>1),"Original group marker,ready/control eligibility andsingle-target fallback");groups++;
        }
        foreach(var enemy in new[]{false,true})foreach(var count in new[]{2,3,5})foreach(var action in new[]{0,5,18,20})foreach(var ki in new[]{0,5,100})
        {
            var actor=Actor();actor.ActionId=(byte)action;actor.CurrentKi=ki;var expected=PcGroupReference.CompleteGroup(rom,actor,count,enemy);actor.Control|=112;ActionKiConsumption.Apply(actor,(ushort)data.Actions.Single(a=>a.Id==action).KiCost);
            Check(expected.Ki==actor.CurrentKi&&expected.Control==actor.Control&&expected.PerTargetKi.Take(count-1).All(v=>v==ki),"Original group completes actor andspends chosen Ki only afterfinal target");costs++;
        }
        foreach(var action in new[]{0,4,5,19,20,21,22,23,24,27,33,34,50,55,63})foreach(var hits in new[]{0,1,2})foreach(var rank in new[]{0,1,2,4})foreach(byte latch in new byte[]{0,15,31})foreach(var enemy in new[]{false,true})foreach(var grouped in new[]{false,true})foreach(var special in new[]{false,true})
        {
            var actor=Actor();actor.CardId=(byte)(special?16:action==63?33:12);actor.ActionMetadata=16;var target=Actor();target.PriorityValue=4;var result=new BattleResultState(hits,rank,1234);
            var expected=PcGroupReference.Follow(rom,actor,target,action,result,latch,0,enemy,grouped);var actual=PcAttackContinuations.Select(actor,target,action,result,latch,0,enemy,grouped);
            Check(actual.Count==expected&&((actual.Kind==PcContinuationKind.None)==(expected==0)),"Unchanged source BA8B continuation gate,miss tails,form,group andrank rules");
            if(expected>0)Check(actual.Kind==(action==50?PcContinuationKind.RetainedProjectile:action is 23 or 24?PcContinuationKind.Projectile:PcContinuationKind.Physical),"Source projectile kind distinguishes recalculation fromretained damage");gates++;
        }
        foreach(var action in new[]{0,23,50,55})foreach(byte actorFlags in new byte[]{128,192})foreach(byte targetFlags in new byte[]{128,192})foreach(var actorHp in new[]{0,1})foreach(var targetHp in new[]{0,1})foreach(byte staged in new byte[]{0,2})foreach(var restored in new[]{false,true})
        {
            var record=Actor();record.SlotFlags=actorFlags;record.CurrentHp=actorHp;var other=Actor();other.SlotFlags=targetFlags;other.CurrentHp=targetHp;var result=new BattleResultState(1,2,1234);
            var expected=PcGroupReference.Follow(rom,record,other,action,result,0,staged,false,false,restored);var actual=PcAttackContinuations.Select(record,other,action,result,0,staged,false,false,restored);
            Check(actual.Count==expected,"Original continuation actor/target readiness,HP,staged lock andrestored-tail boundaries");gates++;
        }
        foreach(var identity in Enumerable.Range(0,data.Actors.Count))foreach(var action in new[]{0,23,50})foreach(var hits in new[]{0,1})foreach(var rank in new[]{0,2})foreach(byte latch in new byte[]{0,31})foreach(var enemy in new[]{false,true})
        {
            var record=Actor();record.CardId=(byte)identity;var other=Actor();var result=new BattleResultState(hits,rank,1234);
            Check(PcAttackContinuations.Select(record,other,action,result,latch,0,enemy,false).Count==PcGroupReference.Follow(rom,record,other,action,result,latch,0,enemy,false),"All converted identities preserve original continuation form attributes");gates++;
        }
        PcSession Fixture(int id=10,int curve=3)
        {
            var g=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;g.State.Party=[PcFighter.Create(data,id,curve,20)];var p=g.State.Party[0];p.Hp=p.MaxHp=60000;p.Ki=p.MaxKi=60000;p.Bp=1000;g.BeginBattle(74);
            foreach(var e in g.State.Battle!.Enemies){e.Hp=e.MaxHp=60000;e.Bp=1000;e.Ki=0;e.Style=5;e.Attack=e.Defense=1;}
            return g;
        }
        foreach(var kind in new[]{0,1})
        {
            var g=Fixture();var skill=kind==0?0:1;g.State.Hand[0]=new(8,8,(byte)(kind==0?7:5));
            for(var i=0;i<g.State.Battle!.Enemies.Count;i++){var slot=i*2;g.State.Battle.Enemies[i].FormationSlot=slot;g.State.EnemyCardIdentities[slot]=g.State.Battle.Enemies[i].Id;}
            Check(g.BattleOrderTargets(0,0,skill).Contains(PcSession.AllBattleTargets),"PC target choices offerall forZ card/forcedKakusan");var ki=g.State.Party[0].Ki;var cost=g.SkillCost(0,0,skill);
            Step(g,x=>x.CommitRound([new(0,0,skill,PcSession.AllBattleTargets)]));rounds++;var events=g.State.Battle!.Events;
            Check(events.Count(e=>!e.EnemyActor&&e.Kind==PcBattleEventKind.GroupAttack)==1,"One actual player group cast");
            Check(events.Where(e=>!e.EnemyActor&&e.Kind==PcBattleEventKind.Damage).Select(e=>e.Target).SequenceEqual(new[]{0,1,2}),"Group visits sparse physical enemy order once");
            Check(!events.Any(e=>!e.EnemyActor&&e.Kind==PcBattleEventKind.FollowUp)&&g.State.Party[0].Ki==ki-cost,"Group suppresses continuations/extracards anddebits Ki once");
            File.WriteAllText(PcCapturePaths.State(content,output,$"group-player-{kind}"),g.Save());while(g.State.Battle.EventCursor<events.Count)Step(g,x=>x.AdvanceEvent());
        }
        var invalid=Fixture();invalid.State.Hand[0]=new(8,8,0);Check(!invalid.BattleOrderTargets(0,0,0).Contains(PcSession.AllBattleTargets),"Ordinary nonfavorite card hasnoall choice");Refuse(invalid,()=>invalid.CommitRound([new(0,0,0,-1)]));Refuse(invalid,()=>invalid.CommitRound([new(0,0,0,-2)]));
        var incoming=Fixture();incoming.State.Party=[PcFighter.Create(data,0,0,20),PcFighter.Create(data,1,2,20),PcFighter.Create(data,10,3,20)];foreach(var p in incoming.State.Party){p.Hp=p.MaxHp=60000;p.Ki=p.MaxKi=60000;p.Bp=1000;}
        var enemyFighter=PcFighter.Create(data,1,2,20);enemyFighter.FormationSlot=0;enemyFighter.Hp=enemyFighter.MaxHp=60000;enemyFighter.Ki=enemyFighter.MaxKi=1000;enemyFighter.Bp=1000;enemyFighter.Style=2;enemyFighter.Attack=enemyFighter.Defense=8;
        incoming.State.Battle!.Enemies=[enemyFighter];incoming.State.EnemyCardIdentities[0]=1;incoming.State.Hand[0]=incoming.State.Hand[1]=new(1,1,0);
        Step(incoming,x=>x.CommitRound([new(0,0,0,0),new(1,1,0,0)]));rounds++;
        Check(incoming.State.Battle.Events.Any(e=>e.EnemyActor&&e.Kind==PcBattleEventKind.GroupAttack)&&incoming.State.Battle.Events.Where(e=>e.EnemyActor&&e.Kind==PcBattleEventKind.Damage).Select(e=>e.Target).SequenceEqual(new[]{0,1})&&incoming.State.Party[2].Hp==60000,"Enemy favorite group visitsassigned fighters andleavesunassigned ally untouched");File.WriteAllText(PcCapturePaths.State(content,output,"group-opponent"),incoming.Save());
        foreach(byte attack in new byte[]{3,6})
        {
            var witnessed=false;
            for(var seed=0;seed<128&&!witnessed;seed++)
            {
                var g=Fixture(12,5);g.State.Party[0].Bp=100;var first=g.State.Battle!.Enemies[0];first.Bp=5000;first.Attack=first.Defense=8;g.State.Battle.Enemies=[first];g.State.Hand[0]=new(attack,8,5);g.State.AttackRandom=(ushort)seed;
                var candidate=PcSession.Restore(content,g.Save());candidate.CommitRound([new(0,0,2,0)]);var action=data.ResolveAction(12,2,attack).ActionId;
                if(!candidate.State.Battle!.Events.Any(e=>!e.EnemyActor&&e.Kind==PcBattleEventKind.Damage&&e.Action==action&&e.Missed)||!candidate.State.Battle.Events.Any(e=>!e.EnemyActor&&e.Kind==PcBattleEventKind.FollowUp&&e.Action==action))continue;
                Step(g,x=>x.CommitRound([new(0,0,2,0)]));rounds++;File.WriteAllText(PcCapturePaths.State(content,output,$"projectile-sokidan-{action}"),g.Save());witnessed=true;
            }
            Check(witnessed,"Actual Sokidan miss gets itsoriginal projectile retry");
        }
        // Giant Gohan forces the original final-Frieza resolver to choose50.
        var disc=Fixture(9,1);disc.State.Party[0].Id=77;disc.State.Hand[0]=new(1,1,0);var foe=PcFighter.Create(data,56);foe.FormationSlot=0;foe.Hp=foe.MaxHp=60000;foe.Ki=foe.MaxKi=60000;foe.Bp=1000;foe.Attack=foe.Defense=8;foe.Style=5;disc.State.Battle!.Enemies=[foe];disc.State.EnemyCardIdentities[0]=56;
        var discActor=foe.ToRecord(data);var discTarget=disc.State.Party[0].ToRecord(data);discTarget.Control=128;discTarget.CardAttack=discTarget.CardDefense=1;discTarget.Mode=0;var action50=data.ResolveAction(56,8,8);discActor.ActionId=50;discActor.ActionMetadata=action50.Metadata;discActor.ActionScale=action50.Scale;var rng=new OriginalRandomState(disc.State.AttackRandom,disc.State.DefenseRandom);
        OriginalAutomaticTarget.Select(data.Combat.TargetPolicies[56],BattleSide.Opponent,discActor,[discTarget],data.Combat.TargetWeights,Enumerable.Range(0,128).Select(i=>CardBattlePower.GetOriginalCardAttribute((byte)i)).ToArray(),rng);var latch50=rng.AdvanceAttack();var firstResult=PcReferenceCombat.Calculate(rom,discActor,discTarget,74,0,latch50,0,1,true);
        Step(disc,x=>x.CommitRound([new(0,0,0,0)]));rounds++;var returning=disc.State.Battle!.Events.FirstOrDefault(e=>e.EnemyActor&&e.Action==50&&e.Kind==PcBattleEventKind.FollowUp);
        Check(disc.State.Battle.Events.Any(e=>e.EnemyActor&&e.Action==50&&e.Kind==PcBattleEventKind.TailCut)&&returning is not null&&returning.Damage==(firstResult.Rank>=2?Math.Min(60000,firstResult.Damage):0),"Actual Frieza disc restores giant thenreusesfirst damage foritsreturn");
        File.WriteAllText(PcCapturePaths.State(content,output,"projectile-disc-return"),disc.Save());
        return [$"Independent group/continuation combat: {groups} original grouping/eligibility cases,{costs} original single-debit/control cases,{gates} unchanged-source follow-up gates,{rounds} actual native rounds,{guards} atomic input guards and{futures} exact saved futures pass. Player all-target/sparse order,enemy active-order targeting,Sokidan miss retries andretained Frieza disc damage are connected. Assisted stats are component evidence;full presentation/audio/global timing andwhole-campaign acceptance remainopen."];
    }
}
