using System.Text.Json;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeRuntime;

internal static class PcMoonChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var data=content.Data;var selection=0;var completion=0;var futures=0;var rounds=0;
        void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
        void Step(PcSession g,Action<PcSession> command)
        {var saved=g.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Moon canonical save");command(g);command(copy);Check(g.Save()==copy.Save(),"Moon exact saved future");_=PcSession.Restore(content,g.Save());futures++;}
        foreach(var first in new[]{9,16,63,66,77,10})foreach(var flags in new byte[]{0,64,128,192})foreach(var control in new byte[]{0,128,240})
        {
            var players=new[]{new BattleRecord{CardId=(byte)first,SlotFlags=flags,Control=control},new BattleRecord{CardId=66,SlotFlags=64}};
            var expected=new PcMoonReference(rom).Select(players);var index=PcMoonSupport.Find(players);
            Check(expected.Selected&&expected.Index==index&&expected.Remaining==0&&!expected.Pending,"Unchanged source selects first ready base-class9 regardless assigned order");selection++;
        }
        var none=new[]{new BattleRecord{CardId=9,SlotFlags=128},new BattleRecord{CardId=10,SlotFlags=64}};
        var absent=new PcMoonReference(rom).Select(none);Check(!absent.Selected&&!absent.Pending&&absent.Remaining==1&&PcMoonSupport.Find(none)==-1,"Absent Gohan clears support without inventing actor");selection++;
        foreach(var id in new[]{9,16,63,66,77})foreach(var power in new[]{0L,1L,1200L,0x199999L,0x800000L,0xFFFFFFL})foreach(var ki in new[]{0,5,100})foreach(var action in new byte[]{0,8,17})foreach(var control in new byte[]{0,240})
        {
            var actor=new BattleRecord{CardId=(byte)id,SlotFlags=192,Level=20,CurrentHp=123,MaxHp=500,CurrentKi=ki,MaxKi=100,BaseBattlePower=power,Control=control,ActionId=action};
            var expected=new PcMoonReference(rom).Complete(actor,0,2);PcMoonSupport.Transform(actor);
            DbzLotss.RemakeCore.Battle.Actions.ActionKiConsumption.Apply(actor,checked((ushort)data.Actions.Single(a=>a.Id==action).KiCost));
            var delta=TurnProgression.ResolveDelta(actor,true,0,0,0,2,data.Combat.ProgressProfiles[actor.CardId&127],data.Combat.ProgressDeltas);
            TurnProgression.Apply(actor,delta);
            Check(actor.CardId==expected.Identity&&actor.BaseBattlePower==expected.Power&&actor.CurrentHp==expected.Hp&&actor.CurrentKi==expected.Ki&&actor.Control==expected.Control&&expected.Message==38&&expected.EnemyHp==456,"Original effect5A x10/wrap/form/no heal/no strike and retained-action Ki/progression");completion++;
        }
        PcSession Fixture(int id=9)
        {
            var g=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;
            g.State.Party=[PcFighter.Create(data,id,id==10?3:1,20),PcFighter.Create(data,1,2,20)];
            foreach(var p in g.State.Party){p.Hp=40000;p.MaxHp=60000;p.Bp=100;p.Ki=p.MaxKi=100;p.Status=255;}
            g.BeginBattle(18);var e=g.State.Battle!.Enemies[0];e.Hp=50000;e.MaxHp=60000;e.Bp=10;e.Ki=0;e.Style=0;e.Attack=1;e.Defense=8;e.Status=255;
            g.State.Inventory=[new(20,128),new(20,128)];g.State.Hand[0]=new(8,8,5);return g;
        }
        void Drain(PcSession g){while(g.State.Battle!.EventCursor<g.State.Battle.Events.Count)Step(g,x=>x.AdvanceEvent());}
        foreach(var assigned in new[]{false,true})
        {
            var g=Fixture();var before=g.Save();Check(g.CanUseMoon(0)&&g.BattleItemTargets(0).Count==0,"Moon is an untargeted available item");
            var attack=g.State.AttackRandom;var defense=g.State.DefenseRandom;var ticks=g.State.Ticks;var round=g.State.Battle!.Round;
            Step(g,x=>x.UseBattleItem(0,-1));Check(g.State.Battle.MoonPending&&g.State.Party[0].Id==9&&g.State.Inventory.Count==1&&g.State.AttackRandom==attack&&g.State.DefenseRandom==defense&&g.State.Ticks==ticks&&g.State.Battle.Round==round&&g.State.Battle.Events.Count==0,"Confirmation consumes once and queues without a turn, RNG or immediate form");
            File.WriteAllText(PcCapturePaths.State(content,output,$"moon-{assigned}-pending"),g.Save());
            // Two confirmations coalesce exactly as the original C35 bit.
            Step(g,x=>x.UseBattleItem(0,-1));
            Step(g,x=>x.CommitRound(assigned?[new(0,0,1,0)]:[new(1,0,0,0)]));rounds++;
            var events=g.State.Battle!.Events;var moon=events.FindIndex(e=>e.Kind==PcBattleEventKind.Transformation);
            Check(moon==events.Count-1&&events.Count(e=>e.Kind==PcBattleEventKind.Transformation)==1&&g.State.Party[0] is{Id:16,Bp:1000,Hp:40000}&&!g.State.Battle.MoonPending&&g.State.Inventory.Count==0,"Moon transforms once after ordinary turns, including unassigned Gohan, without attack/counter/heal");
            var fee=assigned?data.ResolveAction(9,1,8).KiCost:0;
            // Status suppresses the ordinary Ki debit; Moon completion still reads it.
            Check(g.State.Party[0].Ki==100-fee,"Moon completion charges retained raw Ki even after status skip");
            File.WriteAllText(PcCapturePaths.State(content,output,$"moon-{assigned}-transformed"),g.Save());Drain(g);
            // A later unassigned round must retain the last chosen raw action.
            g.State.Inventory=[new(20,128)];Step(g,x=>x.UseBattleItem(0,-1));Step(g,x=>x.CommitRound([new(1,0,0,0)]));rounds++;
            Check(g.State.Party[0].Id==16&&g.State.Party[0].Bp==10000&&g.State.Party[0].Ki==100-fee*2,"Repeated Moon retains giant identity, repeats x10, and keeps saved raw action across unassigned rounds");Drain(g);
        }
        foreach(var unavailable in new[]{"absent","knocked-out","not-ready"})
        {
            var empty=Fixture(unavailable=="absent"?10:9);
            if(unavailable=="knocked-out")empty.State.Party[0].Hp=0;
            if(unavailable=="not-ready")empty.State.Party[0].BodyFlags=128;
            var unchanged=empty.Save();Check(!empty.CanUseMoon(0),"Moon requires a ready Gohan before confirmation");
            var refused=false;try{empty.UseBattleItem(0,-1);}catch(ArgumentException){refused=true;}
            Check(refused&&empty.Save()==unchanged&&!empty.State.Battle!.MoonPending,"Refused Moon preserves stock,round,hand and resources atomically");
        }
        foreach(var form in new[]{9,16,66,77})
        {
            var eligible=Fixture(form);Check(eligible.CanUseMoon(0),"All base and giant Gohan forms retain Moon eligibility");
            Step(eligible,x=>x.UseBattleItem(0,-1));Check(eligible.State.Battle!.MoonPending,"Eligible Gohan can still queue Moon");
        }
        var killed=Fixture();Step(killed,x=>x.UseBattleItem(0,-1));killed.State.Party[0].Hp=0;Step(killed,x=>x.CommitRound([new(1,0,0,0)]));rounds++;
        Check(!killed.State.Battle!.MoonPending&&killed.State.Party[0].Id==9&&killed.State.Inventory.Count==2&&killed.State.Battle.Events.All(e=>e.Kind!=PcBattleEventKind.Transformation),"KO Gohan cannot transform");
        var guard=Fixture();var stable=guard.Save();var rejected=false;try{guard.UseBattleItem(0,0);}catch(ArgumentException){rejected=true;}Check(rejected&&guard.Save()==stable,"Invalid targeted Moon is atomic");
        guard.State.Party[0].QueuedAction=255;rejected=false;try{PcSession.Restore(content,guard.Save());}catch(InvalidDataException){rejected=true;}Check(rejected,"Invalid retained raw action rejected");
        return [$"Independent Moon card: {selection} unchanged-source selections, {completion} effect5A/resource/progress comparisons, {rounds} actual native rounds and {futures} exact saved futures; assisted components, not campaign acceptance."];
    }
}
