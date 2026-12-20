using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

internal static class PcEarnedCaveRouteChecks
{
    internal static string[] Run(PcContent content,string inputsPath,string output)
    {
        using var inputs=JsonDocument.Parse(File.ReadAllText(inputsPath));var sourcePath=inputs.RootElement.GetProperty("Save").GetString()!;var cursor=inputs.RootElement.GetProperty("Cursor").GetInt32();var from=cursor;
        var original=File.ReadAllBytes(sourcePath);var game=PcSession.LoadSave(content,System.Text.Encoding.UTF8.GetString(original));var root=PcCapturePaths.Root(content,output);
        var milestones=new List<object>();var steps=0;var futures=0;var rounds=0;var wins=0;var plans=0;var items=0;var can=typeof(PcSession).GetMethod("CanStand",BindingFlags.Instance|BindingFlags.NonPublic)!.CreateDelegate<Func<int,int,bool,int,bool>>(game);
        Console.WriteLine("Earned cave captures: "+root);
        void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
        Check(!game.State.TestAssisted&&game.State.LegacyImport is not null,"Continue actual imported Namek progress without test edits");
        void Capture(string name,int next)
        {
            var path=Path.Combine(root,name+".pcsave.json");var save=game.Save();Check(PcSession.Restore(content,save).Save()==save,"Actual cave checkpoint is canonical");File.WriteAllText(path,save);
            File.WriteAllText(Path.Combine(root,name+".resume.json"),JsonSerializer.Serialize(new{Save=path,Cursor=next}));
        }
        void Trace(bool passed)
        {File.WriteAllText(Path.Combine(root,"route-segment.json"),JsonSerializer.Serialize(new{Passed=passed,SourceSave=sourcePath,SourceSha256=Convert.ToHexString(SHA256.HashData(original)),StartCursor=from,NextCursor=cursor,PublicInputs=steps,SavedFutures=futures,BattleRounds=rounds,Victories=wins,PathPlans=plans,ItemsUsed=items,CompletedMilestones=milestones,TestAssisted=game.State.TestAssisted,UninterruptedNewGameCampaign=false}));}
        void Step(Action<PcSession> input)
        {
            Check(++steps<50000,"Actual cave route input limit");
            if(steps%64==0){var copy=PcSession.Restore(content,game.Save());input(game);input(copy);Check(copy.Save()==game.Save(),"Actual cave input has exact saved future");futures++;}else input(game);
            Check(!game.State.TestAssisted,"Actual route makes no direct stat/flag edits");
        }
        void Service()
        {
            for(var i=0;i<20000;i++)
            {
                if(game.State.Dialogue is{} d)
                {
                    Check(d.UnportedEvent is null,"Dialogue has a native owner: "+d.UnportedEvent);
                    if(d.WaitTicks>0)Step(s=>s.TickDialogue());
                    else if(d.Choice==45)Step(s=>s.ConfirmGravity());
                    else if(d.Choice is not null)Step(s=>s.ChooseDialogue(0));
                    else if(d.PendingGift is not null){var slot=game.State.Inventory.FindIndex(PcSession.CanDiscard);Check(slot>=0,"Gift has a discardable replacement");Step(s=>s.ReplaceForGift(slot));}
                    else Step(s=>s.AdvanceDialogue());continue;
                }
                if(game.InGravityTraining)
                {
                    var training=game.State.Battle!;
                    if(training.EventCursor<training.Events.Count){Step(s=>s.AdvanceEvent());continue;}
                    if(game.CanCompleteGravityAttempt){var won=game.State.Phase==PcPhase.Victory;Step(s=>s.CompleteGravityAttempt());if(won)wins++;continue;}
                    if(game.State.Story!.Gravity!.Menu==PcKingKaiMenu.Commands){Step(s=>s.ChooseGravityCommand(0));continue;}
                    Check(game.State.Story.Gravity.Menu==PcKingKaiMenu.Cards,"Training waits for a native card choice");
                    var card=Enumerable.Range(0,5).Where(c=>!training.UsedCards.Contains(c)).OrderByDescending(c=>game.State.Hand[c].Attack).First();Step(s=>s.CommitGravityCard(card));rounds++;continue;
                }
                if(game.State.Battle is{} battle)
                {
                    if(battle.EventCursor<battle.Events.Count||battle.RewardReceipt is not null){Step(s=>s.AdvanceEvent());continue;}
                    Check(game.State.Phase!=PcPhase.Defeat,"Actual continued party was defeated after native event cleanup; preserve its stopped state");
                    if(game.State.Phase==PcPhase.Victory){Step(s=>s.CompleteVictory());wins++;continue;}
                    if(battle.Round==1)Capture("earned-encounter-"+battle.Encounter+"-before",cursor);
                    // A saved retry uses ordinary owned cards. Required Gohan
                    // survival is not tested by repeatedly losing without healing.
                    if(battle.Encounter is 77 or 78 or 79 or 80 or 81 or 104 or 105&&game.CanOpenBattleItems&&game.State.Story?.GinyuSolo?.BodyState!=2)
                    {
                        if(battle.Encounter is 79 or 80 or 104 or 105&&battle.Round==1)
                        {
                            var freeze=game.State.Inventory.FindIndex(i=>i.Id==7);var strongest=battle.Enemies.Select((p,i)=>(p,i)).OrderByDescending(v=>v.p.Bp).First().i;
                            var weaken=game.State.Inventory.FindIndex(i=>i.Id==29);
                            if(weaken>=0&&game.BattleItemTargets(weaken).Contains(strongest))
                            {
                                Step(s=>s.UseBattleItem(weaken,strongest));items++;
                                while(game.CardUtilityActive)Step(s=>s.TickCardUtility());
                            }
                            if(freeze>=0&&game.BattleItemTargets(freeze).Contains(strongest)){Step(s=>s.UseBattleItem(freeze,strongest));items++;}
                        }
                        var dragon=game.State.Inventory.FindIndex(i=>i.Id==14);
                        if(dragon>=0&&game.CanUseShenron(dragon)&&game.PlanningPlayers.Any(i=>game.State.Party[i].Curve is 0 or 1&&game.State.Party[i].Hp*4<game.State.Party[i].MaxHp*3))
                        {Step(s=>s.UseBattleItem(dragon,-1));items++;}
                        if(battle.Encounter==81&&game.State.Party[0] is{Id:57,Kaioken:null}&&!game.State.Hand.Any(c=>c.Style==5))
                        {
                            var kiCard=game.State.Inventory.FindIndex(i=>i.Id==12);var best=Enumerable.Range(0,5).OrderByDescending(i=>game.State.Hand[i].Attack).First();
                            if(kiCard>=0&&game.HandItemTargets(kiCard).Contains(best)){Step(s=>s.UseHandItem(kiCard,best));items++;}
                        }
                        foreach(var player in game.PlanningPlayers.ToArray())
                        {
                            var actor=game.State.Party[player];
                            if(actor.Hp*3<actor.MaxHp)
                            {
                                foreach(var item in new[]{8,0,1,2})
                                {
                                    var slot=game.State.Inventory.FindIndex(i=>i.Id==item);
                                    if(slot<0||!game.BattleItemTargets(slot).Contains(player))continue;
                                    Step(s=>s.UseBattleItem(slot,player));items++;break;
                                }
                            }
                            var boost=actor.Curve==1?6:actor.Curve==7?5:-1;
                            var power=game.State.Inventory.FindIndex(i=>i.Id==boost);
                            if(power>=0&&game.BattleItemTargets(power).Contains(player)){Step(s=>s.UseBattleItem(power,player));items++;}
                        }
                        battle=game.State.Battle!;
                    }
                    Console.WriteLine($"Actual encounter{battle.Encounter},round{battle.Round}:party {string.Join(';',game.State.Party.Select(p=>$"{p.Id}:{p.Hp}/{p.Ki}"))}; enemies {string.Join(';',battle.Enemies.Select(p=>$"{p.Id}:{p.Hp}"))}");
                    Check(++rounds<300,"Actual cave battle round limit");
                    var cards=Enumerable.Range(0,5).OrderByDescending(c=>game.State.Hand[c].Attack).ToList();var orders=new List<PcOrder>();
                    foreach(var player in game.PlanningPlayers.OrderByDescending(p=>game.State.Party[p].Bp).Take(5))
                    {
                        var actor=game.State.Party[player];var preferKi=actor.Ki>=10&&battle.Enemies.Any(e=>e.Hp>0&&e.Bp>=actor.Bp/2);var card=preferKi?cards.OrderByDescending(c=>game.State.Hand[c].Style==5).ThenByDescending(c=>game.State.Hand[c].Attack).First():cards[0];cards.Remove(card);var skill=0;var enemy=battle.Enemies.Where(e=>e.Hp>0&&!e.Unavailable).OrderByDescending(e=>e.Bp).First();
                        if(enemy.Bp>=actor.Bp/2)skill=game.AvailableSkills(player,card).Where(s=>s>0&&new[]{2,5,6,8,9,10,12,14,17,25,29,32,38,43,48,52,63}.Contains(content.Data.ResolveAction(actor.Id,s,game.State.Hand[card].Attack).ActionId)).OrderByDescending(s=>game.SkillCost(player,card,s)).FirstOrDefault();
                        if(actor.Id==57&&actor.Kaioken is null&&enemy.Bp>=actor.Bp)
                        {
                            var boost=game.AvailableSkills(player,card).FirstOrDefault(s=>s>0&&content.Data.ResolveAction(actor.Id,s,game.State.Hand[card].Attack).ActionId==51);
                            if(boost>0)skill=boost;
                        }
                        var targets=game.BattleOrderTargets(player,card,skill);var target=targets.Contains(PcSession.AllBattleTargets)?PcSession.AllBattleTargets:targets.OrderBy(t=>battle.Enemies[t].Bp).ThenBy(t=>battle.Enemies[t].Hp).First();orders.Add(new(player,card,skill,target));
                    }
                    Step(s=>s.CommitRound(orders));
                    if(game.State.Story?.GinyuSolo?.BodyState==2)Capture("earned-solo-body-switch-round-"+game.State.Battle!.Round,cursor);
                    continue;
                }
                if(game.NamekStoryConfirmation){Step(s=>s.ContinueNamekStoryPage());continue;}
                if(game.StoryNeedsTicks){Step(s=>s.TickStory());continue;}
                if(game.State.PendingFieldScript is not null){Step(s=>Check(s.ContinuePendingStory(),"Field request has a native owner"));continue;}
                Check(game.State.Story is null,"Unexpected native story boundary: "+game.State.Story?.Stage);return;
            }
            throw new InvalidOperationException("Actual cave service did not release field control");
        }
        bool Hit(int x,int y,int ox,int oy,int w,int h)=>unchecked((ushort)(ox-x+w))<((w*2)&255)&&unchecked((ushort)(oy-y+h))<((h*2)&255);
        void Navigate(int tx,int ty,PcWarp? targetWarp=null,int? expectedMap=null,int? targetDoor=null,bool stopOnStory=false)
        {
            Service();var mapId=game.State.Map;var map=content.Data.Map(mapId);var flying=game.State.Flying;var distance=flying?4:1;
            for(var retry=0;retry<20;retry++)
            {
                if(expectedMap is{} expected&&game.State.Map==expected)return;
                Check(game.State.Map==mapId,"Navigation stays on its expected map");
                var saved=game.Save();var start=(X:game.State.X,Y:game.State.Y);var open=new PriorityQueue<(int X,int Y),int>();open.Enqueue(start,0);
                var cost=new Dictionary<(int X,int Y),int>{{start,0}};var previous=new Dictionary<(int X,int Y),((int X,int Y) At,int Dx,int Dy)>();(int X,int Y)? goal=null;
                var objects=game.VisibleObjects;var npcs=game.VisibleNpcs;
                while(open.TryDequeue(out var at,out _))
                {
                    if(targetWarp is not null?PcNamekCaveTravel.Hits(targetWarp,at.X,at.Y):Math.Abs(at.X-tx)<distance&&Math.Abs(at.Y-ty)<distance){goal=at;break;}
                    Check(cost.Count<1500000,"Navigation search bound");
                    foreach(var (dx,dy,direction) in new[]{(0,-1,1),(-1,0,2),(1,0,3),(0,1,0)})
                    {
                        if(direction==0?at.Y>=map.Height-16:direction==1?at.Y<16:direction==2?at.X<16:at.X>=map.Width-16)continue;
                        if(!can(at.X,at.Y,flying,direction))continue;
                        var next=(X:at.X+dx*distance,Y:at.Y+dy*distance);
                        if(!flying)
                        {
                            if(map.Warps.Any(w=>w!=targetWarp&&PcNamekCaveTravel.Hits(w,next.X,next.Y)))continue;
                            var px=at.X+(direction==2?-4:direction==3?4:0);var py=at.Y+(direction==0?4:direction==1?-8:0);
                            if(objects.Any(o=>Hit(px,py,o.X,o.Y,o.HalfWidth,o.HalfHeight)&&!(o.Id==targetDoor&&direction==1)))continue;
                            if(npcs.Any(n=>Hit(px,py,n.X,n.Y,n.HalfWidth,n.HalfHeight)&&!(n.TriggerScript is 29 or 40&&(n.TriggerCondition is null||!game.QuestFlag(n.TriggerCondition.Value)))))continue;
                        }
                        var c=cost[at]+distance;if(cost.TryGetValue(next,out var old)&&old<=c)continue;cost[next]=c;previous[next]=(at,dx,dy);open.Enqueue(next,c+Math.Abs(tx-next.X)+Math.Abs(ty-next.Y));
                    }
                }
                Check(game.Save()==saved,"Read-only path planning leaves all native game state intact");plans++;
                Check(goal is not null,$"No ordinary {(flying?"flight":"walking")} path onmap{mapId} from{start} toward{tx}/{ty}");
                var path=new List<((int X,int Y) Next,int Dx,int Dy)>();for(var at=goal!.Value;at!=start;){var p=previous[at];path.Add((at,p.Dx,p.Dy));at=p.At;}path.Reverse();
                Console.WriteLine($"Native path map{mapId}:{start}->{goal},inputs{path.Count},flight{flying}");
                var replan=false;
                foreach(var move in path)
                {
                    Step(s=>s.Move(move.Dx,move.Dy,fastFlight:flying));
                    if(stopOnStory&&(game.State.Story is not null||game.State.PendingFieldScript is not null))return;
                    if(game.State.Map!=mapId){Check(expectedMap==game.State.Map,"Actual movement reached its named destination map before story service");return;}
                    Service();
                    if(game.State.Map!=mapId){Check(expectedMap==game.State.Map,"Actual movement reached its named destination map");return;}
                    if((game.State.X,game.State.Y)!=move.Next){replan=true;break;}
                }
                if(!replan)return;
            }
            throw new InvalidOperationException("Actual navigation kept losing its movement path");
        }
        void FlyLand(int x,int y)
        {Service();Check(game.State.Map is 11 or 27&&game.State.RoomDoor is null,"Ordinary outdoor/cave flight origin");if(!game.State.Flying)Step(s=>Check(s.ToggleFlight(),"Takeoff succeeds"));Navigate(x,y);Step(s=>Check(s.ToggleFlight(),"Landing succeeds at the approached ground"));}
        int MainCave()=>game.QuestFlag(158)?27:13;
        void Warp(int destination)
        {
            Service();var warp=content.Data.Map(game.State.Map).Warps.Single(w=>w.DestinationMap==destination);var expected=destination==13&&game.QuestFlag(158)?27:destination==12&&game.QuestFlag(159)?26:destination==15&&game.QuestFlag(157)?8:destination;
            Navigate(warp.X,warp.Y,warp,expected);Check(game.State.Map==expected,"Actual cave warp applies its earned layout alias");
        }
        void Crank(int room)
        {
            Service();if(game.State.Map!=room){Check(game.State.Map==MainCave(),"Crank approach starts in the cave");if(game.QuestFlag(room))return;Warp(room);}
            if(!game.QuestFlag(room)){Navigate(128,68);Step(s=>s.Move(0,-1));Step(s=>s.Search());Service();Check(game.QuestFlag(room),"Physical crank records its actual room");}
            Warp(13);
        }
        var actions=new (string Name,Action Input)[]{
            ("cave13-landing",()=>FlyLand(304,2744)),
            ("cave13-entered",()=>{if(game.State.Map==11)Warp(13);Check(game.State.Map==13,"First puzzle cave entry");}),
            ("crank36",()=>Crank(36)),("crank38",()=>Crank(38)),("crank41",()=>Crank(41)),
            ("cave-clue",()=>{Check(game.QuestFlag(158),"Three distinct correct cranks unlock the physical cave");if(!game.QuestFlag(4)){FlyLand(1664,320);Step(s=>s.Move(0,-1));Step(s=>s.Search());Service();}Check(game.QuestFlag(4),"Look at the real AE clue earns the fairy condition");}),
            ("cave13-exited",()=>{if(game.State.Map!=11)Warp(11);}),
            ("four-star-ball",()=>{if(!game.QuestFlag(6)){FlyLand(1164,1932);Navigate(1164,1916);Service();}Check(game.QuestFlag(6)&&game.State.Inventory.Any(i=>i.Id==36),"Actual field contact receives the four-star ball");}),
            ("cave12-landing",()=>FlyLand(856,1000)),
            ("cave12-entered",()=>{if(game.State.Map==11)Warp(12);Check(game.State.Map is 12 or 26,"Second cave entry");}),
            ("fairy-opened",()=>{if(!game.QuestFlag(159)){Navigate(360,900);Step(s=>s.Move(1,0));Step(s=>s.Search());Service();}Check(game.State.Map==26&&game.QuestFlag(159),"Actually walked spring opens the physical passage");}),
            ("western-passage",()=>{if(game.State.Map!=15)Warp(15);}),
            ("bobo-defeated",()=>{if(!game.QuestFlag(30)){Navigate(512,788);Step(s=>s.Move(0,-1));Service();}Check(game.QuestFlag(30),"Actual guard victory earns passage");}),
            ("inner-passage",()=>{if(game.State.Map!=19)Warp(19);}),
            ("guru-world",()=>{if(game.State.Map!=11)Warp(11);}),
            ("guru-landing",()=>FlyLand(896,552)),
            ("guru-lower",()=>{if(game.State.RoomDoor!=63)Navigate(896,540,expectedMap:51,targetDoor:63);Check(game.State.RoomDoor==63,"Actual movement enters Guru house");}),
            ("guru-powered",()=>{if(!game.QuestFlag(2)){for(var i=0;i<80&&game.State.RoomDoor==63;i++){Step(s=>s.Move(0,-1));Service();}}Check(game.QuestFlag(2)&&game.QuestFlag(3)&&game.State.Party.Any(p=>p.Curve==8),"Actual Guru power,gift andtemporary Nail");}),
            ("guru-descended",()=>{for(var i=0;i<60&&game.State.RoomDoor==50;i++){Step(s=>s.Move(0,1));Service();}Check(game.State.RoomDoor==63,"Actual upper-floor descent");}),
            ("guru-departed",()=>{for(var i=0;i<120&&game.State.RoomDoor==63;i++){Step(s=>s.Move(0,1));Service();}Check(game.State is{Map:11,RoomDoor:null,Story:null}&&game.QuestFlag(27)&&game.State.Party.All(p=>p.Curve!=8),"Actual Guru departure returns field control andstores Nail");})
        };
        actions=actions.Concat(new (string Name,Action Input)[]{
            ("return-cave19-landing",()=>FlyLand(600,488)),
            ("return-cave19-entered",()=>{if(game.State.Map==11)Warp(19);Check(game.State.Map==19,"Actual return enters the inner passage");}),
            ("return-guru-cave",()=>{if(game.State.Map!=8)Warp(15);Check(game.State.Map==8,"Guru power unlocks the physical return cave");}),
            ("return-fairy-cave",()=>{if(game.State.Map!=26)Warp(12);}),
            ("zarbon-request",()=>{if(game.State.Map!=11)Warp(11);Check(game.State.Story?.Zarbon?.Phase==PcZarbonPhase.BeforeArrival,"Actual post-Guru world reconstruction requests Zarbon");}),
            ("zarbon-to-ship",()=>{Service();Check(game.State is{Map:62,RoomDoor:159,Story:null}&&game.State.GokuShipField is not null&&game.State.Party.Single().Curve==0,"Actual two-form Zarbon victory andaftermath restore Goku ship control");})
        }).ToArray();
        actions=actions.Concat(new (string Name,Action Input)[]{
            ("later-ship-food",()=>{
                Check(game.State is{Map:62,RoomDoor:159,Story:null},"Later training begins at earned ship control");
                for(var i=0;i<11;i++)Step(s=>s.Move(1,0));for(var i=0;i<20;i++)Step(s=>s.Move(0,-1));for(var i=0;i<41;i++)Step(s=>s.Move(1,0));Step(s=>s.Move(0,-1));
                Step(s=>s.Talk());Service();Check(game.State.Party[0].Hp==game.State.Party[0].MaxHp&&game.State.Party[0].Ki==game.State.Party[0].MaxKi,"Actual ship food restores Goku normally");
                for(var i=0;i<41;i++)Step(s=>s.Move(-1,0));for(var i=0;i<20;i++)Step(s=>s.Move(0,1));for(var i=0;i<11;i++)Step(s=>s.Move(-1,0));
            }),
            ("later-gravity-room",()=>{
                for(var i=0;i<20&&game.State.RoomDoor==159;i++)Step(s=>s.Move(0,-1));Service();Check(game.State.RoomDoor==158&&game.State.Map==61,"Actual doorway reaches later gravity room");
                for(var i=0;i<16;i++)Step(s=>s.Move(0,1));for(var i=0;i<48;i++)Step(s=>s.Move(1,0));
                Check(game.State.X==128&&game.State.Y==144,"Ordinary walking reaches machine approach");
            })
        }).Concat(Enumerable.Range(6,5).Select(day=>(Name:"later-gravity-day-"+day,Input:(Action)(()=>{
            Service();if(game.GokuTravelDays<day){Check(game.State.RoomDoor==158&&game.State.Story is null,"Actual later attempt starts at the machine");for(var i=0;i<8&&game.State.PendingFieldScript is null;i++)Step(s=>s.Move(0,-1));Service();}
            Check(game.GokuTravelDays>=day,"An actual gravity win advances the travel day");
        })))).ToArray();
        actions=actions.Concat(new (string Name,Action Input)[]{
            ("jeice-burter",()=>{
                // A retained boundary-chase checkpoint may already own78.
                // Complete its real round/events before any further approach.
                Service();
                for(var i=0;i<40&&!game.QuestFlag(27);i++){Step(s=>s.Move(0,-1));Service();}
                Check(game.State is{Map:16,Story:null,Phase:PcPhase.Field}&&game.QuestFlag(27)&&game.QuestFlag(31)&&(!game.QuestFlag(28)||!game.QuestFlag(29)),"Actual adjacent contact wins the pair fight and leaves the surviving opponent in the field");
            })
        }).ToArray();
        actions=actions.Concat(new (string Name,Action Input)[]{
            ("captain-contact",()=>{
                Check(game.State is{Map:16,Story:null,Phase:PcPhase.Field}&&game.QuestFlag(31),"Captain approach starts after the actual pair fight");
                if(!game.State.Flying)Step(s=>Check(s.ToggleFlight(),"Actual northern takeoff"));
                Navigate(1976,956,stopOnStory:true);
                Check(game.State.Story?.GokuCapsule is{Script:50},"Ordinary northern flight reaches Goku's capsule and captain contact");
            }),
            ("ginyu-completed",()=>{
                Service();Check(game.State is{Map:16,Story:null,Phase:PcPhase.Field}&&game.QuestFlag(34)&&!game.QuestFlag(10),"Actual Ginyu/body-change outcome and final cinematic release the field");
            })
        }).ToArray();
        Check(cursor>=0&&cursor<actions.Length,"Resume cursor names a real unfinished route step");
        try
        {
            Service();for(;cursor<actions.Length;cursor++){Console.WriteLine($"Earned route step{cursor}:{actions[cursor].Name}");actions[cursor].Input();Capture("earned-"+actions[cursor].Name,cursor+1);milestones.Add(new{Step=cursor,Name=actions[cursor].Name,Save=Path.Combine(root,"earned-"+actions[cursor].Name+".pcsave.json")});}
            Check(SHA256.HashData(File.ReadAllBytes(sourcePath)).SequenceEqual(SHA256.HashData(original)),"Earlier earned checkpoint remains unchanged");
            Check(game.State is{Map:16,RoomDoor:null,Story:null}&&game.State.GokuShipField is null&&game.GokuTravelDays==10,"Actual Ginyu completion returns earned Namek control");Trace(true);
            return [$"Earned Namek continuation:{steps} public inputs/{futures} saved futures/{rounds} battle rounds/{wins} victories/{plans} read-only path plans. Executed step{from} throughstep{cursor}; retained checkpoint chain covers earlier sections. Final Ginyu outcome and cinematic release Namek control without stat/flag edits,ROM/core,player writes,window,audio device orhuman Ki use. Captures:{root}","Continues actual imported Namek progress;not uninterrupted NewGame campaign acceptance."];
        }
        catch{var stopped=Path.Combine(root,"earned-cave-route-stopped.pcsave.json");File.WriteAllText(stopped,game.Save());File.WriteAllText(Path.Combine(root,"earned-cave-route-stopped.resume.json"),JsonSerializer.Serialize(new{Save=stopped,Cursor=cursor}));Trace(false);throw;}
    }
}
