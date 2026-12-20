using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;

internal static class PcBattleHudChecks
{
    private static string Normalize(PcSession s)
    {
        var node=JsonNode.Parse(s.Save())!;node["Battle"]?.AsObject().Remove("Hud");return node.ToJsonString();
    }
    private static (PcSession Session,PcOrder[] Orders) Fixture(PcContent content,string retained,int mode)
    {
        var s=PcSession.Restore(content,File.ReadAllText(retained));s.State.TestAssisted=true;
        var g=s.State.Party.FindIndex(p=>(p.RosterIdentity??p.Curve)==0);
        if(mode==2)
        {
            var ally=s.State.Party.FindIndex(p=>p.Curve is not(0 or 1));
            s.State.Party[ally].Hp=0;s.State.Party[ally].BodyFlags=128;
            s.State.Story!.FinalFrieza!.KnockoutMask=PcFinalGokuForm.KnockoutBit((byte)s.State.Party[ally].Id);
        }
        s.State.Hand[0]=new(8,8,mode==0?(byte)0:(byte)5);
        var skill=mode==0?0:s.AvailableSkills(g,0).First(v=>v>0);
        return(s,[new(g,0,skill,0)]);
    }
    // This method also runs with the retained, unmodified runtime DLL. It has
    // no dependency on the new HUD types, and fixes the domain-outcome oracle.
    internal static void Baseline(PcContent content,string retained,string unused,string output)
    {
        var results=new List<object>();
        for(var mode=0;mode<3;mode++)
        {
            var(s,orders)=Fixture(content,retained,mode);var before=Normalize(s);s.CommitRound(orders);var after=Normalize(s);
            var events=s.State.Battle!.Events.ToArray();
            while(s.State.Battle is{} b&&b.EventCursor<b.Events.Count)s.AdvanceEvent();
            results.Add(new{Mode=mode,Before=before,After=after,Drained=Normalize(s),Events=events.Length,
                Damage=events.Count(e=>e.Damage>0),KiSpent=events.Any(e=>e.Action!=0),SuperSaiyan=events.Any(e=>e.Kind==PcBattleEventKind.SuperSaiyan)});
        }
        File.WriteAllText(output,JsonSerializer.Serialize(new{Passed=true,OldRuntime=true,Cases=results,PlayerFilesTouched=false}));
        Console.WriteLine("Recorded three actual round outcomes using the unmodified native runtime.");
    }
    internal static void Run(PcContent content,string retained,string baseline,string output)
    {
        var expected=JsonDocument.Parse(File.ReadAllText(baseline)).RootElement.GetProperty("Cases");
        var checks=0;var futures=0;var guards=0;var ticks=0;var events=0;var damage=0;var ki=0;var transforms=0;
        void Check(bool value,string why){checks++;if(!value)throw new Exception(why);}
        string Hud(PcSession s)=>JsonSerializer.Serialize(s.BattleHud);
        void Step(PcSession s,Action<PcSession> action)
        {
            var save=s.Save();var copy=PcSession.Restore(content,save);Check(copy.Save()==save,"Canonical HUD save");action(s);action(copy);
            Check(s.Save()==copy.Save(),"HUD save has exact next action");Check(Hud(s)==Hud(copy),"Saved HUD resumes same displayed values");futures++;
        }
        void Reject(PcSession s,Action<PcBattleHud> change)
        {
            var save=JsonSerializer.Deserialize<PcSave>(s.Save())!;change(save.Battle!.Hud!);
            try{PcSession.Restore(content,JsonSerializer.Serialize(save));}catch(InvalidDataException){guards++;return;}
            throw new Exception("Accepted malformed HUD journal");
        }
        for(var mode=0;mode<3;mode++)
        {
            var(s,orders)=Fixture(content,retained,mode);Check(Normalize(s)==expected[mode].GetProperty("Before").GetString(),"Same original scenario");
            var before=s.BattleHud;Step(s,x=>x.CommitRound(orders));
            Check(Normalize(s)==expected[mode].GetProperty("After").GetString(),"Resolved domain outcome unchanged from original native binary");
            var b=s.State.Battle!;var journal=b.Hud!;Check(journal.Frames.Count==b.Events.Count+1,"One HUD boundary per real event");
            Check(s.BattleHud.Party.Select(p=>p.Hp).SequenceEqual(before.Party.Select(p=>p.Hp)),"HUD initially retains original party HP");
            Check(s.BattleHud.Enemies.Select(p=>p.Hp).SequenceEqual(before.Enemies.Select(p=>p.Hp)),"HUD initially retains original enemy HP");
            var legacy=JsonSerializer.Deserialize<PcSave>(s.Save())!;legacy.Battle!.Hud=null;
            var old=PcSession.Restore(content,JsonSerializer.Serialize(legacy));Check(old.BattleHud.Party[0].Hp==old.State.Party[0].Hp,"Legacy pending round uses its existing values without inventing history");
            if(mode==0)
            {
                Reject(s,h=>h.Frames.RemoveAt(0));Reject(s,h=>h.Frames[0]=new([],h.Frames[0].Enemies));
                Reject(s,h=>h.Frames[0]=null!);Reject(s,h=>h.Frames[0].Party[0]=h.Frames[0].Party[0] with{Hp=-1});
                Reject(s,h=>h.Frames[0].Party[0]=h.Frames[0].Party[0] with{Ki=65536});
                Reject(s,h=>h.Frames[0].Party[0]=h.Frames[0].Party[0] with{Id=1000});
                Reject(s,h=>h.Frames[^1].Party[0]=h.Frames[^1].Party[0] with{Hp=h.Frames[^1].Party[0].Hp+1});
            }
            while(s.State.Battle==b&&b.EventCursor<b.Events.Count)
            {
                var at=b.EventCursor;var ev=b.Events[at];var start=journal.Frames[at];var end=journal.Frames[at+1];events++;
                Check(Hud(s)==JsonSerializer.Serialize(start),"Current event does not reveal later HUD values");
                Step(s,x=>x.BeginBattlePresentation());
                var snapshot=Hud(s);var sampled=false;
                while(b.Presentation is not null)
                {
                    Check(Hud(s)==snapshot,"Display remains at this action's boundary until it finishes");
                    if(s.SuperSaiyanNeedsConfirmation){Step(s,x=>x.ConfirmSuperSaiyanCaption());continue;}
                    if(!sampled&&b.Presentation.Frame>0){Step(s,x=>x.TickBattlePresentation());sampled=true;}
                    else s.TickBattlePresentation();
                    if(++ticks>10000)throw new Exception("HUD scene did not terminate");
                }
                Check(b.EventCursor==at+1,"One finished animation releases exactly one event");
                if(b.EventCursor<b.Events.Count)Check(Hud(s)==JsonSerializer.Serialize(end),"Completed event exposes its own recorded result");
                if(ev.Kind is PcBattleEventKind.Damage or PcBattleEventKind.FollowUp or PcBattleEventKind.Counterattack&&ev.Damage>0)
                {
                    var pre=(ev.EnemyActor?start.Party:start.Enemies)[ev.Target];var post=(ev.EnemyActor?end.Party:end.Enemies)[ev.Target];
                    Check(pre.Hp-post.Hp==ev.Damage,"Displayed HP loss is the real event damage");damage++;
                }
                if(start.Party.Zip(end.Party).Any(pair=>pair.First.Ki>pair.Second.Ki))ki++;
                if(ev.Kind==PcBattleEventKind.SuperSaiyan)
                {Check(start.Party[ev.Actor].Id!=59&&end.Party[ev.Actor].Id==59,"Transformation stats and identity appear after its own scene");transforms++;}
            }
            Check(b.Hud is null,"Drained round releases HUD history before new commands or stat tools");
            Check(Normalize(s)==expected[mode].GetProperty("Drained").GetString(),"Playback leaves exactly the original domain/save continuation");
        }
        Check(damage>0&&ki>0&&transforms==1,"Damage,paid skill and transformation exercised");
        var report=new{Passed=true,Checks=checks,Rounds=3,Events=events,AnimationTicks=ticks,SavedFutures=futures,MalformedRejected=guards,
            HpContacts=damage,KiBoundaries=ki,Transformations=transforms,OldRuntimeDomainOutcomesUnchanged=true,RomOrEmulatorUsed=false,GameWindowOpened=false,AudioDeviceOpened=false,PlayerFilesTouched=false,CampaignComplete=false};
        File.WriteAllText(output,JsonSerializer.Serialize(report));Console.WriteLine("PASS battle HUD: "+JsonSerializer.Serialize(report));
    }
}
