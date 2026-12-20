using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeDataCompiler;

internal static class PcFieldRecoveryChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var data=content.Data;var source=File.ReadAllText(PcCapturePaths.State(content,output,"guards-0-outcome"));var futures=0;var ticks=0;var cases=0;var arithmetic=0;var guards=0;var rounds=0;
        void Check(bool x,string why){if(!x)throw new InvalidOperationException(why);}
        string Json(object x)=>JsonSerializer.Serialize(x);
        void Step(PcSession g,Action<PcSession> action)
        {var save=g.Save();var copy=PcSession.Restore(content,save);Check(copy.Save()==save,"Recovery canonical save");action(g);action(copy);Check(copy.Save()==g.Save(),"Recovery exact saved future");_=PcSession.Restore(content,g.Save());futures++;}
        void Reject(PcSession g,Action<PcSave> edit)
        {var s=JsonSerializer.Deserialize<PcSave>(g.Save())!;edit(s);try{PcSession.Restore(content,Json(s));}catch(InvalidDataException){guards++;return;}throw new InvalidOperationException("Malformed recovery accepted");}
        void Refuse(PcSession g,Action action)
        {var save=g.Save();try{action();}catch(Exception ex)when(ex is ArgumentException or InvalidOperationException){Check(g.Save()==save,"Recovery input refusal is atomic");guards++;return;}throw new InvalidOperationException("Busy/ineligible recovery command accepted");}
        string Stats(PcSession g)=>Json(g.State.Party.Select(p=>new{p.Id,p.Curve,p.Level,p.Experience,p.Bp,p.MaxHp,p.MaxKi,p.Status,p.StatusGate}));
        string Economy(PcSession g)=>Json(new{g.State.Inventory,g.State.StoredParty,g.State.Hand,g.State.AttackRandom,g.State.DefenseRandom,g.State.Zeni,g.State.StoryFlags,g.State.ChaseField,g.State.NamekField,g.State.X,g.State.Y,g.State.Flying});
        PcSession Fixture(int item,int identity=1,int level=20)
        {
            var g=PcSession.Restore(content,source);var id=identity switch{0=>0,1=>9,2=>1,7=>15,_=>84};g.State.Party=identity==12?[new(){Id=84,Curve=12,RosterIdentity=12,Level=0,Hp=2,MaxHp=51,Ki=0,MaxKi=6}]:[PcFighter.Create(data,id,identity,level)];
            g.State.Inventory=[new(item,0),new(19,128)];g.State.Party[0].Hp=5;g.State.Party[0].Ki=0;return g;
        }
        void Complete(PcSession g,bool record=false)
        {
            var budget=0;var waits=0;
            while(g.State.Story?.Recovery is{} owner)
            {
                Check(++budget<10000,"Ordinary recovery completes in a bounded native sequence");var t=owner.Targets[owner.Cursor];var p=g.State.Party[t.Index];var phase=owner.Phase;var expected=PcItemReference.FieldStep(rom,owner.Item,p.Hp,p.Ki,t.GoalHp,t.GoalKi);var beforeWait=owner.Remaining;var cursor=owner.Cursor;
                Step(g,x=>x.TickStory());ticks++;
                if(phase==PcFieldRecoveryPhase.Restoring){Check((p.Hp,p.Ki)==expected,"Original HP+11/Ki+4 word step andclamp");arithmetic++;}
                else{waits++;Check(g.State.Story is null||g.State.Story.Recovery!.Cursor!=cursor||g.State.Story.Recovery.Remaining==beforeWait-1,"Original fixed recovery wait");}
                if(record&&g.State.Story?.Recovery is{Phase:PcFieldRecoveryPhase.Wait,Remaining:24})File.WriteAllText(PcCapturePaths.State(content,output,"field-recovery-party-wait"),g.Save());
            }
            Check(waits>0,"Native item wait was executed");
        }
        foreach(var item in new[]{0,1,2,3,4,8})foreach(var identity in new[]{0,1,2,7,12})foreach(var hp in new[]{1,5,6})
        {
            var g=Fixture(item,identity);var p=g.State.Party[0];p.Hp=hp;var expectedHp=item switch{0 or 8=>p.MaxHp,1=>Math.Min(p.MaxHp,(hp+50)&65535),2=>Math.Min(p.MaxHp,(hp+25)&65535),_=>hp};var expectedKi=item switch{3 or 8=>p.MaxKi,4=>Math.Min(p.MaxKi,10),_=>0};
            var stats=Stats(g);var stock=g.State.Inventory.ToArray();var economy=Economy(g);Check(g.FieldItemTargets(0).SequenceEqual(new[]{0}),"Eligible physical field target");Step(g,x=>x.BeginFieldRecovery(0,0));Check(Stats(g)==stats&&Economy(g)==economy,"Field start neither spends the card nor grants battle-only critical growth");
            if(cases==0)
            {
                var stable=g.Save();Check(!g.Move(1,0)&&!g.ToggleFlight()&&g.Save()==stable,"Recovery freezes field movement/flight");Refuse(g,()=>g.Search());Refuse(g,()=>g.Talk());Refuse(g,()=>g.BeginBattle(68));Refuse(g,()=>g.BeginFieldRecovery(0,0));
                Reject(g,s=>s.Story!.Recovery!.Slot=99);Reject(g,s=>s.Story!.Recovery!.Item=5);Reject(g,s=>s.Story!.Recovery!.Targets=null!);Reject(g,s=>s.Story!.Recovery!.Targets[0].GoalHp++);Reject(g,s=>s.Story!.Recovery!.Targets[0].Hp++);Reject(g,s=>s.Story!.Recovery!.Targets[0].Index=9);Reject(g,s=>s.Story!.Recovery!.Cursor=1);Reject(g,s=>s.Story!.Recovery!.Remaining=1);Reject(g,s=>s.X++);Reject(g,s=>s.Inventory.RemoveAt(0));Reject(g,s=>s.Story!.Stage=PcStoryStage.NamekMap24);Reject(g,s=>s.Story!.Scene=new());
                File.WriteAllText(PcCapturePaths.State(content,output,"field-recovery-start"),g.Save());Step(g,x=>x.TickStory());ticks++;File.WriteAllText(PcCapturePaths.State(content,output,"field-recovery-mid"),g.Save());
            }
            Complete(g);p=g.State.Party[0];Check((p.Hp,p.Ki)==(expectedHp,expectedKi)&&Stats(g)==stats&&g.State.Inventory.SequenceEqual(stock.Skip(1)),"Field effects,one card debit,no growth/status/level change");cases++;
        }
        foreach(var identity in new[]{0,1,7})
        {var g=Fixture(0,identity,data.Combat.LevelCaps[identity]);var stats=Stats(g);CompleteAfterStart(g);Check(g.State.Party[0].Ki==0&&Stats(g)==stats,"Field Kami does not fill capped Saiyan Ki orgrant critical growth");}
        void CompleteAfterStart(PcSession g){Step(g,x=>x.BeginFieldRecovery(0,0));Complete(g);}
        foreach(var item in new[]{1,2,4})
        {var g=Fixture(item);var p=g.State.Party[0];p.MaxHp=p.MaxKi=65535;p.Hp=p.Ki=65530;var expected=PcFieldRecoveryRules.Goals(item,p.Hp,p.Ki,p.MaxHp,p.MaxKi);CompleteAfterStart(g);Check((g.State.Party[0].Hp,g.State.Party[0].Ki)==expected,"Original partial recovery word overflow");}
        foreach(var item in new[]{0,1,2,3,4,8})
        {
            var g=Fixture(item);var p=g.State.Party[0];p.Hp=p.MaxHp;p.Ki=p.MaxKi;Refuse(g,()=>g.BeginFieldRecovery(0,0));p.Hp=0;p.Ki=0;Refuse(g,()=>g.BeginFieldRecovery(0,0));p.Hp=1;p.Unavailable=true;Refuse(g,()=>g.BeginFieldRecovery(0,0));Refuse(g,()=>g.BeginFieldRecovery(-1,0));
        }
        foreach(var item in new[]{5,6,7,9,15,16,19}){var g=Fixture(item);Refuse(g,()=>g.BeginFieldRecovery(0,0));}
        var party=Fixture(14);party.State.Party.Add(PcFighter.Create(data,1,2,20));party.State.Party.Add(PcFighter.Create(data,15,7,20));party.State.Party.Add(new(){Id=84,Curve=12,RosterIdentity=12,Level=0,Hp=1,MaxHp=51,Ki=0,MaxKi=6});party.State.Party[1].Hp=0;party.State.Party[1].BodyFlags=192;party.State.Party[2].Hp=2;party.State.Party[2].Unavailable=true;
        var frozen=party.State.Party.Select(p=>p.ToRecord(data).SlotFlags).ToArray();var partyStats=Stats(party);var savedStored=Json(party.State.StoredParty);Check(party.FieldItemTargets(0).SequenceEqual(new[]{PcSession.WholeFieldParty}),"Shenron selects the physical party");Step(party,g=>g.BeginFieldRecovery(0,PcSession.WholeFieldParty));
        File.WriteAllText(PcCapturePaths.State(content,output,"field-recovery-party-start"),party.Save());Reject(party,s=>s.Story!.Recovery!.Targets[1].Index=0);Reject(party,s=>s.Story!.Recovery!.Targets[2]=null!);Complete(party,true);
        Check(party.State.Party.All(p=>p.Hp==p.MaxHp&&p.Ki==p.MaxKi)&&Stats(party)==partyStats&&Json(party.State.StoredParty)==savedStored&&party.State.Inventory.Count==1,"One Shenron heals every physical lane;stored roster,stats/status andstock remainder retained");
        Check(party.State.Party.Select(p=>p.ToRecord(data).SlotFlags).SequenceEqual(frozen),"Shenron HP restoration does not turn occupied actors ready");File.WriteAllText(PcCapturePaths.State(content,output,"field-recovery-party-outcome"),party.Save());
        var occupiedXp=party.State.Party[1].Experience;Step(party,g=>g.BeginBattle(74));Check(!party.PlanningPlayers.Contains(1)&&!party.PlanningPlayers.Contains(2)&&!party.PlanningPlayers.Contains(3),"Healed occupied/guest lanes cannot receive battle orders");
        party.State.Inventory.Insert(0,new(5,0));Check(!party.BattleItemTargets(0).Contains(1),"Healed occupied actors remain excluded from battle item targets");party.State.Inventory.RemoveAt(0);
        foreach(var foe in party.State.Battle!.Enemies){foe.Hp=1;foe.Bp=1;foe.Ki=0;}party.State.Hand[0]=new(8,8,0);while(party.State.Phase==PcPhase.Battle){Check(++rounds<20,"Post-recovery battle finishes");var target=party.State.Battle!.Enemies.FindIndex(e=>e.Hp>0&&!e.Unavailable);Step(party,g=>g.CommitRound([new(0,0,0,target)]));while(party.State.Battle!.EventCursor<party.State.Battle.Events.Count)Step(party,g=>g.AdvanceEvent());}Check(party.State.Phase==PcPhase.Victory,"Actual small-foe native combat after field recovery");Step(party,g=>PcBattleDropChecks.FinishVictory(g));Check(party.State.Party[1].Experience==occupiedXp,"Restored HP does not award victory XP to an occupied record");File.WriteAllText(PcCapturePaths.State(content,output,"field-recovery-battle-outcome"),party.Save());
        var piccolo=PcSession.Restore(content,File.ReadAllText(PcCapturePaths.State(content,output,"first-frieza-0-piccolo-field")));piccolo.State.Party[0].Hp=1;piccolo.State.Inventory=[new(0,0)];CompleteAfterStart(piccolo);Check(piccolo.State.FirstFriezaField is{Arrived:true}&&piccolo.CanOpenFieldItems,"Retained Piccolo free-field provenance survives recovery menu");
        return [$"Independent field recovery: {cases} physical-target/card/HP components,{arithmetic} original recovery-step comparisons,{ticks} native ticks,{guards} malformed/refused guards and{futures} exact saved futures;Shenron full physical party,occupied/guest lanes,retained Piccolo field and{rounds} actual small-foe battle rounds/return pass. No field critical gains,ROM/core,player-file changes or earned full-campaign claim."];
    }
}
