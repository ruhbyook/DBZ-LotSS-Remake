using System.Text.Json;
using DbzLotss.RemakeRuntime;

internal static class PcSaiyanChecks
{
    internal static string[] Run(PcContent content)
    {
        var futures=0;var routes=0;var data=content.Data;
        void Check(bool ok,string name){if(!ok)throw new InvalidOperationException(name);}
        void Step(PcSession g,Action<PcSession> action)
        {var saved=g.Save();var other=PcSession.Restore(content,saved);Check(saved==other.Save(),"Saiyan canonical save");action(g);action(other);Check(g.Save()==other.Save(),"Saiyan saved future");futures++;}
        void Reject(Action action,string name){try{action();}catch(Exception e)when(e is InvalidDataException or InvalidOperationException or ArgumentException){return;}throw new InvalidOperationException("Accepted "+name);}
        PcSession Fixture()
        {
            var g=PcSession.New(content,skipOpening:true);g.State.Map=5;g.State.X=1312;g.State.Y=1178;g.State.Facing=1;g.State.WorldPlayerGroup=2;
            g.State.Party=[PcFighter.Create(data,9,1,9),PcFighter.Create(data,1,2,8)];
            foreach(var p in g.State.Party){p.Hp-=7;p.Ki=1;}
            g.State.StoredParty=g.State.Party.Select(Clone).ToList();g.State.StoredParty.Add(PcFighter.Create(data,0x39,0,9));
            foreach(var curve in new[]{3,5,4,6})g.State.StoredParty.Add(PcFighter.Create(data,data.EarthReturn.HumanActors[curve-3],curve,9));
            g.State.StoryFlags.Add("chapter:saiyan-earth");foreach(var id in new[]{9,10,25,26,27,28,208})g.State.StoryFlags.Add($"quest:{id}");
            return g;
        }
        void Dialogue(PcSession g){for(var i=0;g.State.Dialogue is not null&&i<24;i++)Step(g,x=>x.AdvanceDialogue());Check(g.State.Dialogue is null,"Saiyan dialogue releases");}
        void Ticks(PcSession g){for(var i=0;g.StoryNeedsTicks&&g.State.Story?.Saiyan?.Phase is not(PcSaiyanPhase.ArrivalBoundary or PcSaiyanPhase.NappaBoundary)&&i<32;i++)Step(g,x=>x.TickStory());Check(!g.StoryNeedsTicks||g.State.Story?.Saiyan?.Phase is PcSaiyanPhase.ArrivalBoundary or PcSaiyanPhase.NappaBoundary,"Saiyan wait releases");}
        // Explicit assisted result fixtures isolate both source return paths.
        // They do not establish earned victories or full Nappa combat fidelity.
        void Result(PcSession g,bool won)
        {
            g.State.Battle!.Events.Clear();g.State.Battle.PhysicalVisuals=null;g.State.Battle.EventCursor=0;
            if(won){foreach(var e in g.State.Battle.Enemies)e.Hp=0;g.State.Phase=PcPhase.Victory;Step(g,x=>PcBattleDropChecks.FinishVictory(x));}
            else {foreach(var p in g.State.Party)p.Hp=0;g.State.Phase=PcPhase.Defeat;Check(g.CanReturnFromSaiyanContactLoss,"Scripted contact loss continues");Step(g,x=>x.CompleteSaiyanContactLoss());}
        }
        foreach(var alternate in new[]{false,true})foreach(var mask in Enumerable.Range(0,16))foreach(var won in new[]{false,true})
        {
            var g=Fixture();var bank=alternate?25:16;
            if(alternate)g.State.StoryFlags.Add("quest:35");
            for(var bit=0;bit<4;bit++){g.State.StoryFlags.Remove($"quest:{bank+bit}");if((mask&(1<<bit))!=0)g.State.StoryFlags.Add($"quest:{bank+bit}");}
            // Alternate eligibility uses flag29; reserve selection uses flag35.
            if(alternate)g.State.StoryFlags.Add("quest:29");
            var original=JsonSerializer.Serialize(g.State.Party);var oldGoku=JsonSerializer.Serialize(g.State.StoredParty.Single(p=>p.Curve==0));
            g.State.PendingFieldScript=73;Step(g,x=>Check(x.ContinuePendingStory(),"Contact script73 starts"));
            if(mask==15)
            {Check(g.State.Story!.Saiyan!.Phase==PcSaiyanPhase.Introduction&&g.State.Dialogue?.Script==146&&g.QuestFlag(24),"All-ready jumps directly to script17");}
            else
            {
                var expected=new[]{3,5,4,6}.Where((_,i)=>(mask&(1<<i))==0).ToArray();
                Check(g.State.Battle?.Encounter==20&&g.State.Party.Select(p=>p.Curve!.Value).SequenceEqual(expected),"Missing recruits enter Nappa in source order");
                Check(g.QuestFlag(30)&&new[]{25,26,27,28}.All(g.QuestFlag)&&g.QuestFlag(208),"Contact source flags/extended flags");
                Result(g,won);Check(g.State.Story!.RemainingTicks==16&&g.State.Party.All(p=>expected.Contains(p.Curve!.Value)),"Reserves remain until source return wait completes");
                if(!won)Check(g.State.Party.Count==0,"All KO reserves compact to zero before original party restoration");
                Ticks(g);Check(JsonSerializer.Serialize(g.State.Party)==original,"Original wounded party restored after16 without heal");
                Check(g.State.StoredParty.Where(p=>expected.Contains(p.Curve!.Value)).All(p=>p.Unavailable||p.Hp==0),"Every selected reserve retains source removal marker");
                Check(g.State.Dialogue?.Script==345,"Incomplete-assembly source introduction");
            }
            Check(JsonSerializer.Serialize(g.State.StoredParty.Single(p=>p.Curve==0))==oldGoku,"Stored earned Goku preserved");
            Dialogue(g);Check(g.State.Battle?.Encounter==18&&g.State.Story!.Saiyan!.SourceStage==1,"Source solo Saibaman encounter");routes++;
        }
        foreach(var arrivalFlag in new[]{-1,0,1,2})
        {
            var g=Fixture();foreach(var id in new[]{16,17,18,19})g.State.StoryFlags.Add($"quest:{id}");
            if(arrivalFlag>=0)g.State.StoryFlags.Add($"quest:{arrivalFlag}");
            // Actual movement collision, not direct story invocation.
            for(var move=0;g.State.Story is null&&move<24;move++)Step(g,x=>x.Move(0,-1));Check(g.State.Story?.Stage==PcStoryStage.SaiyanCampaign,"Actual map5 NPC contact starts story");Dialogue(g);
            Result(g,true);
            if(arrivalFlag==0)Check(g.State.Story!.Saiyan!.Phase==PcSaiyanPhase.ArrivalBoundary&&g.State.Story.Saiyan.SourceStage==2,"Early Goku branch retained at stage2");
            else
            {
                if(arrivalFlag!=1){Check(g.State.Battle?.Encounter==19&&g.State.Battle.Enemies.Count==5,"Actual five-Saibaman group");Result(g,true);}
                Ticks(g);Check(g.State.Story!.Saiyan!.Phase==(arrivalFlag<0?PcSaiyanPhase.NappaBoundary:PcSaiyanPhase.ArrivalBoundary)&&g.State.Story.Saiyan.SourceStage==4,"Source stage4/arrival branches");
            }
            var saved=g.Save();Reject(()=>g.BeginBattle(20),"bypassing retained Saiyan continuation");Check(g.Save()==saved,"Boundary guard is atomic");
        }
        // Real combat verifies the original low-byte threshold and unconditional
        // self-KO separately from the assisted story-result fixtures above.
        foreach(var hp in new[]{19,20,275,276})
        {
            var g=PcSession.New(content,seed:0x3471,skipOpening:true);g.State.Party=[PcFighter.Create(data,0,0,1)];
            g.State.Party[0].Hp=g.State.Party[0].MaxHp=30000;g.State.Party[0].Bp=1;g.State.Hand[0]=new(1,8,0);
            g.BeginBattle(18);var e=g.State.Battle!.Enemies.Single();e.Hp=hp;e.MaxHp=60000;e.Bp=100000;e.Attack=8;e.Defense=8;e.Style=5;
            Step(g,x=>x.CommitRound([new(0,0,0,0)]));
            var explode=(hp&255)<20;Check(g.State.Battle.Events.Any(e=>e.Kind==PcBattleEventKind.SelfDestruct)==explode,"Saibaman own low-byte self-destruction gate");
            if(explode)Check(g.State.Battle.Enemies.Single().Hp==0,"Self-destruct removes actor independently of target damage");
        }
        var skipped=PcSession.New(content,skipOpening:true);skipped.State.Party=[PcFighter.Create(data,0,0,1)];
        skipped.State.Party[0].Hp=skipped.State.Party[0].MaxHp=30000;skipped.State.Party[0].Bp=1;skipped.State.Hand[0]=new(1,8,0);
        skipped.BeginBattle(18);var sleeping=skipped.State.Battle!.Enemies.Single();sleeping.Hp=19;sleeping.MaxHp=60000;sleeping.Bp=100000;
        sleeping.Attack=8;sleeping.Defense=8;sleeping.Style=5;sleeping.Status=0x81;
        Step(skipped,g=>g.CommitRound([new(0,0,0,0)]));
        Check(skipped.State.Battle.Events.Any(e=>e.EnemyActor&&e.Kind==PcBattleEventKind.StatusSkipped)&&
            !skipped.State.Battle.Events.Any(e=>e.Kind==PcBattleEventKind.SelfDestruct)&&skipped.State.Battle.Enemies.Single().Hp>0,"Skipped status turn never self-destructs");
        var bad=Fixture();bad.State.PendingFieldScript=17;bad.ContinuePendingStory();bad.State.Story!.Saiyan!.Phase=(PcSaiyanPhase)99;
        Reject(()=>PcSession.Restore(content,bad.Save()),"invalid Saiyan phase");
        bad=Fixture();bad.State.PendingFieldScript=17;bad.ContinuePendingStory();bad.State.Story!.Saiyan!.SourceStage=7;
        Reject(()=>PcSession.Restore(content,bad.Save()),"invalid source stage");
        bad=Fixture();bad.State.PendingFieldScript=17;bad.ContinuePendingStory();bad.State.Story!.RemainingTicks=1;
        Reject(()=>PcSession.Restore(content,bad.Save()),"untimed introduction countdown");
        bad=Fixture();bad.State.PendingFieldScript=17;bad.ContinuePendingStory();Dialogue(bad);bad.State.Battle!.Encounter=20;
        Reject(()=>PcSession.Restore(content,bad.Save()),"mismatched Saiyan encounter");
        var empty=Fixture();empty.State.Party.Clear();Reject(()=>PcSession.Restore(content,empty.Save()),"empty ordinary field party");
        return [$"Independent Saiyan contact and one/five-Saibaman sequence pass {routes} reserve-bank/outcome routes and {futures} canonical saved futures.",
            "Actual NPC collision,all-ready skip,missing reserve order,scripted defeat/restoration,positive-HP removed markers,original introductions,arrival thresholds and real low-byte self-destruction checks pass.",
            "Full combat/AI fidelity,later Goku-in-battlefield arrivals,Nappa/Vegeta story/combat,full choreography/audio and complete campaign remain open."];
    }
    private static PcFighter Clone(PcFighter p)=>JsonSerializer.Deserialize<PcFighter>(JsonSerializer.Serialize(p))!;
}
