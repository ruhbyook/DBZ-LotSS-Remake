using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Damage;

internal static class PcOrdinaryEnemyChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var data=content.Data;var ai=0;var drains=0;var zeroByte=0;var rounds=0;var futures=0;var actions=new HashSet<int>();
        void Check(bool x,string why){if(!x)throw new InvalidOperationException(why);}
        void Step(PcSession game,Action<PcSession> action)
        {var save=game.Save();var copy=PcSession.Restore(content,save);Check(copy.Save()==save,"Ordinary enemy canonical save");action(game);action(copy);Check(game.Save()==copy.Save(),"Ordinary enemy exact saved future");_=PcSession.Restore(content,game.Save());futures++;}
        var groups=data.Map(24).Regions.SelectMany(r=>r.Groups).Distinct().Order().ToArray();
        var identities=data.Encounters.Where(e=>groups.Contains(e.Id)).SelectMany(e=>e.Slots).Where(i=>i.HasValue).Select(i=>i!.Value).Distinct().Order().ToArray();
        Check(identities.All(PcEnemyActions.Supports),"Every ordinary map24 enemy uses its explicit native resolver");
        foreach(var id in identities)foreach(byte attack in new byte[]{1,5,6,8})foreach(var ki in new[]{0,5,6,12,200})foreach(byte mode in new byte[]{0,5})foreach(byte cursor in new byte[]{0,2,5})foreach(byte latch in new byte[]{0,1})
        {
            var actor=data.CreateActor(id);actor.CardAttack=attack;actor.CurrentKi=ki;actor.Mode=mode;actor.ActionCursor=cursor;byte once=0;
            var actual=PcEnemyActions.ResolveWithState(data,actor,latch,ref once,2);var expected=PcReferenceCombat.EnemyAction(rom,id,attack,mode,actor.CurrentHp,ki,cursor,latch,maxHp:actor.MaxHp,formation:2);
            Check((actual.ActionId,actual.Metadata,actual.Scale,actor.ActionCursor,once)==(expected.Action,expected.Metadata,expected.Scale,expected.Cursor,expected.OnceFlags),$"Ordinary{id} source action/side data/cursor ki{ki},attack{attack},mode{mode},cursor{cursor},latch{latch}: {actual} vs {expected}");ai++;
        }
        foreach(var defense in new[]{0,30,192,255})foreach(byte card in new byte[]{1,6,8})foreach(var repeat in new[]{0,3})foreach(var ki in new[]{0,1,256,1000})foreach(var maxKi in new[]{500,60000})foreach(byte latch in Enumerable.Range(0,8).Select(i=>(byte)i))foreach(var rank in new[]{1,2,3,4})foreach(var hits in new[]{0,1})
        {
            var target=new BattleRecord{CardId=66,CurrentKi=ki,MaxKi=maxKi,CardDefense=card,DefenseScale=defense};var actual=PcOrdinaryEnemySkills.DrainKi(target,new(hits,rank,123),latch,repeat);var expected=PcReferenceCombat.OrdinaryKiDrain(rom,new(){CurrentKi=ki,MaxKi=maxKi,CardDefense=card,DefenseScale=defense},hits,rank,repeat,latch);
            Check(target.CurrentKi==expected.Ki&&actual.Result.Rank==expected.Rank&&expected.Hp==1000,"Original drain defense product,ordered divisor,zero-low-byte rank,no HP/healing and maxKi independence");
            Check(actual.Amount==ki-target.CurrentKi&&actual.Handled==(hits!=0&&rank>=2),"Native Ki transfer result ownership");if(actual.Amount>0&&(actual.Amount&255)==0)zeroByte++;drains++;
        }
        Check(zeroByte>0,"Original nonzero word drain with zero low byte witnessed");
        var path=PcCapturePaths.State(content,output,"guards-0-outcome");var retained=File.ReadAllText(path);
        foreach(var group in groups)
        {
            var g=PcSession.Restore(content,retained);Check(g.State.Map==24&&g.State.Story is null&&g.State.Phase==PcPhase.Field,"Retained late Namek field,without Earth replay");
            Step(g,x=>x.BeginBattle(group));
            // Explicit resource/card component to keep ordinary enemies alive
            // long enough to exercise their actual orders,not an earned grind.
            foreach(var p in g.State.Party.Where(p=>p.CanReceiveOrders)){p.Hp=p.MaxHp=60000;p.Ki=p.MaxKi=1000;p.Bp=10000;p.Status=0;}
            foreach(var e in g.State.Battle!.Enemies){e.Hp=e.MaxHp=60000;e.Ki=e.MaxKi=200;e.Bp=10000;e.Attack=8;e.Defense=8;e.Style=5;e.Status=0;e.ActionCursor=2;}
            g.State.AttackRandom=1;g.State.Hand[0]=new(1,8,0);
            for(var round=0;round<2&&g.State.Phase==PcPhase.Battle;round++)
            {
                Step(g,x=>x.CommitRound([new(x.PlanningPlayers.First(),0,0,0)]));rounds++;
                foreach(var ev in g.State.Battle!.Events.Where(e=>e.EnemyActor))actions.Add(ev.Action);
                while(g.State.Battle is{} battle&&battle.EventCursor<battle.Events.Count)Step(g,x=>x.AdvanceEvent());
                if(g.State.Phase==PcPhase.Battle){foreach(var e in g.State.Battle!.Enemies.Where(e=>!e.Unavailable)){e.Style=5;e.ActionCursor=2;e.Attack=8;}g.State.Hand[0]=new(1,8,0);}
            }
            File.WriteAllText(PcCapturePaths.State(content,output,$"ordinary-map24-{group}"),g.Save());
        }
        Check(new[]{10,31,42,45,63}.All(actions.Contains),"Actual native rounds include missing Makoho,Paralyze Beam,Surrounding Blasts,Ki Drain and Super Blast");
        return [$"Independent ordinary map24 enemies: {ai} original AI comparisons across all{identities.Length} actors/{groups.Length} encounter groups;{drains} Ki-drain source arithmetic cases including{zeroByte} zero-low-byte transfers;{rounds} native component rounds,{futures} exact saved futures. No CPU,player save edits or earned-campaign claim."];
    }
}
