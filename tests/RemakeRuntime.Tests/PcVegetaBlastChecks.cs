using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeDataCompiler;

internal static class PcVegetaBlastChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string retained,string output,bool baseline)
    {
        var checks=0;var futures=0;var casts=0;var refusals=0;var sourceCases=0;
        void Check(bool yes,string why){checks++;if(!yes)throw new InvalidOperationException(why);}
        void Step(PcSession s,Action<PcSession> action)
        {var saved=s.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Canonical blast save");action(s);action(copy);Check(s.Save()==copy.Save(),"Exact blast saved future");_=PcSession.Restore(content,s.Save());futures++;}
        void Refuse(PcSession s,PcOrder order)
        {var saved=s.Save();try{s.CommitRound([order]);}catch(ArgumentException){Check(s.Save()==saved,"Rejected blast doesnot spend any state");refusals++;return;}throw new InvalidOperationException("Invalid blast order accepted");}
        var data=content.Data;var header=rom.Length%32768==512?512:0;
        foreach(var id in new[]{15,74,75,80})
        {
            var pp=header+0x137D2+id*2;var ptr=rom[pp]|rom[pp+1]<<8;var at=header+0x10000+ptr-0x8000;var count=rom[at];
            Check(count==data.Actor(id).Skills.Length,"Original counted Vegeta list retained");
            for(byte attack=1;attack<=8;attack++)
            {
                var a=data.ResolveAction(id,5,attack);
                Check(rom[at+1+5]==28&&a.ActionId==28&&a.SelectorKey==28&&a.Metadata==rom[at+1+count+5]&&a.Scale==rom[at+1+2*count+2*5]&&a.KiCost==rom[header+0x1884B+28],"Original Vegeta slot5 selector/side-data/cost");sourceCases++;
            }
        }
        PcSession Fixture(int targets=3,int ki=80,byte style=5)
        {
            var s=PcSession.New(content,skipOpening:true);s.State.TestAssisted=true;s.State.Ticks=1;s.State.Party=[PcFighter.Create(data,80,7,20)];
            var p=s.State.Party[0];p.Hp=p.MaxHp=60000;p.Ki=ki;p.MaxKi=100;p.Bp=1000;s.BeginBattle(74);
            s.State.Battle!.Enemies=s.State.Battle.Enemies.Take(targets).ToList();
            foreach(var e in s.State.Battle.Enemies){e.Hp=e.MaxHp=60000;e.Bp=1000;e.Ki=0;e.Style=0;e.Attack=e.Defense=1;}
            s.State.Hand[0]=new(8,8,style);return PcSession.Restore(content,s.Save());
        }
        var realBytes=File.ReadAllBytes(retained);var real=PcSession.Restore(content,System.Text.Encoding.UTF8.GetString(realBytes));var vi=real.State.Party.FindIndex(p=>p.Id==80);
        Check(vi>=0&&real.State.Phase==PcPhase.Battle&&real.PlanningPlayers.Contains(vi),"Retained actual Namek battle has commandable Vegeta");
        if(baseline)
        {Check(!real.SupportedSkills(80).Contains(5)&&!Fixture().AvailableSkills(0,0).Contains(5),"Old source hides real Vegeta's original Bakuhatsuha");return [$"Baseline reproduced missing Vegeta slot5;{sourceCases} original data cases. Not fix acceptance."];}
        Check(real.SupportedSkills(80).Contains(5),"Old retained actual battle restores Vegeta skill with no player-file write");
        Check(real.Save()==PcSession.Restore(content,real.Save()).Save(),"Retained original battle stays canonical");
        foreach(var ki in new[]{0,7,8,9,80})foreach(byte style in new byte[]{0,3,5,7})
        {
            var s=Fixture(3,ki,style);Check(s.AvailableSkills(0,0).Contains(5)==(style==5&&ki>=8),"Blast requires original Ki card and8Ki");
            if(style!=5||ki<8){Refuse(s,new(0,0,5,0));continue;}
            Check(s.SkillName(0,0,5)=="Bakuhatsuha"&&s.SkillCost(0,0,5)==8,"Menu shows original blast name/cost");
        }
        foreach(var count in new[]{1,3})foreach(var all in new[]{false,true})
        {
            if(count==1&&all)continue;var s=Fixture(count);var targets=s.BattleOrderTargets(0,0,5);
            Check(targets.Contains(PcSession.AllBattleTargets)==(count>1),"Blast offers forced all-target choice on nonfavorite Ki card");
            var resources=JsonSerializer.Serialize(new{s.State.Inventory,s.State.Zeni,s.State.StoredParty});
            File.WriteAllText(PcCapturePaths.State(content,output,$"vegeta-blast-{count}-{all}-before"),s.Save());
            Step(s,x=>x.CommitRound([new(0,0,5,all?PcSession.AllBattleTargets:0)]));casts++;
            var own=s.State.Battle!.Events.Where(e=>!e.EnemyActor&&e.Actor==0).ToArray();
            Check(own.Any(e=>e.Action==28&&e.Kind==PcBattleEventKind.Damage),"Actual player cast reaches implemented blast damage rules");
            Check(own.Where(e=>e.Kind==PcBattleEventKind.Damage).Select(e=>e.Target).SequenceEqual(Enumerable.Range(0,count)),"Original forced group marks all physical enemies even from single-target selection");
            Check(s.State.Party[0].Ki==72&&!own.Any(e=>e.Kind==PcBattleEventKind.FollowUp),"One8Ki debit andno physical follow-up");
            Check(resources==JsonSerializer.Serialize(new{s.State.Inventory,s.State.Zeni,s.State.StoredParty}),"Casting keeps inventory money stored records");
            while(s.State.Battle.EventCursor<s.State.Battle.Events.Count)Step(s,x=>x.AdvanceEvent());
            Check(s.State.Phase==PcPhase.Battle&&s.State.Battle.Round==2,"Blast returns to next playable battle round");
            File.WriteAllText(PcCapturePaths.State(content,output,$"vegeta-blast-{count}-{all}-after"),s.Save());
        }
        // Every source branch with a recipient remains covered by the retained
        // transfer suite. The reference explicitly detects its infinite scan.
        var noRecipient=0;var reference=new PcCardTransferReference(rom);
        foreach(byte clock in new byte[]{0,3,6})foreach(byte previous in new byte[]{0,128,129,130,131})foreach(byte latch in new byte[]{0,32,64,96,255})foreach(var at in new[]{0,4,8})
        {
            var records=Enumerable.Range(0,9).Select(i=>new BattleRecord{CardId=9,SlotFlags=128,Control=0,OriginalRosterIndex=(byte)i,CurrentHp=0,CardAttack=3,CardDefense=4,Mode=0}).ToArray();
            records[at]=new(){CardId=80,SlotFlags=192,Control=128,OriginalRosterIndex=7,CurrentHp=100,CurrentKi=17,CardAttack=8,CardDefense=8,Mode=5};
            var before=JsonSerializer.Serialize(records);var loops=false;try{reference.Prepare(records,clock,latch,previous);}catch(InvalidDataException e)when(e.Message.Contains("would loop indefinitely",StringComparison.Ordinal)){loops=true;}
            Check(loops,"Actual original recipient scan cannot terminate with only Vegeta eligible");
            var result=PcCardTransfer.Prepare(records,clock,latch,previous,out var persistent);
            Check(result.Mode==128&&result.Actor==at&&result.Recipient==-1&&persistent==previous&&records[at].Control==0,"Bounded PC correction returns original refusal without transfer orlatch grants");
            records[at].Control=128;Check(before==JsonSerializer.Serialize(records),"No-recipient correction changes only Vegeta order control");noRecipient++;
        }
        foreach(byte clock in new byte[]{0,3,6})
        {
            var s=Fixture();s.State.Ticks=clock;var hand=s.State.Hand.ToArray();var ki=s.State.Party[0].Ki;var money=s.State.Zeni;
            Step(s,x=>x.CommitRound([new(0,0,5,0)]));
            Check(s.State.Battle!.Events.Count(e=>e.Kind==PcBattleEventKind.CardRefused)==1&&!s.State.Battle.Events.Any(e=>!e.EnemyActor&&e.Kind==PcBattleEventKind.Damage)&&s.State.Party[0].Ki==ki,"Solo Vegeta refusal finishes without attack orKi cost");
            Check(s.State.Hand.Take(4).SequenceEqual(hand.Skip(1))&&s.State.Zeni==money,"Refusal consumes only the selected card,as existing refusal does");
            while(s.State.Battle.EventCursor<s.State.Battle.Events.Count)Step(s,x=>x.AdvanceEvent());
            Check(s.State.Phase==PcPhase.Battle&&s.State.Battle.Round==2,"Solo no-recipient refusal returns live planning");
        }
        Check(realBytes.SequenceEqual(File.ReadAllBytes(retained)),"Retained player checkpoint untouched");
        return [$"Vegeta Bakuhatsuha:{checks} checks,{sourceCases} original selector/cost cases,{noRecipient} bounded no-recipient corrections,{casts} controlled casts,{futures} exact saved futures,{refusals} atomic refusals;retained actual battle read-only. Campaign acceptance remains open."];
    }
}
