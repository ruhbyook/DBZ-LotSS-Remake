using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

internal static class PcGinyuChaseChecks
{
    internal static string[] Run(PcContent content,string inputsPath,string output)
    {
        using var inputs=JsonDocument.Parse(File.ReadAllText(inputsPath));var source=inputs.RootElement.GetProperty("Earned").GetString()!;
        var original=File.ReadAllBytes(source);var g=PcSession.LoadSave(content,System.Text.Encoding.UTF8.GetString(original));var root=PcCapturePaths.Root(content,output);Console.WriteLine("Ginyu chase captures: "+root);
        var steps=0;var futures=0;var battles=0;var rounds=0;
        void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
        void Step(Action<PcSession> input)
        {Check(++steps<5000,"Earned boundary route input bound");if(steps%32==0){var copy=PcSession.Restore(content,g.Save());input(g);input(copy);Check(copy.Save()==g.Save(),"Earned boundary movement has exact saved future");futures++;}else input(g);Check(!g.State.TestAssisted,"Actual boundary route makes no stat/flag edits");}
        void ServiceBattle()
        {
            for(var i=0;g.State.Battle is{} b;i++)
            {
                Check(i<1000&&g.State.Phase!=PcPhase.Defeat,"Earned boundary encounter retains its actual outcome");
                if(b.EventCursor<b.Events.Count||b.RewardReceipt is not null){Step(s=>s.AdvanceEvent());continue;}
                if(g.State.Phase==PcPhase.Victory){Step(s=>s.CompleteVictory());battles++;continue;}
                Check(++rounds<100,"Ordinary boundary encounter round bound");var cards=Enumerable.Range(0,5).OrderByDescending(c=>g.State.Hand[c].Attack).ToArray();
                var orders=g.PlanningPlayers.OrderByDescending(p=>g.State.Party[p].Bp).Take(5).Select((p,i)=>new PcOrder(p,cards[i],0,g.BattleOrderTargets(p,cards[i],0).Contains(PcSession.AllBattleTargets)?PcSession.AllBattleTargets:g.BattleOrderTargets(p,cards[i],0).OrderBy(t=>b.Enemies[t].Hp).First())).ToArray();Step(s=>s.CommitRound(orders));
            }
        }
        Check(g.State is{Map:16,Phase:PcPhase.Field,Story:null}&&!g.QuestFlag(31)&&!g.QuestFlag(33)&&g.State.LegacyImport is not null&&!g.State.TestAssisted,"Continue actual post-Recoome field without replaying prior chapters");
        if(!g.State.Flying)Step(s=>Check(s.ToggleFlight(),"Ordinary takeoff for boundary travel"));
        var map=content.Data.Map(16);var can=typeof(PcSession).GetMethod("CanStand",BindingFlags.Instance|BindingFlags.NonPublic)!.CreateDelegate<Func<int,int,bool,int,bool>>(g);
        var saved=g.Save();var start=(X:g.State.X,Y:g.State.Y);var queue=new PriorityQueue<(int X,int Y),int>();var cost=new Dictionary<(int,int),int>{{start,0}};var previous=new Dictionary<(int,int),((int X,int Y) At,int Dx,int Dy)>();queue.Enqueue(start,0);(int X,int Y)? goal=null;
        bool Outside((int X,int Y) at)=>at.X<384||at.X>=1408||at.Y<1536||at.Y>=2560;
        int Distance((int X,int Y) at)=>Outside(at)?0:Math.Min(Math.Min(at.X-380,1408-at.X),Math.Min(at.Y-1532,2560-at.Y));
        while(queue.TryDequeue(out var at,out _))
        {
            if(Outside(at)&&map.TerrainAt(at.X,at.Y)==0){goal=at;break;}Check(cost.Count<500000,"Read-only boundary path search bound");
            foreach(var (dx,dy,facing) in new[]{(1,0,3),(-1,0,2),(0,1,0),(0,-1,1)})
            {
                if(facing==0?at.Y>=map.Height-16:facing==1?at.Y<16:facing==2?at.X<16:at.X>=map.Width-16)continue;
                if(!can(at.X,at.Y,true,facing))continue;var next=(X:at.X+dx*4,Y:at.Y+dy*4);var c=cost[at]+4;if(cost.TryGetValue(next,out var old)&&old<=c)continue;cost[next]=c;previous[next]=(at,dx,dy);queue.Enqueue(next,c+Distance(next));
            }
        }
        Check(goal is not null&&g.Save()==saved,"Boundary flight plan uses the ordinary terrain without modifying gameplay");
        var path=new List<(int Dx,int Dy)>();for(var at=goal!.Value;at!=start;){var edge=previous[at];path.Add((edge.Dx,edge.Dy));at=edge.At;}path.Reverse();
        foreach(var (dx,dy) in path)
        {
            Step(s=>s.Move(dx,dy,true));if(g.State.PendingFieldScript==49||g.State.Story?.GinyuDuo is not null)break;ServiceBattle();Check(g.State.Story is null&&g.State.Map==16,"Actual flight remains in its current chapter");
        }
        // Field events are evaluated before displacement. The neutral next
        // input evaluates the first position outside the central rectangle.
        if(g.State.PendingFieldScript is null&&g.State.Story is null)Step(s=>s.Move(0,0));
        var boundary=Path.Combine(root,"earned-ginyu-boundary.pcsave.json");File.WriteAllText(boundary,g.Save());
        File.WriteAllText(Path.Combine(root,"earned-boundary-route.json"),JsonSerializer.Serialize(new{Source=source,SourceSha256=Convert.ToHexString(SHA256.HashData(original)),PublicInputs=steps,SavedFutures=futures,OrdinaryVictories=battles,BattleRounds=rounds,g.State.PendingFieldScript,g.State.Map,g.State.X,g.State.Y,g.State.Flying,g.State.TestAssisted,UninterruptedNewGameCampaign=false}));
        Check(g.State.Story?.GinyuDuo is not null,"Ginyu boundary request49 needs a native chase continuation");
        Check(SHA256.HashData(File.ReadAllBytes(source)).SequenceEqual(SHA256.HashData(original)),"Original earned checkpoint remains unchanged");
        var qualification=Qualify(content,source,boundary,output,inputs.RootElement.TryGetProperty("LegacyPending",out var oldPending)?oldPending.GetString():null);
        return [$"Earned Ginyu boundary:{steps} public inputs/{futures} saved futures/{battles} ordinary victories/{rounds} battle rounds. Actual request49 has a native owner. Captures:{root}",qualification,"Continues actual imported Namek progress,not uninterrupted NewGame campaign acceptance."];
    }
    private static string Qualify(PcContent content,string earnedSource,string boundary,string output,string? legacyPending)
    {
        var checks=0;var futures=0;var guards=0;var renders=0;var pages=0;var ticks=0;
        void Check(bool value,string why){checks++;if(!value)throw new InvalidOperationException(why);}
        string Json(object value)=>JsonSerializer.Serialize(value);
        void Step(PcSession s,Action<PcSession> action)
        {
            var before=s.Save();var copy=PcSession.Restore(content,before);Check(copy.Save()==before,"Chase save is canonical");
            action(s);action(copy);Check(copy.Save()==s.Save(),"Chase has exact saved future");_=PcSession.Restore(content,s.Save());futures++;
        }
        void Reject(PcSession s,Action<PcSave> edit)
        {
            var bad=JsonSerializer.Deserialize<PcSave>(s.Save())!;edit(bad);
            try{PcSession.Restore(content,Json(bad));}catch(InvalidDataException){guards++;return;}
            throw new InvalidOperationException("Malformed chase owner accepted");
        }
        PcFighter Persistent(PcFighter p){var copy=JsonSerializer.Deserialize<PcFighter>(Json(p))!;copy.BattleDefense=null;copy.BattlePowerBackup=null;return copy;}
        object Resources(PcSession s)=>new{Party=s.State.Party.Select(Persistent),s.State.StoredParty,s.State.StoredGravityWins,s.State.Inventory,s.State.Zeni,s.State.Hand};
        object Random(PcSession s)=>new{s.State.AttackRandom,s.State.DefenseRandom};
        void Render(PcSession s)
        {
            var before=s.Save();var image=PcFieldRenderer.Render(s);Check(image.Length==256*224*4&&s.Save()==before,"Chase render retains game state");renders++;
        }
        PcSession FinishPrelude(PcSession s)
        {
            var resources=Json(Resources(s));var random=Json(Random(s));var origin=(s.State.X,s.State.Y);var landing=0;var arrival=0;
            while(s.State.Dialogue is null)
            {
                Check(s.State.Story?.GinyuDuo is{Chase:not null},"Chase retains named native owner");
                var n=s.State.Story!.GinyuDuo!;
                if(n.Phase==PcGinyuDuoPhase.ChaseLanding)landing++;else{Check(n.Phase==PcGinyuDuoPhase.ChaseArrival,"Chase arrival phase");arrival++;}
                if(landing==1||arrival is 1 or 8 or 15)Render(s);
                Check(++ticks<1000&&s.StoryNeedsTicks,"Chase timed phase progresses");Step(s,x=>x.TickStory());
                Check(Json(Resources(s))==resources&&Json(Random(s))==random&&(s.State.X,s.State.Y)==origin,"Chase preserves earned resources,random streams and player coordinates");
            }
            Check(arrival==15&&s.State.Story!.GinyuDuo!.Chase!.ArrivalFrame==15&&!s.State.Flying&&s.State.Facing==1,"Fifteen source dissolve ticks finish on foot facing up");
            Check(s.State.Dialogue is{Script:239}&&!s.StoryNeedsTicks,"Source239 awaits actual dialogue input");Render(s);
            Reject(s,x=>x.Story!.GinyuDuo!.Chase!.ArrivalFrame=14);Reject(s,x=>x.Dialogue!.SourceValue=0);
            var localPages=0;
            while(s.State.Dialogue is{Script:239}){Check(++localPages<=2,"Exactly two source chase pages");pages++;Step(s,x=>x.AdvanceDialogue());}
            Check(localPages==2,"Two source warning pages");Check(Json(Resources(s))==resources,"Chase preserves all persistent resources across ordinary battle initialization");
            return s;
        }
        // Resume the genuinely reached boundary,not a fabricated pending script.
        var g=PcSession.Restore(content,File.ReadAllText(boundary));
        Check(!g.State.TestAssisted&&g.QuestFlag(9)&&g.State.Story?.GinyuDuo?.Phase==PcGinyuDuoPhase.ChaseLanding,"Earned flight owns native landing");
        Reject(g,x=>x.Story!.GinyuDuo!.Chase=null);Reject(g,x=>x.Story!.GinyuDuo!.Chase!.Landing=null);
        Reject(g,x=>x.Story!.GinyuDuo!.Chase!.Landing!.Offset=25);Reject(g,x=>x.Story!.GinyuDuo!.Chase!.Landing!.Stage=3);
        Reject(g,x=>x.Story!.GinyuDuo!.Chase!.Speaker=43);Reject(g,x=>x.Story!.GinyuDuo!.Chase!.InitialFacing=4);
        FinishPrelude(g);Check(g.State.Battle is{Encounter:78,Round:1}&&!g.State.TestAssisted,"Earned boundary reaches actual Jeice/Burter battle without grants");
        File.WriteAllText(PcCapturePaths.State(content,output,"earned-chase-encounter78"),g.Save());
        // Check that the new owner supports real commands,not merely entry.
        var earnedRound=PcSession.Restore(content,g.Save());var cards=Enumerable.Range(0,5).OrderByDescending(c=>earnedRound.State.Hand[c].Attack).ToArray();
        var orders=earnedRound.PlanningPlayers.OrderByDescending(p=>earnedRound.State.Party[p].Bp).Take(5).Select((p,i)=>new PcOrder(p,cards[i],0,earnedRound.BattleOrderTargets(p,cards[i],0).Contains(PcSession.AllBattleTargets)?PcSession.AllBattleTargets:earnedRound.BattleOrderTargets(p,cards[i],0).First())).ToArray();
        Step(earnedRound,x=>x.CommitRound(orders));Check(!earnedRound.State.TestAssisted&&earnedRound.State.Battle!.Events.Count>0,"Earned chase handoff accepts actual battle orders");
        File.WriteAllText(PcCapturePaths.State(content,output,"earned-chase-first-round"),earnedRound.Save());
        // Both controlled victory outcomes exercise the newly retained chase
        // metadata through rewards,departure andordinary map control.
        foreach(var killed in new[]{0,1})
        {
            var win=PcSession.Restore(content,g.Save());win.State.TestAssisted=true;
            foreach(var p in win.State.Party){p.Hp=p.MaxHp=60000;p.Bp=0x700000;}win.State.Hand=Enumerable.Range(0,5).Select(_=>new PcCard(8,8,0)).ToList();
            foreach(var e in win.State.Battle!.Enemies){e.Attack=1;e.Defense=1;e.Style=0;}win.State.Battle.Enemies[killed].Hp=1;
            var hp=win.State.Battle.Enemies[1-killed].Hp;var ki=win.State.Battle.Enemies[1-killed].Ki;
            Step(win,x=>x.CommitRound([new(0,0,0,killed)]));Check(win.State.Phase==PcPhase.Victory&&win.State.Battle!.Enemies[1-killed].Hp==hp&&win.State.Battle.Enemies[1-killed].Ki==ki,"Chased survivor keeps actual HP/Ki on withdrawal");
            while(win.State.Battle!.EventCursor<win.State.Battle.Events.Count)Step(win,x=>x.AdvanceEvent());
            Step(win,x=>PcBattleDropChecks.FinishVictory(x));Check(win.State.Story!.GinyuDuo!.Phase==PcGinyuDuoPhase.ReturnRequest,"Chase metadata survives reward completion");
            Step(win,x=>x.TickStory());Check(win.State.Story is null&&win.State.Phase==PcPhase.Field&&win.State.Battle is null&&win.VisibleNpcs.Any(n=>n.Id==(killed==0?83:82)),"Both chased survivor branches restore normal field control");
            File.WriteAllText(PcCapturePaths.State(content,output,$"controlled-chase-survivor-{killed}"),win.Save());
        }
        // Older saves stopped with pending49 must begin the same owner on load.
        if(legacyPending is not null)
        {
            var raw=File.ReadAllText(legacyPending);var old=JsonSerializer.Deserialize<PcSave>(raw)!;
            Check(old.PendingFieldScript==49&&old.Story is null&&!old.TestAssisted,"Baseline really stopped at pending49");
            var resumed=PcSession.Restore(content,raw);Check(resumed.State.Story?.GinyuDuo?.Chase is not null&&Json(Resources(resumed))==Json(Resources(PcSession.Restore(content,File.ReadAllText(boundary)))),"Older pending49 resumes same actual resources");
            FinishPrelude(resumed);Check(resumed.State.Battle?.Encounter==78,"Older stopped chase save enters78");
        }
        foreach(var variant in new[]{"foot","remembered-flight","early-goku"})
        {
            var s=PcSession.Restore(content,File.ReadAllText(earnedSource));s.State.TestAssisted=true;
            s.State.X=896;s.State.Y=1532;s.State.Flying=false;s.State.PendingFieldScript=49;
            if(variant=="remembered-flight")s.State.StoryFlags.Add("quest:9");else s.State.StoryFlags.Remove("quest:9");
            if(variant=="early-goku"){s.State.StoredParty.Single(p=>p.Curve==0).Level=35;s.State.StoryFlags.Remove("quest:18");s.State.StoryFlags.Add("quest:17");}
            s=PcSession.Restore(content,s.Save());Check(s.State.Story!.GinyuDuo!.Phase==(variant=="remembered-flight"?PcGinyuDuoPhase.ChaseLanding:PcGinyuDuoPhase.ChaseArrival),"Quest9,not current flight,selects landing");
            if(variant=="foot")
            {
                Reject(s,x=>x.Story!.GinyuDuo!.Chase!.ArrivalFrame=15);Reject(s,x=>x.Story!.GinyuDuo!.Chase!.Landing=new());
                Reject(s,x=>x.Dialogue=new(){Script=239});Reject(s,x=>x.StoryFlags.Add("quest:31"));
            }
            FinishPrelude(s);
            if(variant!="early-goku"){Check(s.State.Battle?.Encounter==78,"Foot chase enters same encounter");continue;}
            Check(s.State.Story!.GinyuDuo!.Phase==PcGinyuDuoPhase.EarlyGokuRequest&&s.QuestFlag(33)&&s.State.WorldPlayerGroup==0,"Level35 branch requests existing Goku arrival before battle");
            var waiting=Json(s.State.Party.Select(Persistent));var stored=JsonSerializer.Deserialize<PcFighter>(Json(s.State.StoredParty.Single(p=>p.Curve==0)))!;stored.Unavailable=false;
            Step(s,x=>x.TickStory());Check(s.State.Story?.GokuCapsule?.DuoParent?.Chase is not null,"Capsule retains chase provenance");
            Reject(s,x=>x.Story!.GokuCapsule!.DuoParent!.Chase!.ArrivalFrame=14);
            var count=0;var confirmations=0;var arrivalPages=0;
            while(s.State.Story?.GokuCapsule is not null)
            {
                Check(++count<1800,"Early Goku movie terminates");
                Action<PcSession> action;
                if(s.NamekStoryConfirmation){confirmations++;action=x=>x.ContinueNamekStoryPage();}
                else if(s.State.Dialogue is not null){arrivalPages++;action=x=>x.AdvanceDialogue();}
                else{Check(s.StoryNeedsTicks,"Early arrival has a live timer");action=x=>x.TickStory();}
                if(count%32==0||s.State.Dialogue is not null||s.NamekStoryConfirmation)Step(s,action);else action(s);
            }
            Check(confirmations==3&&arrivalPages==3&&s.State.Battle?.Encounter==78,"Existing three captions/three arrival pages resume encounter78");
            Check(s.State.Party.Count==5&&Json(s.State.Party.Take(4).Select(Persistent))==waiting&&Json(Persistent(s.State.Party.Single(p=>p.Curve==0)))==Json(Persistent(stored)),"Goku joins with actual stored HP/Ki/XP;waiting party is unchanged");
            _=PcSession.Restore(content,s.Save());File.WriteAllText(PcCapturePaths.State(content,output,"controlled-chase-early-goku-encounter78"),s.Save());
        }
        var direct=PcSession.Restore(content,File.ReadAllText(earnedSource));
        for(var i=0;direct.State.Story is null;i++){Check(i<24,"Direct contact remains reachable");Step(direct,x=>x.Move(0,-1));}
        Check(direct.State.Battle?.Encounter==78&&direct.State.Dialogue is null&&direct.State.Story!.GinyuDuo!.Chase is null,"Ordinary contact48 does not acquire chase pages");
        return $"Chase continuation:{checks} checks/{futures} saved futures/{guards} malformed refusals/{renders} unchanged-state renders/{pages} chase pages. Earned flight,old pending49,foot,remembered flight,early Goku andunchanged direct contact pass. Controlled variants are assisted components,not campaign acceptance.";
    }

}
