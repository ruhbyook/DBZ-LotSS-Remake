using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

internal static class PcFinalBodySceneChecks
{
    internal static object Run(PcContent content,string transformedFixture,string report,bool baseline=false)
    {
        var digest=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(transformedFixture)));
        var game=PcSession.Restore(content,File.ReadAllText(transformedFixture));
        var checks=0;var futures=0;var guards=0;
        void Check(bool ok,string reason){checks++;if(!ok)throw new InvalidOperationException(reason);}
        void Drain(PcSession s)
        {
            for(var i=0;s.State.Battle is{} b&&b.EventCursor<b.Events.Count;i++)
            {
                Check(i<20000,"Bounded native Body Change playback");
                if(s.SuperSaiyanNeedsConfirmation)s.ConfirmSuperSaiyanCaption();
                else if(s.BattlePresentationActive)s.TickBattlePresentation();
                else s.AdvanceEvent();
            }
        }
        void Canonical(PcSession s)
        {var save=s.Save();Check(PcSession.Restore(content,save).Save()==save,"Final physical-body save is canonical");futures++;}
        void Reject(PcSession s,Action<PcSave> edit)
        {
            var state=JsonSerializer.Deserialize<PcSave>(s.Save())!;edit(state);
            try{PcSession.Restore(content,JsonSerializer.Serialize(state));}
            catch(InvalidDataException){guards++;return;}
            throw new InvalidOperationException("Malformed final transformation history accepted");
        }
        Drain(game);
        Check(game.State.Story?.FinalFrieza is{Phase:PcFinalFriezaPhase.Battle,Transformed:true},"Retained transformed final-Frieza component");
        var goku=game.State.Party.FindIndex(p=>(p.RosterIdentity??p.Curve)==0);
        var captain=game.State.Party.FindIndex(p=>(p.RosterIdentity??p.Curve)!=0&&p.Id!=74);
        Check(goku>=0&&captain>=0,"Saved final roster has Goku and a retained-Ginyu component slot");
        Reject(game,s=>s.Story!.FinalFrieza!.Transformed=false);
        Reject(game,s=>s.Party[goku].Level=47);
        Reject(game,s=>s.Party[goku].Id=49);
        // Private stat/identity fixture: exercise two real native casts without
        // replaying a campaign or claiming this setup was earned by the player.
        game.State.TestAssisted=true;game.State.Inventory.RemoveAll(i=>i.Id==24);
        foreach(var p in game.State.Party)
        {p.Hp=p.MaxHp=60000;p.Ki=p.MaxKi=250;p.Bp=1;p.Status=0x81;p.Unavailable=false;if(p.BodyFlags is{} flags)p.BodyFlags=(byte)(flags|0xC0);}
        var caster=game.State.Party[captain];caster.Id=49;caster.Bp=0x700000;caster.Status=0;
        var enemy=game.State.Battle!.Enemies.Single();enemy.Hp=enemy.MaxHp=60000;enemy.Ki=0;enemy.Bp=1;enemy.Status=0x81;enemy.Style=0;
        game.State.Hand[0]=new(8,8,5);Canonical(game);
        game.CommitRound([new(captain,0,4,0)]);Drain(game);
        Check(game.State.Battle!.Events.Any(e=>!e.EnemyActor&&e.Kind==PcBattleEventKind.BodySwitch&&!e.Missed)&&game.State.Battle.Enemies[0].Id==49,"Retained Ginyu's actual first cast gives the enemy a Ginyu body");
        Canonical(game);
        Reject(game,s=>s.Story!.FinalFrieza!.Transformed=false);
        Reject(game,s=>s.Party[goku].Level=47);
        foreach(var p in game.State.Party){p.Hp=p.MaxHp=60000;p.Bp=1;p.Status=0x81;}
        enemy=game.State.Battle.Enemies[0];enemy.Hp=enemy.MaxHp/2;enemy.Ki=enemy.MaxKi=250;enemy.Bp=0x700000;enemy.Status=0;enemy.Style=5;enemy.Attack=9;enemy.Defense=8;
        game.State.Hand[0]=new(8,8,0);Canonical(game);
        // Only Goku receives an order, so source target eligibility (Control
        // >=80h) must select him rather than an uncommanded spare record.
        game.CommitRound([new(goku,0,0,0)]);
        Check(game.State.Battle!.Events.Any(e=>e.EnemyActor&&e.Kind==PcBattleEventKind.BodySwitch&&!e.Missed&&e.Target==goku),"Original enemy targeting permits a real Body Change against Super Saiyan Goku");
        Check(game.State.Story!.FinalFrieza!.Transformed&&game.State.Party[goku].Id==49&&game.State.Party[goku].BodyChangeOrigin==59,"Historical transformation survives a changed physical Goku body");
        var swapped=game.Save();File.WriteAllText(report+".swapped.pcsave.json",swapped);
        string? refusal=null;try{Canonical(game);}catch(InvalidDataException ex){refusal=ex.Message;}
        if(!baseline)
        {
            Check(refusal is null,"Legitimate post-transformation Body Change must restore: "+refusal);
            Reject(game,s=>s.Party[goku].BodyChangeOrigin=null);
            Reject(game,s=>s.Battle!.BodyChange=null);
            Reject(game,s=>s.Battle!.BodyChange!.Player=99);
            Reject(game,s=>s.Battle!.Enemies[0].BodyChangeOrigin=0);
            var copy=PcSession.Restore(content,swapped);Drain(game);Drain(copy);Check(game.Save()==copy.Save(),"Saved final Body Change playback continues identically");Canonical(game);
            // The ordinary whole-record reorder leaves the source's scratch
            // binding at its physical slot. Move Goku away from that slot so
            // the later KO restoration retains his borrowed body.
            var order=Enumerable.Range(0,game.State.Party.Count).ToArray();(order[goku],order[captain])=(order[captain],order[goku]);
            game.ReorderParty(order);Canonical(game);
            var retainedGoku=game.State.Party.FindIndex(p=>(p.RosterIdentity??p.Curve)==0);
            foreach(var p in game.State.Party){p.Hp=p.MaxHp;p.Bp=1;p.Status=0x81;}
            game.State.Party[retainedGoku].Bp=0x700000;game.State.Party[retainedGoku].Status=0;
            enemy=game.State.Battle!.Enemies[0];enemy.Hp=1;enemy.Bp=1;enemy.Status=0x81;enemy.Ki=0;enemy.Style=0;
            game.State.Hand[0]=new(8,8,0);game.CommitRound([new(retainedGoku,0,0,0)]);Drain(game);
            Check(game.State.Phase==PcPhase.Victory&&game.State.Party[retainedGoku].Id==49,"Real KO retains the changed Goku body after source physical-slot ordering");Canonical(game);
            game.CompleteVictory();
            for(var i=0;game.State.Dialogue is not null;i++){Check(i<16,"Final reward receipt completes");game.AdvanceDialogue();Canonical(game);}
            Check(game.State.Story!.FinalFrieza is{Phase:PcFinalFriezaPhase.EndingRequest,Transformed:true,Rewarded:true},"Final reward keeps historical transformation independently of current body");Canonical(game);
            game.TickStory();Check(game.ActiveEnding is not null,"Retained physical Goku body enters the native first ending");Canonical(game);
            for(var i=0;i<16;i++){game.TickStory();Canonical(game);}
            Reject(game,s=>s.Party[retainedGoku].BodyChangeOrigin=null);
            File.WriteAllText(report+".ending.pcsave.json",game.Save());
        }
        Check(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(transformedFixture)))==digest,"Retained input is read-only");
        var result=new{Passed=refusal is null,Baseline=baseline,Checks=checks,SavedFutures=futures,MalformedStatesRejected=guards,RestoreRefusal=refusal,NativeBodyChangeCasts=2,SuperSaiyanTargetPermitted=true,AssistedFixture=true,CampaignComplete=false,OriginalCpuExecuted=false,PlayerFilesTouched=false,GameWindowOpened=false,AudioDeviceOpened=false,HumanKiSessionsUsed=0};
        File.WriteAllText(report,JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true}));return result;
    }
}
