using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeCore.Random;
using DbzLotss.RemakeCore.Content.Effects;

internal static class PcNamekGuardChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var data=content.Data;var source=new OriginalEffectData(rom);var futures=0;var movement=0;var pages=0;var rounds=0;var guards=0;var ai=0;var skills=0;var outcomes=0;var defeats=0;
        string Json(object x)=>JsonSerializer.Serialize(x);
        void Check(bool x,string why){if(!x)throw new InvalidOperationException(why);}
        void Step(PcSession g,Action<PcSession> action){var save=g.Save();var copy=PcSession.Restore(content,save);Check(copy.Save()==save,"Guard canonical save");action(g);action(copy);Check(g.Save()==copy.Save(),"Guard exact saved future");_=PcSession.Restore(content,g.Save());futures++;}
        void Reject(PcSession g,Action<PcSave> edit){var s=JsonSerializer.Deserialize<PcSave>(g.Save())!;edit(s);try{PcSession.Restore(content,Json(s));}catch(InvalidDataException){guards++;return;}throw new InvalidOperationException("Malformed guard save accepted");}
        foreach(var id in new[]{38,39,41,44,47,50,51,100})foreach(byte card in new byte[]{1,4,8})foreach(var hp in new[]{1,data.Actor(id).Hp})foreach(var ki in new[]{0,5,100,400})foreach(byte mode in new byte[]{0,5})foreach(byte cursor in new byte[]{0,2,5})foreach(byte latch in new byte[]{0,1})foreach(byte used in new byte[]{0,248})
        {
            var actor=data.CreateActor(id);actor.CurrentHp=hp;actor.CurrentKi=ki;actor.CardAttack=card;actor.Mode=mode;actor.ActionCursor=cursor;var once=used;
            var actual=PcEnemyActions.ResolveWithState(data,actor,latch,ref once,2);var expected=PcReferenceCombat.EnemyAction(rom,id,card,mode,hp,ki,cursor,latch,maxHp:data.Actor(id).Hp,formation:2,onceFlags:used);
            Check((actual.ActionId,actual.Metadata,actual.Scale,actor.ActionCursor,once)==(expected.Action,expected.Metadata,expected.Scale,expected.Cursor,expected.OnceFlags),$"Original guard{id} AI card{card}/hp{hp}/ki{ki}/mode{mode}/cursor{cursor}/latch{latch}/once{used}: {actual.ActionId},{actual.Metadata},{actual.Scale},{actor.ActionCursor},{once} vs {expected}");ai++;
        }
        foreach(var hp in new[]{1,100,65530})foreach(var targetHp in new[]{3,4,1200,65535})foreach(var hit in new[]{0,1})foreach(var rank in new[]{1,2,3})
        {var actor=new BattleRecord{CardId=50,CurrentHp=hp};var target=new BattleRecord{CurrentHp=targetHp};var result=new BattleResultState(hit,rank,0);var amount=PcGuardSkills.DrainHp(actor,target,result);var expected=PcReferenceCombat.GuardResult(rom,47,50,hp,targetHp,1000,hit,rank);Check((actor.CurrentHp,target.CurrentHp,amount)==(expected.ActorHp,expected.TargetHp,expected.Damage),"Original quarter HP drain,weak/miss,uncapped healing and word wrap");skills++;}
        foreach(var identity in new[]{47,51})foreach(var power in new long[]{0,1,7200000,0xFFFFFE})
        {var actor=new BattleRecord{CardId=(byte)identity,BaseBattlePower=power};PcGuardSkills.BoostPower(actor);var expected=PcReferenceCombat.GuardResult(rom,44,identity,100,100,power,1,3);Check(actor.BaseBattlePower==expected.Power,"Original quarter/half BP boost and saturation");var again=PcReferenceCombat.GuardResult(rom,44,identity,100,100,actor.BaseBattlePower,1,3,expected.Flags);Check(again.Power==actor.BaseBattlePower,"Original BP boost mask prevents repeated mutation");skills++;}
        foreach(var seed in Enumerable.Range(0,16))foreach(var slots in new[]{new[]{0,1,2,3,4},new[]{2,4}})
        {var defense=slots.Select((_,i)=>new[]{0,235,236,254,255}[i]).ToArray();var enemies=defense.Select(d=>new BattleRecord{SlotFlags=64,Defense=d,DefenseScale=d}).ToArray();var random=new OriginalRandomState((ushort)seed,0x4321);PcGuardSkills.BoostDefense(enemies,random,slots);var expected=PcReferenceCombat.GuardDefense(rom,defense,slots,seed);Check(enemies.Select(e=>e.Defense).SequenceEqual(expected.Defense)&&random.Attack==expected.Rng&&random.Defense==0x4321,"Original sparse/ready defense recipient,20-point saturation and retained full RNG");skills++;}
        foreach(var gohan in new[]{-1,0,1})foreach(var goku in new[]{-1,0,1})
        {
            var players=new List<BattleRecord>();if(gohan>=0)players.Add(new(){CardId=66,SlotFlags=(byte)(gohan==0?128:192),CurrentHp=gohan});if(goku>=0)players.Add(new(){CardId=0,SlotFlags=(byte)(goku==0?128:192),CurrentHp=goku});players.Add(new(){CardId=19,SlotFlags=192,CurrentHp=50});
            var m=new EffectVmMemory(new byte[0x20000]);m.WriteByte(0x1A0,24);for(var i=0;i<players.Count;i++){m.WriteByte(0xB00+i*32,players[i].SlotFlags);m.WriteByte(0xB01+i*32,players[i].CardId);}var expected=new OriginalBattleRoster(source,m).CheckPlayerDefeat();Check(PcNamekGuardRules.Defeated(players)==!expected.Zero&&expected.Handler==0x05A197,"Map24 original Gohan/Goku fallback defeat rule");skills++;
        }
        var setFlag=Convert.FromHexString("221BAC0322ACAE03BD700105119D70014CD7AC");for(var i=0;i<setFlag.Length;i++)Check(source.ReadByte(0x03AEC6+i)==setFlag[i],"Opcode0C ORs the source quest bit");
        for(var wave=0;wave<3;wave++)for(var latch=0;latch<16;latch++)
        {var at=0x1D934E+PcNamekGuardRules.Encounter(wave)*4;var value=latch;var expected=-1;for(var i=0;i<4;i+=2){var threshold=source.ReadByte(at+i);if(threshold>value){value=15;expected=source.ReadByte(at+i+1);}else value-=threshold;}Check(PcNamekGuardRules.Drop(wave,latch)==expected,"Original guard drop table across all latches");skills++;}
        var initial=PcSession.Restore(content,File.ReadAllText(PcCapturePaths.State(content,output,"namek-fusion-0-field")));
        Check(initial.QuestFlag(16)&&initial.QuestFlag(17),"Older removed-NPC saves repair only source hide flags");
        Step(initial,g=>g.ToggleFlight());Check(initial.State.Flying,"Guard approach takes off");
        void Travel(int x,int y)
        {
            var map=data.Map(24);var start=(initial.State.X,initial.State.Y);var goal=(x-((x-start.X)%4+4)%4,y-((y-start.Y)%4+4)%4);
            var open=new PriorityQueue<(int X,int Y),int>();var costs=new Dictionary<(int,int),int>{{start,0}};var previous=new Dictionary<(int,int),((int X,int Y) Parent,int Dx,int Dy)>();open.Enqueue(start,0);
            bool Probe(int px,int py)=>map.TerrainAt(px,py) is not(2 or 0x10);
            bool Legal((int X,int Y) at,int dx,int dy)
            {
                for(var i=1;i<=4;i++){var nx=at.X+dx*i;var ny=at.Y+dy*i;if(nx<16||ny<16||nx>map.Width-16||ny>map.Height-16)return false;if(dx!=0?!Probe(nx+dx*8,ny):!Probe(nx+4,ny+dy*4)||!Probe(nx-4,ny+dy*4))return false;}return true;
            }
            while(open.TryDequeue(out var at,out _))
            {
                if(at==goal)break;
                foreach(var (dx,dy) in new[]{(0,-1),(-1,0),(1,0),(0,1)})
                {var next=(at.X+dx*4,at.Y+dy*4);var cost=costs[at]+1;if(!Legal(at,dx,dy)||costs.TryGetValue(next,out var old)&&old<=cost)continue;costs[next]=cost;previous[next]=(at,dx,dy);open.Enqueue(next,cost+(Math.Abs(next.Item1-x)+Math.Abs(next.Item2-y))/4);}
            }
            Check(costs.ContainsKey(goal),"Legal terrain-aware flight route to the guards");var controls=new List<(int Dx,int Dy)>();for(var at=goal;at!=start;){var edge=previous[at];controls.Add((edge.Dx,edge.Dy));at=edge.Parent;}controls.Reverse();
            foreach(var (dx,dy) in controls){initial.State.EncounterDelay=59;Step(initial,g=>g.Move(dx,dy,true));Check(initial.State.Story is null&&initial.State.Battle is null,"Encounter-suppressed ordinary fusion approach");movement++;}Check((initial.State.X,initial.State.Y)==goal,"Native flight executes the planned route exactly");
        }

        Travel(1632,1424);Step(initial,g=>g.ToggleFlight());Check(!initial.State.Flying,"Guard approach lands on legal ground");
        for(var i=0;initial.State.Story is null;i++){Check(i<12,"Ordinary walking contacts the guard");Step(initial,g=>g.Move(0,-1));}
        Check(initial.State.Story?.Guards is{Wave:0,Phase:PcNamekGuardPhase.Soldiers}&&initial.State.Battle?.Encounter==75&&initial.QuestFlag(0)&&initial.QuestFlag(18),"Source3E guard contact sets initial flags and starts group4B");
        var entry=initial.Save();File.WriteAllText(PcCapturePaths.State(content,output,"guards-entry"),entry);
        var overheal=PcSession.Restore(content,entry);overheal.State.Battle!.Enemies.Single(p=>p.Id==50).Hp=65000;Step(overheal,g=>g.AdvanceEvent());
        Reject(overheal,s=>s.Party[0].Hp=s.Party[0].MaxHp+1);Reject(overheal,s=>s.Battle!.EnemyOnceFlags=1);
        // Native extra attacks can produce a real ally KO before cleanup.
        // Zero-XP assertions track that actor in storage aswell asactive order.
        string RunnerResources(PcSession game,int[] roster)=>Json(new{PartyXp=roster.Select(c=>(game.State.Party.FirstOrDefault(p=>p.Curve==c)??game.State.StoredParty.Single(p=>p.Curve==c)).Experience),game.State.Inventory});
        for(var variant=0;variant<5;variant++)
        {
            var g=PcSession.Restore(content,entry);
            if(variant==1)
            {var other=JsonSerializer.Deserialize<PcSave>(File.ReadAllText(PcCapturePaths.State(content,output,"namek-fusion-1-field")))!;other.X=g.State.X;other.Y=g.State.Y;other.Facing=g.State.Facing;other.PendingFieldScript=62;g=PcSession.Restore(content,Json(other));}
            if(variant==2)while(g.State.Inventory.Count<24)g.State.Inventory.Add(new(1,200));
            if(variant==3)g.State.Party.Single(p=>p.Curve==1).Hp=0;
            var initialStored=Json(g.State.StoredParty.Where(p=>g.State.Party.All(a=>a.Curve!=p.Curve)));var originalActive=g.State.Party.Select(p=>p.Curve).ToHashSet();var gravity=Json(g.State.StoredGravityWins!);var zeni=g.State.Zeni;var shown=new HashSet<PcNamekGuardPhase>();var completed=0;string? runnerResources=null;int[]? runnerRoster=null;
            for(var ticks=0;g.State.Story?.Guards is{} n;ticks++)
            {
                Check(ticks<2800,$"Guard variant{variant} progresses at {n.Phase}/wave{n.Wave}");
                if(shown.Add(n.Phase)){Reject(g,s=>s.Story!.Guards!.Timer=999);Reject(g,s=>s.Story!.Guards!.OriginX++);}
                if(g.State.Phase==PcPhase.Defeat){defeats++;Check(variant==3||g.State.Party.Single(p=>p.Curve==1).Hp==0,"Actual guard defeat is retained");break;}
                if(g.State.Phase==PcPhase.Victory)
                {
                    var wave=n.Wave;if(g.State.Party.Select(p=>p.Curve).Distinct().Count()!=g.State.Party.Count){File.WriteAllText(PcCapturePaths.State(content,output,"guard-duplicate-physical-roster"),g.Save());throw new InvalidOperationException($"Guard physical roster variant{variant},wave{wave}: "+Json(g.State.Party.Select(p=>new{p.Id,p.Curve,p.RosterIdentity,p.Hp,p.Experience})));}var before=g.State.Party.ToDictionary(p=>p.Curve!.Value,p=>(p.Experience,Eligible:p.Hp>0&&!p.Unavailable));var bag=g.State.Inventory.Count;
                    var reward=n.Phase==PcNamekGuardPhase.Runner?0:g.State.Battle!.Enemies.Where(e=>!e.Unavailable).Sum(e=>data.Actor(g.State.EnemyCardIdentities[e.FormationSlot]).Experience);
                    if(variant==2)g.State.AttackRandom=(ushort)(g.State.AttackRandom&0xFFF0);
                    Step(g,s=>PcBattleDropChecks.FinishVictory(s));try{PcBattleDropChecks.FinishVictory(g);throw new InvalidOperationException("Duplicate guard reward accepted");}catch(InvalidOperationException ex)when(ex.Message!="Duplicate guard reward accepted"){}
                    while(g.State.Story?.Guards?.Phase==PcNamekGuardPhase.DropReceipt){Step(g,s=>s.AdvanceDialogue());pages++;}
                    foreach(var p in g.State.Party)Check(p.Experience==Math.Min(0xFFFFFF,before[p.Curve!.Value].Experience+(before[p.Curve.Value].Eligible?reward:0)),"Guard XP applies only once to eligible actual survivors");
                    if(variant==2)Check(g.State.Inventory.Count==bag,"Full guard bag skips drops without replacement");
                    if(wave<3)completed++;continue;
                }
                if(g.State.Phase==PcPhase.Battle)
                {
                    if(n.Phase==PcNamekGuardPhase.Runner&&runnerResources is null){runnerRoster=g.State.Party.Select(p=>p.Curve!.Value).ToArray();runnerResources=RunnerResources(g,runnerRoster);if(variant==4)g.State.Battle!.Enemies[0].Hp=1;File.WriteAllText(PcCapturePaths.State(content,output,$"guards-{variant}-runner"),g.Save());}
                    var selected=g.PlanningPlayers.OrderByDescending(i=>g.State.Party[i].Bp).Take(5).ToArray();var cards=Enumerable.Range(0,5).OrderByDescending(i=>g.State.Hand[i].Attack).ToList();var gohan=Array.FindIndex(selected,i=>g.State.Party[i].Curve==1);var safe=gohan<0?-1:cards.OrderByDescending(i=>g.State.Hand[i].Defense).First();if(safe>=0)cards.Remove(safe);var cursor=0;
                    var targets=g.State.Battle!.Enemies.Select((e,i)=>(e,i)).Where(x=>x.e.Hp>0&&!x.e.Unavailable&&x.e.BattlePresent).OrderByDescending(x=>x.e.Hp).Select(x=>x.i).ToArray();
                    var orders=selected.Select((p,i)=>new PcOrder(p,i==gohan?safe:cards[cursor++],0,targets[i%targets.Length])).ToArray();
                    orders=orders.Select(o=>{var legal=g.BattleOrderTargets(o.Player,o.Card,o.Skill);return o with{Target=legal.Contains(o.Target)?o.Target:legal.First()};}).ToArray();Step(g,s=>s.CommitRound(orders));rounds++;while(g.State.Battle is{} pending&&pending.EventCursor<pending.Events.Count)Step(g,s=>s.AdvanceEvent());continue;
                }
                if(g.NamekStoryConfirmation){Step(g,s=>s.ContinueNamekStoryPage());pages++;}else if(g.State.Dialogue is not null){Step(g,s=>s.AdvanceDialogue());pages++;}else Step(g,s=>s.TickStory());
            }
            Check(Json(g.State.StoredParty.Where(p=>!originalActive.Contains(p.Curve)))==initialStored&&Json(g.State.StoredGravityWins!)==gravity&&g.State.Zeni==zeni,"Guard sequence preserves unrelated stored Goku/Nail/gravity and Zeni");
            if(g.State.Phase!=PcPhase.Defeat)
            {
                Check(completed==3&&g.State.Story is null&&g.State.Map==24&&g.State.NamekField?.GuardsComplete==true&&Enumerable.Range(18,4).All(g.QuestFlag)&&g.VisibleNpcs.All(p=>p.Id is <97 or >100),"All three source guard groups and actual runner result return ordinary field control");
                Check(runnerResources==RunnerResources(g,runnerRoster!),"Runner escape/zero-XP victory grants no false XP,levels or drops");
                File.WriteAllBytes(Path.Combine(PcCapturePaths.Root(content,output),$"guards-{variant}-field.rgba"),PcFieldRenderer.Render(g));outcomes++;
                if(variant==0&&data.Rooms.FirstOrDefault(r=>r.ExteriorMap==24) is{} room)
                {var reload=PcSession.Restore(content,g.Save());Step(reload,s=>s.EnterRoom(room.Door));Step(reload,s=>s.ExitRoom());Check(reload.State.Map==24&&!reload.VisibleNpcs.Any(p=>p.Id is >=95 and <=100),"Source hide flags survive real room enter/exit even after physical NPC cache reload");}

            }
            File.WriteAllText(PcCapturePaths.State(content,output,$"guards-{variant}-outcome"),g.Save());
        }
        return [$"Independent Namek guards: {outcomes} field returns,{defeats} retained defeats,{ai} pure original AI cases,{skills} skill/drop/defeat cases,{rounds} actual normal/component rounds,{movement} ordinary encounter-suppressed flight controls,{pages} dialogue confirmations,{guards} malformed guards and{futures} exact saved futures pass.","Older native fusion hide flags migrate from removed NPCs without replaying growth/gifts. Altered KO/full-bag/drop-latch/runner-HP and relocated Dende components are not earned campaign acceptance. Cinematic1A/full timing/audio/input/RNG,the following pursuit/3D/3F,later forms/finale andall53 requirements remain unfinished;runtime and checks execute no ROM/core."];
    }
}
