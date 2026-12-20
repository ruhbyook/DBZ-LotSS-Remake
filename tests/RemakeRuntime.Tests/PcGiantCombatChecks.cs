using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeRuntime;

internal static class PcGiantCombatChecks
{
    internal static string[] Run(PcContent content,byte[] rom)
    {
        var data=content.Data;var forms=0;var branches=0;var ai=0;var futures=0;
        void Check(bool ok,string name){if(!ok)throw new InvalidOperationException(name);}
        void Step(PcSession g,Action<PcSession> action)
        {var s=g.Save();var copy=PcSession.Restore(content,s);Check(copy.Save()==s,"Giant canonical save");action(g);action(copy);Check(g.Save()==copy.Save(),"Giant saved future");futures++;}
        foreach(var identity in new[]{9,15,66})foreach(var power in new[]{0L,1L,1200L,0x199999L,0x800000L,0xFFFF00L})foreach(var enemy in new[]{false,true})
        {
            var actor=data.CreateActor(identity,identity==15?(int?)null:1,10);actor.CurrentHp=123;actor.CurrentKi=31;actor.BaseBattlePower=actor.EffectiveBattlePower=power;
            var queued=identity==9?16:identity==15?17:77;
            PcGiantForms.Transform(actor);var expected=PcReferenceCombat.GiantResult(rom,identity,queued,power,0,true,enemy);
            Check(actor.CardId==expected.Identity&&actor.BaseBattlePower==expected.Power&&actor.CurrentHp==expected.Hp&&actor.CurrentKi==expected.Ki&&expected.TargetHp==456&&expected.Message==0x26,"Pure source unconditional transform/power/wrap/no heal");forms++;
            foreach(var hits in new[]{0,1})foreach(var rank in new[]{0,1,3})
            {
                var giant=data.CreateActor(identity,identity==15?(int?)null:1,10);giant.CardId=(byte)queued;giant.CurrentHp=123;giant.CurrentKi=31;giant.BaseBattlePower=actor.BaseBattlePower;
                var cut=PcGiantForms.CutTail(giant,hits);
                var tail=PcReferenceCombat.GiantResult(rom,queued,hits==0?queued:identity,actor.BaseBattlePower,hits,false,enemy);
                Check(cut==PcReferenceCombat.KienzanCutsTail(rom,queued,hits,rank)&&giant.CardId==tail.Identity&&giant.BaseBattlePower==tail.Power&&giant.CurrentHp==tail.Hp&&giant.CurrentKi==tail.Ki,"Pure source tail branch/restoration/no HP subtraction");branches++;
            }
        }
        foreach(var id in new[]{16,17})foreach(var ki in new[]{0,3,4,25})foreach(byte attack in new byte[]{1,8})foreach(byte mode in new byte[]{0,5})
        {
            var p=PcFighter.Create(data,id==16?9:15,id==16?1:(int?)null,10);p.Id=id;p.Ki=ki;var actor=p.ToRecord(data);actor.CardAttack=attack;actor.Mode=mode;
            var actual=PcEnemyActions.Resolve(data,actor,1);var expected=PcReferenceCombat.EnemyAction(rom,id,attack,mode,p.Hp,ki,0,1);
            Check(actual.ActionId==expected.Action&&actual.Metadata==expected.Metadata&&actual.Scale==expected.Scale&&actor.ActionCursor==expected.Cursor,"Giant source action list/proposal/affordability");ai++;
        }
        var transformed=PcSession.New(content,skipOpening:true);transformed.State.Party=[PcFighter.Create(data,0x39,0,9)];
        var goku=transformed.State.Party[0];goku.Hp=40000;goku.MaxHp=60000;goku.Bp=100;goku.Status=255;
        transformed.State.Hand[0]=new(1,8,0);transformed.BeginBattle(21);
        var vegeta=transformed.State.Battle!.Enemies[0];vegeta.Hp=50000;vegeta.MaxHp=60000;vegeta.Bp=1200;vegeta.Ki=25;vegeta.Attack=8;vegeta.Defense=8;vegeta.Style=5;
        Step(transformed,g=>g.CommitRound([new(0,0,0,g.BattleOrderTargets(0,0,0).First())]));
        Check(transformed.State.Battle.Events[0].Kind==PcBattleEventKind.Transformation&&transformed.State.Battle.Enemies[0] is{Id:17,Bp:12000,Hp:50000,Ki:0}&&transformed.State.Party[0].Hp==40000-transformed.State.Battle.Events.Where(v=>v.EnemyActor).Sum(v=>v.Damage),"Real low-Ki Vegeta transform has no HP damage/healing; later physical actions remain authoritative");
        while(transformed.State.Battle.EventCursor<transformed.State.Battle.Events.Count)Step(transformed,g=>g.AdvanceEvent());
        vegeta=transformed.State.Battle.Enemies[0];vegeta.Ki=4;vegeta.Style=5;vegeta.Attack=8;transformed.State.Hand[0]=new(1,8,0);
        Step(transformed,g=>g.CommitRound([new(0,0,0,g.BattleOrderTargets(0,0,0).First())]));
        Check(transformed.State.Battle.Events[0] is{EnemyActor:true,Action:2}&&transformed.State.Battle.Enemies[0].Id==17&&transformed.State.Battle.Enemies[0].Ki==0,"Transformed Vegeta uses its actual Energy Beam list and cost");
        var zero=PcSession.Restore(content,transformed.Save());
        while(zero.State.Battle!.EventCursor<zero.State.Battle.Events.Count)zero.AdvanceEvent();
        zero.State.Battle.Hud=null; // The following explicit stat edit is a new assisted planning fixture.
        zero.State.Battle.Enemies[0].Bp=0;
        Check(PcSession.Restore(content,zero.Save()).Save()==zero.Save(),"24-bit wrapped zero power survives a canonical save");
        foreach(var badPower in new[]{-1L,0x1000000L})
        {
            zero.State.Battle.Enemies[0].Bp=badPower;var rejected=false;
            try{PcSession.Restore(content,zero.Save());}catch(InvalidDataException){rejected=true;}
            Check(rejected,"Saved giant power rejects values outside24 bits");
        }
        var cuts=0;var misses=0;var followups=0;
        foreach(var seed in Enumerable.Range(0,32))foreach(var power in new[]{100L,1000L})
        {
            var g=PcSession.New(content,skipOpening:true);g.State.Party=[PcFighter.Create(data,10,3,20)];
            var krillin=g.State.Party[0];krillin.Hp=40000;krillin.MaxHp=60000;krillin.Ki=krillin.MaxKi=48;krillin.Bp=power;
            g.State.Hand[0]=new(8,8,5);g.BeginBattle(21);var e=g.State.Battle!.Enemies[0];e.Id=17;e.Hp=50000;e.MaxHp=60000;e.Bp=1000;e.Ki=0;e.Style=0;e.Attack=1;e.Defense=8;g.State.AttackRandom=(ushort)seed;
            var actor=krillin.ToRecord(data);actor.CardAttack=8;actor.CardDefense=8;actor.Mode=5;
            var action=data.ResolveAction(10,4,8);actor.ActionId=19;actor.ActionMetadata=action.Metadata;actor.ActionScale=action.Scale;
            var target=e.ToRecord(data);var random=new DbzLotss.RemakeCore.Random.OriginalRandomState((ushort)seed,g.State.DefenseRandom);var latch=random.AdvanceAttack();
            var calculated=PcReferenceCombat.Calculate(rom,actor,target,21,0,latch,0,1,false);var restored=calculated.Hits!=0;
            if(restored){target.CardId=15;target.BaseBattlePower/=10;}
            var count=PcReferenceCombat.KienzanFollowUp(rom,actor,target,calculated.Hits,calculated.Rank,latch,restored);
            actor.ActionId=0;
            var follow=PcReferenceCombat.Calculate(rom,actor,target,21,0,latch,calculated.Hits==0?(byte)1:(byte)0,2,false,true,count);
            Step(g,x=>x.CommitRound([new(0,0,4,0)]));
            var first=g.State.Battle.Events[0];Check(!first.EnemyActor&&first.Action==19,"Actual Krillin Kienzan acts first");
            if(first.Kind==PcBattleEventKind.TailCut){cuts++;Check(first.Damage==0&&g.State.Battle.Enemies[0].Id==15&&g.State.Battle.Enemies[0].Bp==100,"Tail cut restores normal identity/power without ordinary strike damage");}
            else if(first.Missed)misses++;
            var physical=g.State.Battle.Events.Where(v=>!v.EnemyActor&&v.Actor==0&&v.Kind==PcBattleEventKind.FollowUp).ToArray();
            Check(physical.Length==(count==0?0:1),"Kienzan source follow-up gate after tail restoration/miss");
            if(physical.Length!=0)Check(physical[0].Damage==(follow.Rank<2?0:Math.Min(50000,follow.Damage)),"Kienzan source physical side data and follow-up damage entry");
            followups+=physical.Length;
            Check(g.State.Party[0].Ki==36,"Kienzan plus permitted physical continuation charges12Ki exactly once");
            while(g.State.Battle.EventCursor<g.State.Battle.Events.Count)Step(g,x=>x.AdvanceEvent());
        }
        Check(cuts>0&&misses>0&&followups>0,$"Actual Kienzan cut/miss/physical continuation witnesses {cuts}/{misses}/{followups}");
        // A tail cut changes the body, not the move already assigned before
        // the round. Gohan's giant Energy Beam must not become normal Masenko.
        foreach(var normal in new[]{9,66})
        {
        var queuedWitness=false;
        for(var seed=0;seed<16&&!queuedWitness;seed++)
        {
            var g=PcSession.New(content,skipOpening:true);g.State.Party=[PcFighter.Create(data,normal,1,10)];
            var gohan=g.State.Party[0];gohan.Id=normal==9?16:77;gohan.Hp=gohan.MaxHp=60000;gohan.Ki=gohan.MaxKi=8;gohan.Bp=1000;
            g.State.Hand[0]=new(4,8,5);g.BeginBattle(21);var foe=g.State.Battle!.Enemies[0];foe.Hp=foe.MaxHp=60000;foe.Bp=100;foe.Ki=foe.MaxKi=100;foe.Style=5;foe.Attack=8;foe.Defense=8;g.State.AttackRandom=(ushort)seed;
            Step(g,x=>x.CommitRound([new(0,0,1,0)]));
            if(g.State.Battle.Events[0].Kind==PcBattleEventKind.TailCut)
            {Check(g.State.Party[0].Id==normal&&g.State.Battle.Events.Any(v=>!v.EnemyActor&&v.Action==2)&&g.State.Party[0].Ki==4,"Tail-cut Gohan retains the assigned form's Energy Beam and4Ki debit");queuedWitness=true;}
        }
        Check(queuedWitness,"Actual enemy Kienzan/player queued-form action witness");
        }
        var reward=PcSession.Restore(content,transformed.Save());while(reward.State.Battle!.EventCursor<reward.State.Battle.Events.Count)reward.AdvanceEvent();
        var xp=reward.State.Party[0].Experience;reward.State.Battle.Enemies[0].Hp=0;reward.State.Phase=PcPhase.Victory;
        Step(reward,g=>PcBattleDropChecks.FinishVictory(g));Check(reward.State.Party[0].Experience==xp+data.Actor(15).Experience,"Giant Vegeta retains original encounter1300XP instead of transformed zero reward");
        return [$"Independent giant forms pass {forms} pure-source power/overflow/no-heal vectors,{branches} tail-cut branches,{ai} transformed enemy choices and {futures} saved futures.",
            $"Real low-Ki Vegeta transformation,new-form Energy Beam and Krillin Kienzan pass: {cuts} tail cuts,{misses} misses,{followups} permitted physical continuations; single12Ki debit, queued Gohan beam, wrapped-zero saves and original encounter XP retained.",
            "Gohan form activation/rage/item rules,full form/attack choreography/audio,Vegeta victory scenes and full campaign remain unfinished; altered-stat and selected-outcome fixtures are component evidence."];
    }
}
