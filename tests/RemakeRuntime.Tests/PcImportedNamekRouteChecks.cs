using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

internal static class PcImportedNamekRouteChecks
{
    internal static string[] Run(PcContent content,string sourcePath,string output,bool shipOnly=false,bool gravityOnly=false)
    {
        var original=File.ReadAllBytes(sourcePath);var hash=Convert.ToHexString(SHA256.HashData(original));var g=PcSession.LoadSave(content,File.ReadAllText(sourcePath));
        var root=PcCapturePaths.Root(content,output);Console.WriteLine("Native route captures: "+root);var stopAtShipEntry=!shipOnly&&!gravityOnly;var steps=0;var saves=0;var rounds=0;var battles=0;var last="";
        void Check(bool yes,string why){if(!yes)throw new InvalidOperationException(why);}
        Check(!g.State.TestAssisted&&(gravityOnly?g.State is{Map:61,RoomDoor:158,Story:null}:shipOnly?g.State.Story?.Stage==PcStoryStage.NamekGokuShip:g.State is{Map:9,Story:null,RoomDoor:null}&&g.State.Party.Count==8&&!g.QuestFlag(3)),"Actual Namek continuation has its expected native origin");
        string Key()=>JsonSerializer.Serialize(new{g.State.Map,g.State.RoomDoor,g.State.Phase,Stage=g.State.Story?.Stage,Child=g.State.Story?.Child?.Phase,Dodoria=g.State.Story?.Dodoria?.Phase,Gravity=g.State.Story?.Gravity?.Phase,Piccolo=g.State.Story?.Piccolo?.Phase,Day=g.GokuTravelDays,Dialogue=g.State.Dialogue?.Script,Party=g.State.Party.Count,Battle=g.State.Battle?.Encounter,Round=g.State.Battle?.Round});
        void Capture(string name)
        {var saved=g.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Actual continued Namek route restores a canonical save");File.WriteAllText(Path.Combine(root,name+".pcsave.json"),saved);saves++;}
        void Step(string label,Action<PcSession> action)
        {
            if(++steps>30000)throw new InvalidOperationException("Native route input limit reached.");
            try
            {
                if(steps%64==0){var before=g.Save();var copy=PcSession.Restore(content,before);action(g);action(copy);Check(g.Save()==copy.Save(),"Continued Namek input has an exact saved future");saves++;}else action(g);
                Check(!g.State.TestAssisted,"Route uses no test/stat/flag edits");var key=Key();if(key!=last){last=key;Console.WriteLine(label+" "+key);Capture("route-"+steps);}
            }
            catch{File.WriteAllText(Path.Combine(root,"route-failure.pcsave.json"),g.Save());throw;}
        }
        void Service()
        {
            for(var n=0;n<20000;n++)
            {
                if(g.State.Dialogue is{} d)
                {
                    if(d.UnportedEvent is not null)throw new InvalidOperationException("Unowned dialogue: "+d.UnportedEvent);
                    if(d.WaitTicks>0)Step("wait",s=>s.TickDialogue());
                    else if(d.Choice==45)Step("gravity-confirm",s=>s.ConfirmGravity());
                    else if(d.Choice is not null)Step("choice",s=>s.ChooseDialogue(0));
                    else if(d.PendingGift is not null)Step("gift",s=>s.ReplaceForGift(s.State.Inventory.FindIndex(PcSession.CanDiscard)));
                    else if(d.Shop is not null)throw new InvalidOperationException("Unexpected shop in route.");
                    else Step("dialogue",s=>s.AdvanceDialogue());continue;
                }
                if(g.InGravityTraining)
                {
                    var battle=g.State.Battle!;
                    if(battle.EventCursor<battle.Events.Count){Step("gravity-event",s=>s.AdvanceEvent());continue;}
                    if(g.CanCompleteGravityAttempt){Step("gravity-result",s=>s.CompleteGravityAttempt());battles++;continue;}
                    if(g.State.Story!.Gravity!.Menu==PcKingKaiMenu.Commands){Step("gravity-jump",s=>s.ChooseGravityCommand(0));continue;}
                    var card=Enumerable.Range(0,5).Where(i=>!battle.UsedCards.Contains(i)).OrderByDescending(i=>g.State.Hand[i].Attack).First();
                    Step("gravity-card",s=>s.CommitGravityCard(card));rounds++;continue;
                }
                if(g.State.Phase==PcPhase.Defeat)throw new InvalidOperationException("The actual continued party was defeated.");
                if(g.State.Battle is{} b)
                {
                    if(b.RewardReceipt is not null||b.EventCursor<b.Events.Count){Step("event",s=>s.AdvanceEvent());continue;}
                    if(g.State.Phase==PcPhase.Victory){Step("victory",s=>s.CompleteVictory());battles++;continue;}
                    if(++rounds>150)throw new InvalidOperationException("Route battle planner exceeded150 rounds.");
                    var cards=Enumerable.Range(0,g.State.Hand.Count).OrderByDescending(i=>g.State.Hand[i].Attack).ToList();var orders=new List<PcOrder>();
                    foreach(var player in g.PlanningPlayers.OrderByDescending(i=>g.State.Party[i].Bp).Take(5))
                    {
                        var card=cards[0];cards.RemoveAt(0);var p=g.State.Party[player];var skill=0;
                        var foe=b.Enemies.Where(e=>e.Hp>0&&!e.Unavailable).OrderByDescending(e=>e.Bp).First();
                        if(foe.Bp>=p.Bp/2)skill=g.AvailableSkills(player,card).Where(s=>s>0&&new[]{2,5,6,8,9,10,12,14,17,25,29,32,38,43,48,52,63}.Contains(content.Data.ResolveAction(p.Id,s,g.State.Hand[card].Attack).ActionId)).OrderByDescending(s=>g.SkillCost(player,card,s)).FirstOrDefault();
                        var targets=g.BattleOrderTargets(player,card,skill);var target=targets.Contains(PcSession.AllBattleTargets)?PcSession.AllBattleTargets:targets.OrderByDescending(i=>b.Enemies[i].Hp).First();orders.Add(new(player,card,skill,target));
                    }
                    Step("round",s=>s.CommitRound(orders));continue;
                }
                if(g.NamekStoryConfirmation){Step("confirm",s=>s.ContinueNamekStoryPage());continue;}
                if(stopAtShipEntry&&g.State.Story?.Stage==PcStoryStage.NamekGokuShip)return;
                if(g.StoryNeedsTicks){Step("story",s=>s.TickStory());continue;}
                if(g.State.PendingFieldScript is not null){Step("request",s=>{if(!s.ContinuePendingStory())throw new InvalidOperationException("Unowned pending field request.");});continue;}
                if(g.State.Story is not null)throw new InvalidOperationException("Unowned story boundary: "+g.State.Story.Stage);
                return;
            }
            throw new InvalidOperationException("Timed story service did not return control.");
        }
        void Navigate(int map,int x,int y,bool fly)
        {
            Service();Check(g.State.Map==map&&(g.State.RoomDoor is null)==fly,"Route map/control origin");
            if(g.State.Flying!=fly)Step("flight",s=>Check(s.ToggleFlight(),"Native takeoff/landing succeeds"));
            for(var i=0;i<10000;i++)
            {
                Service();if(g.State.Map!=map)return;var dx=x-g.State.X;var dy=y-g.State.Y;var close=fly?3:0;if(Math.Abs(dx)<=close&&Math.Abs(dy)<=close)return;
                var mx=Math.Abs(dx)>close?Math.Sign(dx):0;var my=mx==0?Math.Sign(dy):0;
                if(g.State.RoomDoor is not null)
                {
                    // Read the production collision query to plan around the
                    // house furniture. Only public Move applies actual inputs.
                    var canStand=typeof(PcSession).GetMethod("CanStand",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!;
                    var start=(X:g.State.X,Y:g.State.Y);var goal=(X:x,Y:y);var open=new PriorityQueue<(int X,int Y),int>();open.Enqueue(start,0);
                    var previous=new Dictionary<(int X,int Y),((int X,int Y) Point,int Dx,int Dy)>();var seen=new HashSet<(int,int)>{start};var found=false;
                    while(open.TryDequeue(out var at,out _))
                    {
                        if(at==goal){found=true;break;}
                        foreach(var spec in new[]{(Dx:0,Dy:1,Dir:0),(Dx:0,Dy:-1,Dir:1),(Dx:-1,Dy:0,Dir:2),(Dx:1,Dy:0,Dir:3)})
                        {
                            var next=(X:at.X+spec.Dx,Y:at.Y+spec.Dy);if(seen.Contains(next)||content.Data.Map(map).TerrainAt(Math.Clamp(next.X,0,255),Math.Clamp(next.Y,0,255))==0x10)continue;
                            if(!(bool)canStand.Invoke(g,[at.X,at.Y,false,spec.Dir])!)continue;seen.Add(next);previous[next]=(at,spec.Dx,spec.Dy);open.Enqueue(next,Math.Abs(x-next.X)+Math.Abs(y-next.Y));
                        }
                    }
                    if(!found)throw new InvalidOperationException($"No walking route through room{map} to{x},{y}.");
                    var cursor=goal;while(previous[cursor].Point!=start)cursor=previous[cursor].Point;var move=previous[cursor];mx=move.Dx;my=move.Dy;
                }
                var before=(g.State.X,g.State.Y);
                Step("move",s=>s.Move(mx,my,fastFlight:fly));
                if(g.State.Map==map&&g.State.Phase==PcPhase.Field&&g.State.Dialogue is null&&g.State.Story is null&&before==(g.State.X,g.State.Y))throw new InvalidOperationException($"Route collision at{map}:{before} toward{x},{y}.");
            }
            throw new InvalidOperationException("Navigation did not reach its destination.");
        }
        if(gravityOnly)
        {
            Capture("earned-gravity-origin");var startDay=g.GokuTravelDays;
            for(var attempt=0;attempt<12&&g.State.PiccoloField is null;attempt++)
            {
                Service();if(g.State.PiccoloField is not null)break;
                Check(g.State.GokuShipField is not null&&g.State.Map==61&&g.State.Story is null,"Actual gravity attempt returns ship control");
                for(var reach=0;reach<8&&g.State.PendingFieldScript is null;reach++)Step("gravity-machine",s=>s.Move(0,-1));Check(g.State.PendingFieldScript==69,"Returned Goku can activate the same machine");
            }
            Service();Check(g.State.PiccoloField is not null&&g.State.Party.Count==1&&g.State.Party[0].Curve==2&&g.GokuTravelDays==5,"Five actual gravity victories hand control to stored Piccolo");Capture("earned-piccolo-field");Check(g.State.Party[0].BattlePresent&&!g.State.Party[0].Unavailable,"Revived stored Piccolo must be eligible for battle,not merely have healed HP");
            Check(SHA256.HashData(File.ReadAllBytes(sourcePath)).SequenceEqual(SHA256.HashData(original)),"Earned gravity checkpoint unchanged");
            return [$"Earned gravity-to-Piccolo:{steps} native inputs/{saves} save checks/{rounds} card rounds/{battles} machine results. Five won travel days andstored Piccolo handoff pass without ROM/core,stat/flag edits,human Ki sessions,window,audio device or player writes. Captures:{root}","Continues the earned imported Namek route;not uninterrupted full native campaign acceptance."];
        }
        if(shipOnly)
        {
            Capture("earned-ship-origin");Service();Check(g.State.Map==62&&g.State.RoomDoor==159&&g.State.Party.Count==1&&g.State.Party[0].Curve==0,"Actual earned departure restores Goku and releases ship walking control");Capture("earned-ship-walking");
            // Same ordinary doorway path exposed by the PC controls.
            for(var i=0;i<11;i++)Step("ship-walk",s=>s.Move(1,0));for(var i=0;i<20;i++)Step("ship-walk",s=>s.Move(0,-1));for(var i=0;i<41;i++)Step("ship-walk",s=>s.Move(1,0));Step("ship-face",s=>s.Move(0,-1));
            Step("ship-food",s=>s.Talk());Service();Check(g.State.Party[0].Hp==g.State.Party[0].MaxHp&&g.State.Party[0].Ki==g.State.Party[0].MaxKi,"Earned Goku can use ship food normally");
            for(var i=0;i<41;i++)Step("ship-walk",s=>s.Move(-1,0));for(var i=0;i<20;i++)Step("ship-walk",s=>s.Move(0,1));for(var i=0;i<11;i++)Step("ship-walk",s=>s.Move(-1,0));
            for(var i=0;i<20&&g.State.RoomDoor==159;i++)Step("training-door",s=>s.Move(0,-1));Service();Check(g.State.Map==61&&g.State.RoomDoor==158,"Actual stored Goku walks into training room");
            for(var i=0;i<16;i++)Step("machine-walk",s=>s.Move(0,1));for(var i=0;i<48;i++)Step("machine-walk",s=>s.Move(1,0));for(var i=0;i<6;i++)Step("machine-walk",s=>s.Move(0,-1));
            Check(g.State.PendingFieldScript==0x45,"Actual native ship route reaches gravity machine request");Capture("earned-gravity-machine");
            Check(SHA256.HashData(File.ReadAllBytes(sourcePath)).SequenceEqual(SHA256.HashData(original)),"Earned checkpoint file unchanged");
            return [$"Earned Namek-to-ship continuation:{steps} native inputs/{saves} saved futures. Actual stored Goku,departure cinematic,food,walking doorway andgravity machine request pass without ROM/core,stat/flag edits,training,window,audio device or player writes. Captures:{root}","Continues the prior imported Namek route;not full uninterrupted native campaign acceptance."];
        }
        Capture("imported-namek-origin");
        Navigate(9,644,1744,true);Step("land",s=>Check(s.ToggleFlight(),"Land outside hidden-child house"));
        for(var i=0;i<40&&g.State.RoomDoor is null;i++){Service();Step("enter",s=>s.Move(0,-1));}
        Check(g.State.RoomDoor==40&&g.State.Map==60,"Walking enters the real hidden-child house");Navigate(60,120,96,false);
        Step("face-search",s=>s.Move(0,-1));Step("search",s=>s.Search());Service();Check(g.QuestFlag(3)&&g.State.Party.Count==9&&g.State.Party.Any(p=>p.Curve==12&&p.Id==84),"Actual imported party rescues child and retains all nine physical records");Capture("imported-namek-child-rescued");
        Navigate(60,128,168,false);for(var i=0;i<100&&g.State.RoomDoor is not null;i++)Step("exit",s=>s.Move(0,1));Check(g.State.Map==9&&g.State.RoomDoor is null,"Walking returns from house to original outdoor exit");
        Navigate(9,336,908,true);Step("land",s=>Check(s.ToggleFlight(),"Land near Bulma ship"));Step("ship-trigger",s=>s.Move(0,0));Service();
        Check(g.State.Story?.Stage==PcStoryStage.NamekGokuShip,"Actual imported Namek route reaches Goku ship handoff after Dodoria victory");Capture("imported-namek-goku-ship");
        Check(SHA256.HashData(File.ReadAllBytes(sourcePath)).SequenceEqual(SHA256.HashData(original)),"Original player file unchanged");
        File.WriteAllText(Path.Combine(root,"route-receipt.json"),JsonSerializer.Serialize(new{Passed=true,SourceSha256=hash,Steps=steps,SavedFutures=saves,BattleRounds=rounds,Battles=battles,StatEdits=false,FlagEdits=false,TrainingSessionsUsed=0,OriginalCpuExecuted=false,RomRead=false,CampaignComplete=false}));
        return [$"Imported Namek continuation:{steps} native inputs/{saves} save checks/{rounds} battle rounds/{battles} victories. Actual hidden-child rescue,full nine-record party,ship trigger,Dodoria victory and Goku-ship handoff pass. Source file unchanged;no ROM/core,stat/flag edits,training,window or audio device. Captures:{root}","Continuation begins from older player progress;this is not uninterrupted full native campaign acceptance."];
    }
}
