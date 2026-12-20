using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeCore.Battle;

internal static class PcFinalGokuTimingChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string retained,string output,bool baseline)
    {
        var checks=0;var futures=0;var rounds=0;var source=0;var guards=0;
        void Check(bool yes,string why){checks++;if(!yes)throw new Exception(why);}
        void Step(PcSession s,Action<PcSession> action)
        {var save=s.Save();var copy=PcSession.Restore(content,save);Check(copy.Save()==save,"Canonical final timing save");action(s);action(copy);Check(s.Save()==copy.Save(),"Exact final timing saved future");_=PcSession.Restore(content,s.Save());futures++;}
        void Drain(PcSession s)
        {while(s.State.Battle is{} b&&b.EventCursor<b.Events.Count)Step(s,x=>x.AdvanceEvent());}
        void Reject(PcSession s,Action<PcSave> edit)
        {var d=JsonSerializer.Deserialize<PcSave>(s.Save())!;edit(d);try{PcSession.Restore(content,JsonSerializer.Serialize(d));}catch(InvalidDataException){guards++;return;}throw new Exception("Malformed KO mask accepted.");}
        var bytes=File.ReadAllBytes(retained);var root=PcSession.Restore(content,System.Text.Encoding.UTF8.GetString(bytes));
        var gi=root.State.Party.FindIndex(p=>p.Curve==0);var ai=root.State.Party.FindIndex(p=>p.Curve is not(0 or 1));
        Check(gi>=0&&ai>=0&&root.State.Story?.FinalFrieza is{Phase:PcFinalFriezaPhase.Battle,Transformed:false}&&root.State.Battle!.EventCursor==root.State.Battle.Events.Count,"Retained final-battle planning owner");
        PcSession Fixture(byte? mask=0,bool casualty=true)
        {
            var s=PcSession.Restore(content,root.Save());s.State.TestAssisted=true;s.State.Story!.FinalFrieza!.KnockoutMask=mask;
            if(casualty){s.State.Party[ai].Hp=0;s.State.Party[ai].BodyFlags=128;}
            return s;
        }
        void Round(PcSession s,bool goku)
        {
            var p=goku?gi:s.PlanningPlayers.First(i=>i!=gi);s.State.Hand[0]=new(goku?(byte)8:(byte)1,8,goku?(byte)5:(byte)0);
            Step(s,x=>x.CommitRound([new(p,0,goku?1:0,0)]));rounds++;
        }
        var absent=Fixture(null);Round(absent,false);
        if(baseline)
        {Check(absent.State.Story!.FinalFrieza!.Transformed,"Old source prematurely transforms without Goku order");return ["Premature request baseline reproduced."];}
        Check(!absent.State.Story!.FinalFrieza!.Transformed&&!absent.State.Battle!.Events.Any(e=>e.Kind==PcBattleEventKind.SuperSaiyan),"No Goku order cannot request transformation during another turn");Drain(absent);
        var expectedMask=absent.State.Party.Where(p=>p.Hp==0).Aggregate((byte)0,(mask,p)=>(byte)(mask|PcFinalGokuForm.KnockoutBit((byte)p.Id)));
        Check(absent.State.Story!.FinalFrieza!.KnockoutMask==expectedMask,"Legacy known and newly earned KOs both enter pending mask");
        Check(absent.State.Battle!.Events.Any(e=>e.EnemyActor&&e.Ko)&&expectedMask!=PcFinalGokuForm.KnockoutBit((byte)absent.State.Party[ai].Id),"Actual enemy KO records a new source bit without any Goku order");
        var earnedKo=Fixture(0,false);Round(earnedKo,false);Drain(earnedKo);
        Check(earnedKo.State.Phase==PcPhase.Battle&&earnedKo.State.Story!.FinalFrieza!.KnockoutMask is >0&&!earnedKo.State.Story.FinalFrieza.Transformed,"Actual enemy KO leaves a saved pending request for Goku's next ordered round");
        File.WriteAllText(PcCapturePaths.State(content,output,"final-goku-pending-actual-ko"),earnedKo.Save());
        Round(earnedKo,true);Check(earnedKo.State.Story!.FinalFrieza!.Transformed&&earnedKo.State.Party[gi].Id==59,"Actual previous-round KO triggers on Goku's next selection without a supplied mask");Drain(earnedKo);
        var noDeath=Fixture();Round(noDeath,true);Check(!noDeath.State.Story!.FinalFrieza!.Transformed,"A fixture KO predating this battle mask cannot transform Goku");Drain(noDeath);
        foreach(var actor in content.Data.Actors)
        {
            Check(PcFinalGokuForm.KnockoutBit((byte)actor.Id)==PcFinalGokuReference.KnockoutBit(rom,(byte)actor.Id),"Source KO bit for actor"+actor.Id);source++;
            foreach(var encounter in new[]{85,86,110})foreach(byte level in new byte[]{46,47,48})foreach(byte favorite in new byte[]{1,6})foreach(byte mask in new byte[]{0,1,64})
            {
                var record=new BattleRecord{CardId=(byte)actor.Id,Level=level,FavoriteCardStyle=favorite};
                Check(PcFinalGokuForm.Requests(record,encounter,mask)==PcFinalGokuReference.Request(rom,record,encounter,mask),$"Original selected request {actor.Id}/{encounter}/{level}/{favorite}/{mask}");source++;
            }
        }
        var bit=PcFinalGokuForm.KnockoutBit((byte)root.State.Party[ai].Id);
        foreach(var form in new[]{57,58})foreach(var status in new byte[]{0,130})
        {
            var s=Fixture(bit);s.State.Party[gi].Id=form;s.State.Party[gi].Status=status;s.State.Party[gi].BattleRage=8;var xp=s.State.Party[gi].Experience;var hand=s.State.Hand.ToArray();var money=s.State.Zeni;
            Round(s,true);var g=s.State.Party[gi];var b=s.State.Battle!;
            Check(s.State.Story!.FinalFrieza!.Transformed&&g is{Id:59,Level:48,MaxHp:800,MaxKi:189,Bp:4999999},"Goku's own selected turn grants absolute Super Saiyan row");
            Check(s.State.Story.FinalFrieza.KnockoutMask==0&&b.SuperSaiyanVisuals!.Single().Value==new PcSuperSaiyanVisual(form,bit),"Source captions consume KO bits and retain the actual pre-change display form/mask");
            Check(g.BattleRage==12&&g.ToRecord(content.Data).PriorityValue==12&&PcSession.Restore(content,s.Save()).State.Party[gi].BattleRage==12,"Super Saiyan replaces retained priority and preserves it through save/load");
            Check(g.Experience==xp&&g.BattlePowerBackup==4999999&&g.Kaioken is null&&g.PowerCard is null&&b.SpiritBomb is null,"XP retained; charging and old boosts released");
            Check(g.Ki==189&&g.Status==(status==0?0:129),"Transformation consumes no skill Ki and retains source status decrement");
            Check(b.Events.Count(e=>e.Kind==PcBattleEventKind.SuperSaiyan)==1&&!b.Events.Any(e=>!e.EnemyActor&&e.Actor==gi&&e.Kind is PcBattleEventKind.Damage or PcBattleEventKind.StatusSkipped),"Transformation replaces Goku's order before its damage/status action");
            Check(s.State.Hand.Take(4).SequenceEqual(hand.Skip(1))&&s.State.Zeni==money,"Only the assigned card is consumed");
            File.WriteAllText(PcCapturePaths.State(content,output,"final-goku-transform-"+form+"-status"+status),s.Save());
            var eventKey=b.SuperSaiyanVisuals!.Single().Key;
            Reject(s,x=>x.Battle!.SuperSaiyanVisuals![eventKey]=new(98,bit));
            Reject(s,x=>x.Battle!.SuperSaiyanVisuals![eventKey]=new(form,0));
            Reject(s,x=>x.Battle!.SuperSaiyanVisuals![int.MaxValue]=new(form,bit));
            Drain(s);Check(s.State.Phase==PcPhase.Battle,"Transformed round returns to live planning");
            Round(s,true);Check(!s.State.Battle!.Events.Any(e=>e.Kind==PcBattleEventKind.SuperSaiyan),"Transformed Goku never repeats request");Drain(s);
            Reject(s,x=>x.Story!.FinalFrieza!.KnockoutMask=128);
        }
        // A source request and its later callback are distinct. Restoring a
        // casualty before Goku acts retains the request but refuses the stat
        // grant when the original starting ready count is restored.
        var revived=Fixture(bit,false);revived.State.Battle!.Enemies[0].Status=255;var untransformedKi=revived.State.Party[gi].Ki;Round(revived,true);
        Check(!revived.State.Story!.FinalFrieza!.Transformed&&revived.State.Party[gi].Id!=59&&revived.State.Battle!.Events.Any(e=>e.Kind==PcBattleEventKind.SuperSaiyan),"Revived full party keeps request separate from source stat callback");Check(revived.State.Party[gi].Ki==untransformedKi,"Replaced Kamehameha does not debit Ki even when stat grant is refused");Check(revived.State.Story!.FinalFrieza!.KnockoutMask==0,"Refused stat grant still consumes source death captions");Drain(revived);
        Round(revived,true);Check(!revived.State.Battle!.Events.Any(e=>e.Kind==PcBattleEventKind.SuperSaiyan)&&revived.State.Party[gi].Ki<untransformedKi,"Revived party does not replay the consumed request;next paid attack executes normally");Drain(revived);
        Check(bytes.SequenceEqual(File.ReadAllBytes(retained)),"Retained checkpoint remains read-only");
        return [$"Final Goku timing: {checks} checks,{source} unchanged original controller/KO cases,{rounds} controlled rounds,{futures} exact saved futures,{guards} malformed refusals. Non-Goku turns do not transform Goku; own turn replaces its attack,retains Ki/XP and handles source status decrement. Legacy mask,actual57/58 display capture and once-consumed revived-party request/callback split pass.","Controlled KO/mask fixtures are not earned campaign evidence. Full Super Saiyan movie/audio and complete campaign remain unfinished."];
    }
}
