using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeCore.Random;
internal static class PcFinalFriezaChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var data=content.Data;var ai=0;var forms=0;var tails=0;var futures=0;var guards=0;var moves=0;var pages=0;var rounds=0;var wins=0;var defeats=0;var items=0;
        string Json(object x)=>JsonSerializer.Serialize(x);
        void Check(bool x,string why){if(!x)throw new InvalidOperationException(why);}
        void Step(PcSession g,Action<PcSession> action){var save=g.Save();var copy=PcSession.Restore(content,save);Check(copy.Save()==save,"Final Frieza canonical save");action(g);action(copy);Check(g.Save()==copy.Save(),"Final Frieza exact saved future");_=PcSession.Restore(content,g.Save());futures++;}
        void Reject(PcSession g,Action<PcSave> edit,string label="unspecified final state")
        {
            var state=JsonSerializer.Deserialize<PcSave>(g.Save())!;
            edit(state);
            try { PcSession.Restore(content,Json(state)); }
            catch(InvalidDataException) { guards++;return; }
            throw new InvalidOperationException("Malformed final Frieza save accepted: "+label);
        }
        BattleRecord Fighter(int id,int roster,byte flags=192,byte favorite=4)=>new(){CardId=(byte)id,OriginalRosterIndex=(byte)roster,SlotFlags=flags,FavoriteCardStyle=favorite,CurrentHp=600,MaxHp=600,MaxKi=150};
        BattleRecord[][] parties=[[],[Fighter(57,0)],[Fighter(77,1,194)],[Fighter(59,0,192,6)],[Fighter(59,0,128,6),Fighter(66,1)],[Fighter(59,0,192,6),Fighter(77,1,194)],[Fighter(77,1,194),Fighter(59,0,192,6)],[Fighter(59,2,192,6)]];
        foreach(var party in parties)foreach(byte card in new byte[]{1,4,8})foreach(byte mode in new byte[]{0,5})foreach(var ki in new[]{0,10,20,500})foreach(byte cursor in new byte[]{0,2,5})foreach(var seed in new[]{0,1,5,7,0x1234,0xA807,65535})foreach(byte initialOnce in new byte[]{0,2,128})
        {
            var actor=data.CreateActor(56);actor.CardAttack=card;actor.Mode=mode;actor.CurrentKi=ki;actor.ActionCursor=cursor;var once=initialOnce;var random=new OriginalRandomState((ushort)seed,0x4567);
            var actual=PcFinalEnemyActions.Resolve(data,actor,party,random,ref once);
            var expected=PcReferenceCombat.EnemyAction(rom,56,card,mode,actor.CurrentHp,ki,cursor,(byte)seed,maxHp:actor.MaxHp,players:party,onceFlags:initialOnce,randomSeed:seed);
            Check((actual.ActionId,actual.Metadata,actual.Scale,actor.ActionCursor,actor.Control,once,random.Attack)==(expected.Action,expected.Metadata,expected.Scale,expected.Cursor,expected.Control,expected.OnceFlags,expected.RandomState),$"Final AI party{Array.IndexOf(parties,party)}/card{card}/mode{mode}/Ki{ki}/cursor{cursor}/seed{seed}/once{initialOnce}: {actual},once{once},rng{random.Attack} vs{expected}");ai++;
        }
        foreach(var id in new[]{16,17,77,66})foreach(var hit in new[]{0,1,2})foreach(var rank in new[]{0,1,2,3})
        {var target=new BattleRecord{CardId=(byte)id,QueuedCardId=(byte)id,SlotFlags=194,BaseBattlePower=100000};var actual=PcGiantForms.CutTail(target,hit);Check(actual==PcReferenceCombat.KienzanCutsTail(rom,id,hit,rank,0x51),"Double Kienzan shares original tail-cut script");tails++;}
        foreach(byte level in new byte[]{1,46,47,48})foreach(byte flags in new byte[]{128,192,198,224})foreach(var initial in new[]{1,2,3})foreach(var count in new[]{1,2})foreach(var readyOther in new[]{false,true})foreach(var encounter in new[]{85,86,110})
        {
            var party=new[]{Fighter(57,0,flags),Fighter(65,3,readyOther?(byte)192:(byte)128)};party[0].Level=level;party[0].CurrentHp=5;party[0].CurrentKi=1;
            var expected=PcReferenceCombat.FinalGokuReturn(rom,party,initial,encounter,count);var slot=PcFinalGokuForm.Apply(data,party,initial,encounter,count);
            Check(slot==expected.Slot,"Source Super Saiyan roster/level/party-loss gate");
            if(slot>=0){var p=party[slot];Check((p.CardId,p.Level,p.CurrentHp,p.CurrentKi,p.MaxHp,p.MaxKi,p.BaseBattlePower,p.PriorityValue,p.DefenseScale,p.FavoriteCardStyle,p.SlotFlags)==(expected.Identity,expected.Level,expected.Hp,expected.Ki,expected.MaxHp,expected.MaxKi,expected.Power,expected.Rage,expected.Defense,expected.Favorite,expected.Flags),"Source Super Saiyan absolute stats and flags");}forms++;
        }
        var g=PcSession.Restore(content,File.ReadAllText(PcCapturePaths.State(content,output,"third-arrival-field")));
        var waiting=Json(g.State.StoredParty.Where(p=>p.Curve!=0));var gokuBefore=Json(g.State.Party.Single());var inventory=Json(g.State.Inventory);var gravity=Json(g.State.StoredGravityWins!);var zeni=g.State.Zeni;
        Step(g,s=>s.ToggleFlight());Check(g.State.Flying,"Goku final approach takes off");
        void Travel(int x,int y)
        {
            var map=data.Map(24);var start=(g.State.X,g.State.Y);var goal=(x,y);var open=new PriorityQueue<(int X,int Y),int>();var costs=new Dictionary<(int,int),int>{{start,0}};var previous=new Dictionary<(int,int),((int X,int Y) Parent,int Dx,int Dy)>();open.Enqueue(start,0);
            bool Probe(int px,int py)=>map.TerrainAt(px,py) is not(2 or 0x10);
            bool Legal((int X,int Y) at,int dx,int dy)
            {for(var i=1;i<=4;i++){var nx=at.X+dx*i;var ny=at.Y+dy*i;if(nx<16||ny<16||nx>map.Width-16||ny>map.Height-16)return false;if(dx!=0?!Probe(nx+dx*8,ny):!Probe(nx+4,ny+dy*4)||!Probe(nx-4,ny+dy*4))return false;}return true;}
            while(open.TryDequeue(out var at,out _))
            {if(at==goal)break;foreach(var (dx,dy) in new[]{(0,-1),(-1,0),(1,0),(0,1)}){var next=(at.X+dx*4,at.Y+dy*4);var cost=costs[at]+1;if(!Legal(at,dx,dy)||costs.TryGetValue(next,out var old)&&old<=cost)continue;costs[next]=cost;previous[next]=(at,dx,dy);open.Enqueue(next,cost+(Math.Abs(next.Item1-x)+Math.Abs(next.Item2-y))/4);}}
            Check(costs.ContainsKey(goal),"Legal terrain-aware flight to final Frieza");var controls=new List<(int Dx,int Dy)>();for(var at=goal;at!=start;){var edge=previous[at];controls.Add((edge.Dx,edge.Dy));at=edge.Parent;}controls.Reverse();
            foreach(var (dx,dy) in controls){Step(g,s=>s.Move(dx,dy,true));Check(g.State.Story is null&&g.State.Battle is null,"Source quest8 suppresses encounters without test counter edits");moves++;}Check((g.State.X,g.State.Y)==goal,"Final approach uses actual movement");
        }
        Travel(2176,2720);Step(g,s=>s.ToggleFlight());Check(!g.State.Flying,"Goku lands on legal final ground");
        for(var i=0;g.State.Story is null;i++){Check(i<20,"Walking contacts final Frieza");Step(g,s=>s.Move(0,-1));moves++;}
        Check(g.State.Story?.FinalFrieza is{Phase:PcFinalFriezaPhase.IntroDelay,Remaining:16}&&g.State.Battle is null&&g.State.Party.Count==1,"Contact starts noncombat group6B introduction");
        File.WriteAllText(PcCapturePaths.State(content,output,"final-introduction"),g.Save());
        for(var i=0;i<PcFinalFriezaIntro.FrameCount+16;i++)Step(g,s=>s.TickStory());Check(g.State.Dialogue?.Script==282,"Final camera and16 native wait ticks precede final dialogue");
        while(g.State.Dialogue is not null){Step(g,s=>s.AdvanceDialogue());pages++;Check(pages<=8,"Final dialogue bounded");}
        Check(pages==5&&g.State.Battle is{Encounter:86,Round:3,Enemies.Count:1}&&g.State.Battle.Enemies[0] is{Id:56,Ki:500,Bp:4000000},"Five introduction pages restore fresh56 at source round2");
        var cached=g.State.LateFriezaField!;Check(g.State.Battle!.Enemies[0].Hp==cached.Opponent.Hp&&g.State.Battle.Enemies[0].MaxHp==cached.Opponent.MaxHp,"Final56 retains actual104 HP/maxHP");
        Check(Json(g.State.StoredParty.Where(p=>p.Curve!=0))==waiting&&Json(g.State.StoredParty.Single(p=>p.Curve==0))==gokuBefore,"Final callback stores grown Goku and preserves waiting records");
        Check(g.State.Party.Select(p=>p.RosterIdentity??p.Curve!.Value).SequenceEqual(new[]{0}.Concat(cached.ReadyOrder)),"Original cached ready order restores after Goku");
        foreach(var p in g.State.Party.Skip(1)){var old=g.State.StoredParty.Single(q=>q.Curve==p.Curve);Check((p.Hp,p.Ki,p.Experience,p.Bp)==(old.Hp,old.Ki,old.Experience,old.Bp),"Waiting fighters return injured with spent Ki");}
        Check(Json(g.State.Inventory)==inventory&&g.State.Zeni==zeni&&Json(g.State.StoredGravityWins!)==gravity,"Introduction spends no item/Zeni/training and awards no fake XP");
        Reject(g,s=>s.Story!.FinalFrieza!.OriginX++);Reject(g,s=>s.Story!.FinalFrieza!.Rewarded=true);Reject(g,s=>s.Story!.FinalFrieza!.Remaining=1);Reject(g,s=>s.Story!.Chase=new());Reject(g,s=>s.Battle!.Enemies[0].Id=104);Reject(g,s=>s.Battle!.Round=2);Reject(g,s=>s.Story!.FinalFrieza!.InitialPartyCount=0);Reject(g,s=>s.Story!.FinalFrieza!.Transformed=true);
        var entry=g.Save();File.WriteAllText(PcCapturePaths.State(content,output,"final-battle"),entry);
        void Round(PcSession play,bool smart=false)
        {
            var selected=play.PlanningPlayers.OrderByDescending(i=>play.State.Party[i].Bp).Take(5).ToArray();var cards=Enumerable.Range(0,5).OrderByDescending(i=>play.State.Hand[i].Attack).ToList();var orders=new List<PcOrder>();
            foreach(var p in selected){var c=smart&&play.State.Party[p].Curve==0?cards.FirstOrDefault(i=>play.State.Hand[i].Style==5,cards[0]):cards[0];var skill=smart?play.AvailableSkills(p,c).Where(v=>v>=0).OrderByDescending(v=>data.ResolveAction(play.State.Party[p].Id,v,play.State.Hand[c].Attack).Scale).First():0;orders.Add(new(p,c,skill,play.BattleOrderTargets(p,c,skill).First()));cards.Remove(c);}Step(play,s=>s.CommitRound(orders));rounds++;
            while(play.State.Battle is{} b&&b.EventCursor<b.Events.Count)Step(play,s=>s.AdvanceEvent());
        }
        for(var variant=0;variant<7;variant++)
        {
            var play=PcSession.Restore(content,entry);
            if(variant is 1 or 2){play.State.Battle!.Enemies[0].Hp=1;play.State.Battle.Enemies[0].Bp=1;}
            if(variant==2)play.State.Inventory.RemoveRange(0,play.State.Inventory.Count);
            if(variant==3){var p=play.State.Party.Single(p=>p.Curve==0);p.Hp=0;p.BodyFlags=128;}
            if(variant==6){play.State.Inventory.Clear();play.State.Inventory.Add(new(6,0));for(var i=0;i<5;i++)play.State.Inventory.Add(new(8,0));}
            if(variant==4){foreach(var p in play.State.Party.Where(p=>p.Curve is 0 or 1)){p.Hp=0;p.BodyFlags=128;}}
            var roundsBefore=rounds;
            while(play.State.Phase==PcPhase.Battle)
            {
                Check(rounds-roundsBefore<80,"Final fight reaches actual outcome");
                if(variant is 5 or 6)
                {
                    for(var uses=0;uses<24;uses++)
                    {
                        var target=play.PlanningPlayers.FirstOrDefault(i=>play.State.Party[i].Curve==0,-1);if(target<0)break;var p=play.State.Party[target];
                        var slot=Enumerable.Range(0,play.State.Inventory.Count).FirstOrDefault(i=>play.BattleItemTargets(i).Contains(target)&&((play.State.Inventory[i].Id is 0 or 1 or 2 or 8)&&p.Hp<p.MaxHp*3/4||(play.State.Inventory[i].Id is 3 or 4)&&p.Ki<p.MaxKi/4||(play.State.Inventory[i].Id is 5 or 6)&&p.Id==59),-1);
                        if(slot<0)break;Step(play,s=>s.UseBattleItem(slot,target));items++;
                    }
                }
                Round(play,variant is 5 or 6);
            }
            if(play.State.Phase==PcPhase.Defeat){defeats++;Check(variant is not(1 or 2 or 6),"Declared final victory component can win");}
            else
            {
                Check(play.State.Phase==PcPhase.Victory,"Actual final win");var before=play.State.Party.ToDictionary(p=>p.Curve!.Value,p=>(p.Experience,Eligible:p.Hp>0&&!p.Unavailable&&p.BattlePresent&&p.Id!=74));
                if(variant==2)play.State.AttackRandom=(ushort)(play.State.AttackRandom&0xFFF0);
                Step(play,s=>PcBattleDropChecks.FinishVictory(s));
                if(variant==2)Check(play.State.Story!.FinalFrieza!.Phase!=PcFinalFriezaPhase.DropReceipt&&play.State.Inventory.Count==0&&!play.State.Story.FinalFrieza.DropAdded,"Final empty drop row rejects latch0 without invented Senzu");
                while(play.State.Dialogue is not null){Step(play,s=>s.AdvanceDialogue());pages++;}
                Check(play.State.Story?.FinalFrieza is{Phase:PcFinalFriezaPhase.EndingRequest,Rewarded:true,Opponent.Hp:0},"Victory retains actual defeated56 and requests ending11");
                foreach(var p in play.State.Party)Check(p.Experience==Math.Min(0xFFFFFF,before[p.Curve!.Value].Experience+(before[p.Curve.Value].Eligible?50000:0)),"50000 finalXP once only for source-ready survivors");
                var terminal=play.Save();try{PcBattleDropChecks.FinishVictory(play);throw new Exception("Duplicate final reward accepted");}catch(InvalidOperationException){}Check(play.Save()==terminal,"Repeated final reward rejected without mutation");wins++;
                File.WriteAllText(PcCapturePaths.State(content,output,$"final-{variant}-before-rejection"),terminal);
                Reject(play,s=>s.Story!.FinalFrieza!.Rewarded=false,"earned final reward flag removed");
                // Source defeat also owns a cleared physical-presence bit.
                // A positive HP byte alone does not revive that retained KO.
                var sourceKo=JsonSerializer.Deserialize<PcSave>(terminal)!;
                Check(!sourceKo.Story!.FinalFrieza!.Opponent!.BattlePresent,
                    "The real final victory retained its cleared source presence marker");
                sourceKo.Story.FinalFrieza.Opponent.Hp=1;
                var retainedKo=PcSession.Restore(content,Json(sourceKo));
                Check(retainedKo.State.Story!.FinalFrieza!.Opponent is{Hp:1,BattlePresent:false}&&
                    PcSession.Restore(content,retainedKo.Save()).Save()==retainedKo.Save(),
                    "Positive-HP retained KO remains source-defeated and canonical");
                Reject(play,s=>
                {
                    var opponent=s.Story!.FinalFrieza!.Opponent!;
                    opponent.Hp=1;
                    opponent.BodyFlags=(byte)((opponent.BodyFlags??0)|0x40);
                },"positive HP and restored physical presence make the final opponent live");
            }
            File.WriteAllText(PcCapturePaths.State(content,output,$"final-{variant}-outcome"),play.Save());
        }
        var transformed=PcSession.Restore(content,entry);var casualty=transformed.State.Party.First(p=>p.Curve is not(0 or 1));casualty.Hp=0;casualty.BodyFlags=128;transformed.State.Story!.FinalFrieza!.KnockoutMask=PcFinalGokuForm.KnockoutBit((byte)casualty.Id);var transformedGoku=transformed.State.Party.Single(p=>p.Curve==0);var previousXp=transformedGoku.Experience;
        Round(transformed);Check(transformed.State.Story!.FinalFrieza!.Transformed&&transformed.State.Party.Single(p=>p.Curve==0) is{Id:59,Level:48,MaxHp:800,MaxKi:189,Bp:4999999},"Actual lost party member transforms ready level47 Goku with absolute stats");Check(transformed.State.Party.Single(p=>p.Curve==0).Experience==previousXp&&transformed.State.Party.Single(p=>p.Curve==0).BattlePowerBackup==4999999,"Super Saiyan preserves earnedXP and installs its own power backup");Check(transformed.State.Battle!.Events.Count(e=>e.Kind==PcBattleEventKind.SuperSaiyan)==1,"One native transformation event");File.WriteAllText(PcCapturePaths.State(content,output,"final-super-saiyan"),transformed.Save());Reject(transformed,s=>s.Story!.FinalFrieza!.Transformed=false);
        var skill=PcSession.Restore(content,entry);var giant=skill.State.Party.Single(p=>p.Curve==1);giant.Id=77;giant.BodyFlags=194;giant.Bp*=10;var foe=skill.State.Battle!.Enemies[0];foe.Style=5;foe.Attack=8;foe.Ki=500;
        Round(skill);File.WriteAllText(PcCapturePaths.State(content,output,"final-double-kienzan-observed"),skill.Save());Check(skill.State.Battle!.Events.Any(e=>e.EnemyActor&&e.Action==50),"Actual final enemy selects double Kienzan against ready giant: "+Json(skill.State.Battle.Events));Check(skill.State.Battle.Enemies[0].Ki<500,"Double Kienzan debits Ki");File.WriteAllText(PcCapturePaths.State(content,output,"final-double-kienzan"),skill.Save());
        return [$"Independent final Frieza: {ai} original full-RNG/party/once AI comparisons,{forms} source Super Saiyan gate/stat cases,{tails} shared source tail-cut cases,{moves} actual flight/walking inputs,{pages} dialogue confirmations,{rounds} normal/component rounds,{items} actual inherited item uses,{wins} victories,{defeats} defeats,{guards} malformed saves and{futures} exact saved futures pass.","Noncombat introduction,injured waiting roster,grown Goku,retained HP,fresh56,original round and50000XP/receipt ownership are connected.1HP/BP,supplied Guru/Chichi cards,giant,KO,latch components are not earned whole-campaign evidence. Spirit Bomb,full Super Saiyan movie/auxiliary timing,ending11/optional battle,presentation/audio/global timing andall53 acceptance remain unfinished. Native game/checks execute no source CPU or emulator core."];
    }
}
