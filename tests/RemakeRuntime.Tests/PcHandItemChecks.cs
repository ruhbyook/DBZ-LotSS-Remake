using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeCore.Battle.Power;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeRuntime;

internal static class PcHandItemChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var cases=0;var guards=0;var futures=0;var rounds=0;var data=content.Data;
        void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
        void Step(PcSession g,Action<PcSession> command)
        {var before=g.Save();var copy=PcSession.Restore(content,before);Check(copy.Save()==before,"Hand item canonical save");command(g);command(copy);Check(g.Save()==copy.Save(),"Hand item exact saved future");_=PcSession.Restore(content,g.Save());futures++;}
        void Refuse(PcSession g,Action command)
        {var before=g.Save();try{command();}catch(Exception e)when(e is ArgumentException or InvalidDataException or InvalidOperationException){Check(g.Save()==before,"Hand item rejection atomic");guards++;return;}throw new InvalidOperationException("Invalid hand item accepted");}
        PcSession Fixture(bool battle,int item)
        {
            var g=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;g.State.Party=[PcFighter.Create(data,1,2,20)];
            if(battle)g.BeginBattle(18);
            g.State.Inventory=[new(0,200),new(item,data.Items.Single(i=>i.Id==item).Attributes),new(item,128),new(19,128)];
            g.State.Hand=[new(1,2,0),new(8,3,5),new(4,8,7),new(8,8,7),new(8,8,5)];return g;
        }
        string Stable(PcSession g){var json=JsonNode.Parse(g.Save())!;json["Hand"]=null;json["Inventory"]=null;return json.ToJsonString();}
        foreach(var battle in new[]{false,true})foreach(var item in new[]{10,11,12,28})foreach(var target in Enumerable.Range(0,5))
        {
            var g=Fixture(battle,item);var before=g.State.Hand.ToArray();var source=before.Select(c=>PcHandItemReference.Upgrade(rom,item,c)).ToArray();
            var allowed=battle||source[0].Field;var eligible=Enumerable.Range(0,5).Where(i=>allowed&&source[i].Eligible).ToArray();
            Check(g.ItemTargetsHand(1)&&g.HandItemTargets(1).SequenceEqual(eligible),"Source hand-card target eligibility and field/battle restriction");
            Check(g.FieldItemTargets(1).Count==0&&(!battle||g.BattleItemTargets(1).SequenceEqual(eligible)),"Card effects do not alias recovery targets or enemy/ally indices");
            if(!eligible.Contains(target))Refuse(g,()=>g.UseHandItem(1,target));
            else
            {
                var stable=Stable(g);PcBattleItemResult? result=null;
                Step(g,x=>{if(battle)result=x.UseBattleItem(1,target);else x.UseHandItem(1,target);});
                Check(g.State.Hand[target]==source[target].Card&&g.State.Hand.Where((_,i)=>i!=target).SequenceEqual(before.Where((_,i)=>i!=target)),"Exact original selected-card mutation; other four cards unchanged");
                Check(Stable(g)==stable&&g.State.Inventory.Select(i=>(i.Id,(int)i.Attributes)).SequenceEqual(new[]{(0,200),(item,128),(19,128)}),"Consume exact stock once; no HP/Ki/BP/XP/round/events/RNG/time/economy changes");
                if(battle)Check(result==new PcBattleItemResult(item,target,0,0,0,0),"Battle result retains hand target and no character deltas");
                Refuse(g,()=>g.UseHandItem(1,target));
            }
            cases++;
        }
        foreach(var item in new[]{10,11,12,28})
        {
            var g=Fixture(true,item);g.State.Hand=[new(8,8,item==12?(byte)5:(byte)7),new(8,8,item==12?(byte)5:(byte)7),new(8,8,item==12?(byte)5:(byte)7),new(8,8,item==12?(byte)5:(byte)7),new(8,8,item==12?(byte)5:(byte)7)];
            Check(g.HandItemTargets(1).Count==0&&g.BattleItemTargets(1).Count==0,"All maximum/already-converted cards unavailable");Refuse(g,()=>g.UseBattleItem(1,4));
            g=Fixture(true,item);Refuse(g,()=>g.UseHandItem(1,-1));Refuse(g,()=>g.UseHandItem(1,5));Refuse(g,()=>g.UseHandItem(-1,0));Refuse(g,()=>g.UseHandItem(99,0));
            g.State.Battle!.Events.Add(new(0,true,0,0,0,false,false));Refuse(g,()=>g.UseHandItem(1,0));Refuse(g,()=>g.UseBattleItem(1,0));
        }
        var scan=PcSession.New(content,skipOpening:true);scan.State.Inventory=[new(16,64),new(10,208)];scan.UseFieldUtility(0);scan.BeginBattle(18);
        Check(scan.HandItemTargets(0).Count==0,"Scouter scan locks hand changes");Refuse(scan,()=>scan.UseHandItem(0,0));
        var recovery=Fixture(false,10);recovery.State.Party[0].Hp=1;Step(recovery,x=>x.BeginFieldRecovery(0,0));Refuse(recovery,()=>recovery.UseHandItem(1,0));
        var healGuard=Fixture(false,10);Refuse(healGuard,()=>healGuard.BeginFieldRecovery(1,0));Refuse(healGuard,()=>healGuard.UseFieldUtility(1));
        foreach(var item in new[]{10,12,28})
        {
            var g=Fixture(true,item);var p=g.State.Party[0];p.Hp=40000;p.MaxHp=60000;p.Ki=p.MaxKi=200;p.Bp=10000;p.Status=0;
            var enemy=g.State.Battle!.Enemies[0];enemy.Hp=enemy.MaxHp=60000;enemy.Bp=10;enemy.Ki=0;enemy.Style=0;enemy.Attack=1;enemy.Defense=1;enemy.Status=255;
            g.State.Hand[0]=new(1,1,0);Check(g.AvailableSkills(0,0).SequenceEqual(new[]{0}),"Physical hand card starts without Ki skills");
            Step(g,x=>x.UseBattleItem(1,0));File.WriteAllText(PcCapturePaths.State(content,output,$"hand-item-{item}-ready"),g.Save());
            var skill=item==12?1:0;Check(g.AvailableSkills(0,0).Contains(skill)&&g.State.Hand[0]==PcHandItemReference.Upgrade(rom,item,new(1,1,0)).Card,"Converted card is available to real battle planning");
            if(item==28){var record=p.ToRecord(data);record.Mode=g.State.Hand[0].Style;Check(CardBattlePower.CalculateEffectiveBattlePower(record)>record.BaseBattlePower,"Z symbol grants ordinary favorite-card power");}
            var fee=g.SkillCost(0,0,skill);Step(g,x=>x.CommitRound([new(0,0,skill,0)]));rounds++;
            Check(g.State.Battle!.Events.Any(e=>e.Actor==0&&!e.EnemyActor&&e.Damage>0)&&g.State.Battle.Enemies[0].Hp<60000,"Modified hand card drives a genuine native attack");
            Check(g.State.Party[0].Ki==200-fee,"New Ki access pays its actual cast once; physical cards pay no Ki");
            File.WriteAllText(PcCapturePaths.State(content,output,$"hand-item-{item}-round"),g.Save());while(g.State.Battle.EventCursor<g.State.Battle.Events.Count)Step(g,x=>x.AdvanceEvent());
        }
        var legacy=Fixture(true,10);var saved=legacy.Save();Check(PcSession.Restore(content,saved).Save()==saved,"Hand items need no new save/content version");
        return [$"Independent hand-card items: {cases} original target/effect cases, {guards} atomic/lock guards, {rounds} actual native rounds and {futures} exact saved futures; assisted components, not campaign or physical presentation acceptance."];
    }
}
