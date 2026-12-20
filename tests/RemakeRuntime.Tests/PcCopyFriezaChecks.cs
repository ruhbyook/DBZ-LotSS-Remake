using DbzLotss.RemakeCore.Content.Effects;
using System.Reflection;
using System.Text.Json;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeRuntime;
internal static class PcCopyFriezaChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var data=content.Data;var futures=0;var guards=0;var ai=0;var rounds=0;var moves=0;
        void Check(bool x,string why){if(!x)throw new InvalidOperationException(why);}
        string Json(object x)=>JsonSerializer.Serialize(x);
        void Step(PcSession g,Action<PcSession> action){var save=g.Save();var copy=PcSession.Restore(content,save);Check(copy.Save()==save,"Copy-Frieza canonical save");action(g);action(copy);Check(g.Save()==copy.Save(),"Copy-Frieza exact saved future");_=PcSession.Restore(content,g.Save());futures++;}
        void Drain(PcSession g){while(g.State.Battle is{} b&&b.EventCursor<b.Events.Count)Step(g,x=>x.AdvanceEvent());}
        void Reject(PcSession g,Action<PcSave> change){var s=JsonSerializer.Deserialize<PcSave>(g.Save())!;change(s);try{PcSession.Restore(content,Json(s));}catch(InvalidDataException){guards++;return;}throw new InvalidOperationException("Malformed copy-Frieza save accepted");}
        var source=new OriginalEffectData(rom);
        void Bytes(int address,string hex){var bytes=Convert.FromHexString(hex);for(var i=0;i<bytes.Length;i++)Check(source.ReadByte(address+i)==bytes[i],"Read-only IDA source rule at"+address.ToString("X6"));}
        Bytes(0x06D9E3,"1B12115803EBD9010B1905DA1020248F1C102013801187240F071040248F071217DA288F10101B2B280F10401324008010201B2C10200C1A0C0A1B4D0B182ADA05F10016122EDA053601161B2E1B2D01");
        Bytes(0x03D8F5,"AD400CC905902CA9058D2700EEDC01EEDC01EEDC01AD481609408D4816A91922ACAE03BD700105119D7001AD830109018D83014C79D5");
        Bytes(0x038AE6,"A93922B78803226A8E03B002A9FF6B");
        Check(source.ReadWord(0x06D109+51*2)==0xD9E3&&source.ReadWord(0x038A11+99*2)==0x8AE6&&source.ReadByte(0x05A15F+17)==3,"Original cave script/AI/class9 defeat selectors");
        Check(data.Actor(99) is{Level:32,Hp:250,Ki:150,Bp:98300,Experience:650}&&data.Encounters.Single(e=>e.Id==88).Slots.SequenceEqual(new int?[]{99,null,null,null,null}),"Actual copy-Frieza data andformation");
        Check(data.Items.Single(i=>i.Id==33).Name.Contains("1")&&Enumerable.Range(34,6).All(id=>data.Items.Single(i=>i.Id==id).Name.Contains((id-32).ToString())),"Ginyu item33 is one-star;the cave holds remaining two-through-seven stars");
        foreach(var attack in Enumerable.Range(1,9))foreach(var ki in new[]{0,1,4,10,25,150})foreach(var cursor in Enumerable.Range(0,6))foreach(var mode in new byte[]{0,5})
        {
            var p=data.CreateActor(99);p.CardAttack=(byte)attack;p.CurrentKi=ki;p.ActionCursor=(byte)cursor;p.Mode=mode;
            var expected=PcReferenceCombat.EnemyAction(rom,99,(byte)attack,mode,p.CurrentHp,ki,(byte)cursor,1,maxHp:p.MaxHp);var found=PcEnemyActions.Resolve(data,p,1);
            Check((found.ActionId,found.Metadata,found.Scale,p.ActionCursor,p.Control)==(expected.Action,expected.Metadata,expected.Scale,expected.Cursor,expected.Control),$"Copy-Frieza39 proposal/expanded side data:{attack}/{ki}/{cursor}/{mode}");ai++;
        }
        foreach(var actor in data.Actors.Where(a=>a.Hp>0&&a.Bp>0))Check(PcFighter.Create(data,actor.Id).Level==actor.Level,"Ordinary enemy factory retains source level,not default1");
        var g=PcSession.Restore(content,File.ReadAllText(PcCapturePaths.State(content,output,"ginyu-party-burter-swapped-field")));
        var before=g.Save();var stored=Json(g.State.StoredParty);var gravity=Json(g.State.StoredGravityWins!);var inventory=Json(g.State.Inventory);var stats=Json(g.State.Party);var zeni=g.State.Zeni;
        // Terrain-only path planning chooses ordinary flight controls. It is not
        // a movement oracle or a source of campaign progress. Encounters are
        // explicitly suppressed in this travel component.
        void FlyTo(PcSession game,int tx,int ty)
        {
            if(!game.State.Flying)Step(game,x=>Check(x.ToggleFlight(),"Flight begins"));
            var can=typeof(PcSession).GetMethod("CanStand",BindingFlags.Instance|BindingFlags.NonPublic)!.CreateDelegate<Func<int,int,bool,int,bool>>(game);
            var start=(game.State.X,game.State.Y);var target=(tx,ty);var queue=new Queue<(int X,int Y)>();queue.Enqueue(start);
            var previous=new Dictionary<(int,int),((int,int) Parent,int Dx,int Dy)>();previous[start]=(start,0,0);
            var directions=new[]{(0,-1,1),(-1,0,2),(1,0,3),(0,1,0)};
            while(queue.Count>0&&!previous.ContainsKey(target))
            {
                var at=queue.Dequeue();foreach(var (dx,dy,d) in directions)
                {
                    var next=(at.X+dx*8,at.Y+dy*8);if(previous.ContainsKey(next))continue;
                    if(!Enumerable.Range(0,2).All(i=>can(at.X+dx*i*4,at.Y+dy*i*4,true,d)))continue;
                    previous[next]=(at,dx,dy);queue.Enqueue(next);
                }
            }
            Check(previous.ContainsKey(target),$"Ordinary flight path reaches{tx}/{ty} onmap{game.State.Map}");
            var path=new List<(int Dx,int Dy)>();for(var at=target;at!=start;){var step=previous[at];path.Add((step.Dx,step.Dy));at=step.Parent;}path.Reverse();
            foreach(var (dx,dy) in path)for(var i=0;i<2;i++){game.State.EncounterDelay=59;Check(game.Move(dx,dy,true),"Flight follows actual terrain");moves++;}
            Check(game.State.X==tx&&game.State.Y==ty,"Actual flight arrives at planned coordinate");Step(game,x=>Check(x.ToggleFlight(),"Landing succeeds"));
        }
        FlyTo(g,1840,688);for(var i=0;i<16&&g.State.Map==16;i++)Step(g,x=>{x.State.EncounterDelay=59;x.Move(0,-1);moves++;});
        Check(g.State.Map==17&&g.State.X==384&&g.State.Y==32&&g.State.Story is null,"Actual cave warp enters free field,not an automatic fight");
        Check(Json(g.State.StoredParty)==stored&&Json(g.State.StoredGravityWins!)==gravity&&Json(g.State.Inventory)==inventory&&g.State.Zeni==zeni&&Json(g.State.Party)==stats,"Travel preserves earned party,stored Goku,ten training counters,items andZeni");
        FlyTo(g,352,1504);for(var i=0;i<24&&g.State.Story is null;i++)Step(g,x=>{x.State.EncounterDelay=59;x.Move(0,-1);moves++;});
        Check(g.State.Story?.CopyFrieza?.Phase==PcCopyFriezaPhase.Battle&&g.State.Phase==PcPhase.Battle&&g.State.Battle is{Encounter:88}&&g.State.Battle.Enemies[0] is{Id:99,Level:32,Hp:250,Ki:150,MaxHp:250,MaxKi:150},"Ordinary contact begins actual copy-Frieza battle");
        Check(Json(g.State.StoredParty)==stored&&Json(g.State.StoredGravityWins!)==gravity&&Json(g.State.Inventory)==inventory,"Battle entry preserves stored progression");
        var planning=g.Save();File.WriteAllText(PcCapturePaths.State(content,output,"copy-frieza-planning"),planning);
        Reject(g,s=>s.Story!.CopyFrieza!.Phase=(PcCopyFriezaPhase)9);Reject(g,s=>s.Story!.GinyuParty=new());Reject(g,s=>s.Story!.CopyFrieza!.OriginY++);Reject(g,s=>s.StoryFlags.Add("quest:10"));Reject(g,s=>s.StoryFlags.Remove("quest:12"));Reject(g,s=>s.Battle!.Encounter=87);Reject(g,s=>s.Battle!.Enemies[0].Id=5);Reject(g,s=>s.Story!.CopyFrieza!.Opponent=new());Reject(g,s=>s.Story!.CopyFrieza!.CompletedRounds=1);Reject(g,s=>s.Battle!.Round=7);Reject(g,s=>s.Story!.Stage=PcStoryStage.NamekGinyuParty);
        var actual=PcSession.Restore(content,planning);Step(actual,x=>x.CommitRound(x.PlanningPlayers.Select((p,i)=>new PcOrder(p,i,Skill:0,Target:x.BattleOrderTargets(p,i,0).Single())).ToArray()));Drain(actual);rounds++;
        File.WriteAllText(PcCapturePaths.State(content,output,"copy-frieza-first-round"),actual.Save());
        PcSession Controlled()
        {
            var f=PcSession.Restore(content,planning);foreach(var p in f.State.Party){p.Hp=p.MaxHp=60000;p.Bp=1;p.Ki=0;p.Status=0;p.StatusGate=0;}
            var e=f.State.Battle!.Enemies[0];e.Hp=e.MaxHp=60000;e.Bp=1;e.Ki=0;e.Status=0;e.StatusGate=0;return f;
        }
        void Round(PcSession f,bool lethal=false)
        {
            foreach(var p in f.State.Party)p.Bp=lethal?0x700000:1;
            f.State.Hand=Enumerable.Range(0,5).Select(_=>new PcCard((byte)(lethal?9:1),8,0)).ToList();
            var e=f.State.Battle!.Enemies[0];e.Attack=1;e.Defense=8;e.Style=0;e.Bp=1;
            var unspent=5-f.PlanningPlayers.Count();
            Step(f,x=>x.CommitRound(x.PlanningPlayers.Select((p,i)=>new PcOrder(p,i,Skill:0,Target:x.BattleOrderTargets(p,i,0).Single())).ToArray()));
            if(f.State.Phase==PcPhase.Battle&&f.State.Battle!.Round==6)
                Check(f.State.Story!.CopyFrieza!.RevealHandCount==unspent,"Fifth-round reveal retains the actual unspent hand before refill");
            if(f.State.Phase==PcPhase.Battle&&f.State.Battle!.Round==6&&f.State.Battle.EventCursor<f.State.Battle.Events.Count)
                Check(f.State.Story!.CopyFrieza!.Phase==PcCopyFriezaPhase.Battle&&!f.QuestFlag(25),"Fifth-round events drain before the callback takes field control");
            Drain(f);rounds++;
        }
        var timed=Controlled();var xp=timed.State.Party.Select(p=>p.Experience).ToArray();
        for(var i=0;i<5;i++)
        {
            Round(timed);if(i<4)Check(timed.State.Phase==PcPhase.Battle&&timed.State.Battle!.Round==i+2&&!timed.QuestFlag(25),"No early cave callback beforefive completed rounds");
        }
        Check(timed.State.Phase==PcPhase.Field&&timed.State.Battle is null&&timed.State.Story?.CopyFrieza is{Phase:PcCopyFriezaPhase.RevealRequest,TimedExit:true,CompletedRounds:5,Opponent.Hp:>0}&&timed.QuestFlag(25)&&timed.QuestFlag(152),"Sixth-planning callback retains living opponent andoriginal reveal flags");
        Check(xp.SequenceEqual(timed.State.Party.Select(p=>p.Experience))&&Json(timed.State.Inventory)==inventory&&Json(timed.State.StoredParty)==stored&&!timed.QuestFlag(10),"Scripted exit awards no XP,Dragon Ball,heal orreplay");
        Check(timed.State.Story!.CopyFrieza is{RevealCadence:1,RevealHandCount:>=0 and<=5},"Actual fifth-round callback selects source video cadence and retained cards");
        Reject(timed,s=>s.Story!.CopyFrieza!.RevealCadence=2);Reject(timed,s=>s.Story!.CopyFrieza!.RevealHandCount=6);
        Check(timed.StoryNeedsTicks&&!timed.Move(0,1),"Native reveal owns the retained request andlocks ordinary movement");
        Step(timed,x=>x.AdvanceEvent());File.WriteAllText(PcCapturePaths.State(content,output,"copy-frieza-timed-reveal-request"),timed.Save());
        Reject(timed,s=>s.Story!.CopyFrieza!.Opponent!.Hp=0);Reject(timed,s=>s.Story!.CopyFrieza!.CompletedRounds=4);Reject(timed,s=>s.StoryFlags.Remove("quest:25"));Reject(timed,s=>s.StoryFlags.Remove("quest:152"));Reject(timed,s=>s.Story!.CopyFrieza!.Opponent!.Ki=-1);Reject(timed,s=>s.Story!.CopyFrieza!.TimedExit=false);Reject(timed,s=>s.Story!.CopyFrieza!.Opponent!.Id=5);
        foreach(var victoryRound in new[]{1,5})
        {
            var f=Controlled();for(var i=1;i<victoryRound;i++)Round(f);f.State.Battle!.Enemies[0].Hp=1;
            // Seed selection is an isolated lethal-hit component,not an earned
            // campaign victory. The fifth-round case executes allfive rounds.
            var snapshot=f.Save();PcSession? win=null;
            for(ushort seed=0;seed<256;seed++){var probe=PcSession.Restore(content,snapshot);probe.State.AttackRandom=seed;Round(probe,true);if(probe.State.Phase==PcPhase.Victory){win=probe;break;}}
            Check(win is not null,"Controlled normal cave KO is reachable");f=win!;
            var presented=PcSession.Restore(content,f.Save());
            Step(presented,x=>Check(x.BeginVictoryPresentation(),"Actual cave victory starts the native XP presentation"));
            var captionTicks=0;
            while(presented.VictoryPresentationActive)
            {Check(++captionTicks<2500,"Cave reward presentation terminates");Step(presented,x=>
                {if(x.VictoryCaptionGate is{Kind:EffectCaptionGateKind.Page or EffectCaptionGateKind.Confirmation})x.ConfirmVictoryPresentation();x.TickVictoryPresentation();});}
            Check(presented.State.Story?.CopyFrieza is{RevealCadence:2,Phase:PcCopyFriezaPhase.RevealRequest,ExitCaption:not null},"The final XP/level page supplies the fast return caption");
            File.WriteAllText(PcCapturePaths.State(content,output,$"copy-frieza-round{victoryRound}-caption-request"),presented.Save());
            Reject(presented,state=>state.Story!.CopyFrieza!.ExitCaption=state.Story.CopyFrieza.ExitCaption! with{Steps=-1});
            Reject(presented,state=>state.Story!.CopyFrieza!.Phase=PcCopyFriezaPhase.Rise);
            var pictureSave=presented.Save();var picture=PcFieldRenderer.Render(presented,256,239);
            Check(presented.Save()==pictureSave&&picture.SequenceEqual(PcFieldRenderer.Render(PcSession.Restore(content,pictureSave),256,239)),"Outgoing reward caption is read-only and exact after saving");
            for(var tick=0;tick<34;tick++)Step(presented,x=>x.TickStory());
            Check(presented.State.Story!.CopyFrieza is{Phase:PcCopyFriezaPhase.FastWait,Timer:33,ExitCaption:null,RisePixels:0},"The outgoing caption is released once the source black loading interval begins");
            var earned=f.State.Party.Select(p=>p.Experience).ToArray();var victoryItems=f.State.Inventory.Concat(data.BattleDropChoices[88][f.State.AttackRandom&15].Take(24-f.State.Inventory.Count).Select(id=>new PcInventoryItem(id,0))).ToArray();Step(f,x=>PcBattleDropChecks.FinishVictory(x));
            Check(f.State.Story?.CopyFrieza is{Phase:PcCopyFriezaPhase.RevealRequest,TimedExit:false,RevealCadence:2,Opponent.Hp:0}&&f.State.Story.CopyFrieza.CompletedRounds==victoryRound&&!f.QuestFlag(25)&&!f.QuestFlag(152),"Ordinary first/fifth-round victory keeps the fast reveal branch");
            Check(f.State.Party.Select(p=>p.Experience).SequenceEqual(earned.Select(v=>v+650))&&Json(f.State.Inventory)==Json(victoryItems)&&!f.QuestFlag(10),"Actual original650XP once;remaining Dragon Balls are not pre-granted");
            var stable=f.Save();try{PcBattleDropChecks.FinishVictory(f);throw new Exception("Double XP accepted");}catch(InvalidOperationException){Check(f.Save()==stable,"Repeated reward rejection is atomic");}
            Reject(f,s=>s.Story!.CopyFrieza!.Opponent!.Hp=1);Reject(f,s=>s.Story!.CopyFrieza!.CompletedRounds=0);
            File.WriteAllText(PcCapturePaths.State(content,output,$"copy-frieza-round{victoryRound}-reveal-request"),f.Save());
        }
        foreach(var defeatRound in new[]{1,5})
        {
        var defeated=false;for(ushort seed=0;seed<256&&!defeated;seed++)
        {
            var f=Controlled();f.State.Battle!.Round=defeatRound;f.State.Party[0].Hp=1;f.State.AttackRandom=seed;var e=f.State.Battle!.Enemies[0];e.Bp=0x700000;e.Attack=e.Defense=8;e.Style=0;
            f.State.Hand=Enumerable.Range(0,5).Select(_=>new PcCard(1,1,0)).ToList();Step(f,x=>x.CommitRound(x.PlanningPlayers.Select((p,i)=>new PcOrder(p,i,Skill:0,Target:x.BattleOrderTargets(p,i,0).Single())).ToArray()));Drain(f);rounds++;
            if(f.State.Party[0].Hp!=0)continue;
            Check(f.State.Phase==PcPhase.Defeat&&f.State.Party[1].Hp>0&&f.State.Story!.CopyFrieza!.Phase==PcCopyFriezaPhase.Battle&&!f.QuestFlag(25),"Original map17 Gohan defeat overrides living Vegeta;no fake reveal orrevival");defeated=true;
            Check(f.State.Story.CopyFrieza.RevealHandCount is null&&f.State.Story.CopyFrieza.RevealCadence==0,"A first/fifth-round main-fighter defeat does not retain timed reveal metadata");
            File.WriteAllText(PcCapturePaths.State(content,output,$"copy-frieza-controlled-defeat-{defeatRound}"),f.Save());
        }
        Check(defeated,"Class9 defeat component reaches its actual native outcome");
        }
        return [$"Independent copy-Frieza:{ai} pure-source AI cases,{moves} ordinary flight/walking controls,{rounds} actual normal/controlled rounds,{guards} malformed guards and{futures} canonical saved futures pass. Map17 contact starts encounter88;normal first/fifth-round KO awards650XP once;five-round scripted exit retains a living foe with no XP andflags25/152.","Saved native Ginyu-field ancestor,encounter suppression,controlled stats andseed-selected lethal/defeat cases are component evidence,not earned uninterrupted acceptance. Both outcomes stop at explicit saved reveal requests. Illusion artwork/timing,dialogue,six remaining Dragon Balls,native2D cleanup,cave exit/summoning andlater full campaign remain unfinished. No package/player files/window/audio or runtime ROM/emulator fallback."];
    }
}
