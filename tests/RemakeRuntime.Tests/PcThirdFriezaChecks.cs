using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Damage;

internal static class PcThirdFriezaChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var data=content.Data;var futures=0;var guards=0;var rounds=0;var pages=0;var ai=0;var skills=0;var returns=0;var defeats=0;var growth=0;var drops=0;
        string Json(object x)=>JsonSerializer.Serialize(x);
        PcFighter Clone(PcFighter p)=>JsonSerializer.Deserialize<PcFighter>(Json(p))!;
        void Check(bool x,string why){if(!x)throw new InvalidOperationException(why);}
        void Step(PcSession g,Action<PcSession> action){var save=g.Save();var copy=PcSession.Restore(content,save);Check(copy.Save()==save,"Third Frieza canonical save");action(g);action(copy);Check(g.Save()==copy.Save(),"Third Frieza exact saved future");_=PcSession.Restore(content,g.Save());futures++;}
        void Reject(PcSession g,Action<PcSave> edit){var s=JsonSerializer.Deserialize<PcSave>(g.Save())!;edit(s);try{PcSession.Restore(content,Json(s));}catch(InvalidDataException){guards++;return;}throw new InvalidOperationException("Malformed third Frieza save accepted");}
        foreach(var id in new[]{55,104})foreach(byte card in new byte[]{1,4,8})foreach(var hp in new[]{1,data.Actor(id).Hp})foreach(var ki in new[]{0,1,10,500})foreach(byte mode in new byte[]{0,5})foreach(byte cursor in new byte[]{0,2,5})foreach(byte latch in new byte[]{0,1,2,3})
        {
            var a=data.CreateActor(id);a.CardAttack=card;a.CurrentHp=hp;a.CurrentKi=ki;a.Mode=mode;a.ActionCursor=cursor;var actual=PcEnemyActions.Resolve(data,a,latch);var expected=PcReferenceCombat.EnemyAction(rom,id,card,mode,hp,ki,cursor,latch,maxHp:data.Actor(id).Hp);
            Check((actual.ActionId,actual.Metadata,actual.Scale,a.ActionCursor)==(expected.Action,expected.Metadata,expected.Scale,expected.Cursor),$"Original third Frieza AI{id}/{card}/{hp}/{ki}/{mode}/{cursor}/{latch}: {actual} vs{expected}");ai++;
        }
        foreach(byte counter in new byte[]{0,129,254})foreach(byte gate in new byte[]{0,4,8})foreach(var hit in new[]{0,1,2})foreach(var rank in new[]{0,1,2,3})foreach(byte latch in new byte[]{0,1,2,3})
        {
            var target=new BattleRecord{CurrentHp=500,StatusCounter=counter,OriginalStatusGate=gate};var result=PcPsychoBeam.Apply(target,new(hit,rank,999),latch);var expected=PcReferenceCombat.PsychoBeam(rom,hit,rank,latch,counter,gate);
            Check((target.StatusCounter,target.OriginalStatusGate,result.Rank,target.CurrentHp)==(expected.Counter,expected.Gate,expected.Rank,expected.Hp),$"Original Psycho Beam counter{counter}/gate{gate}/hit{hit}/rank{rank}/latch{latch}: {target.StatusCounter},{target.OriginalStatusGate},{result.Rank},{target.CurrentHp} vs{expected}");skills++;
        }
        var saved=File.ReadAllText(PcCapturePaths.State(content,output,"chase-following85-request"));
        var initial=PcSession.Restore(content,saved);if(initial.State.PendingFieldScript==63)Step(initial,g=>g.ContinuePendingStory());while(initial.State.Story?.ThirdFrieza?.Island?.Frame is not null)Step(initial,g=>g.TickStory());Check(initial.State.Story?.ThirdFrieza is{Phase:PcThirdFriezaPhase.Introduction,SuspendedBattle.Enemies.Count:1}&&initial.State.Dialogue?.Script==280,"Old native pending3F resumes new owner without replaying279/flight");
        var entry=initial.Save();string? arrived=null;Reject(initial,s=>s.Story!.ThirdFrieza!.ReadyOrder=null!);
        void Round(PcSession g,bool all)
        {
            // Survive the three arrival rounds with Piccolo and a defensive card,
            // rather than sending injured Gohan alone into every hit/counter.
            var selected=all?g.PlanningPlayers.OrderByDescending(i=>g.State.Party[i].Bp).Take(5).ToArray():g.PlanningPlayers.Where(i=>g.State.Party[i].Curve==2).Take(1).ToArray();
            if(selected.Length==0)selected=g.PlanningPlayers.Take(1).ToArray();
            var cards=Enumerable.Range(0,5).OrderByDescending(i=>g.State.Hand[i].Attack).ToList();var gohan=all?Array.FindIndex(selected,i=>g.State.Party[i].Curve==1):0;var safe=gohan<0?-1:cards.OrderByDescending(i=>g.State.Hand[i].Defense).First();if(safe>=0)cards.Remove(safe);var cursor=0;
            var orders=selected.Select((p,i)=>new PcOrder(p,i==gohan?safe:cards[cursor++],0,0)).ToArray();
            orders=orders.Select(o=>{var legal=g.BattleOrderTargets(o.Player,o.Card,o.Skill);return o with{Target=legal.Contains(o.Target)?o.Target:legal.First()};}).ToArray();Step(g,s=>s.CommitRound(orders));rounds++;
            var waiting=g.State.Story?.ThirdFrieza?.Phase==PcThirdFriezaPhase.SurrogateBattle&&g.State.Battle?.Round==5?g.State.Party.ToDictionary(p=>p.Curve!.Value,p=>(p.Hp,p.Ki,p.Experience)):null;
            var enemyHp=waiting is null?0:g.State.Battle!.Enemies[0].Hp;var enemyKi=waiting is null?0:g.State.Battle!.Enemies[0].Ki;
            while(g.State.Battle is{} pending&&pending.EventCursor<pending.Events.Count)Step(g,s=>s.AdvanceEvent());
            if(waiting is not null)
            {
                Check(g.State.Story?.ThirdFrieza is{Phase:PcThirdFriezaPhase.ArrivalCaption or PcThirdFriezaPhase.ArrivalPlayback},"Actual third surrogate round triggers arrival after event drain");
                foreach(var (curve,stats) in waiting){var kept=g.State.StoredParty.Single(p=>p.Curve==curve);Check((kept.Hp,kept.Ki,kept.Experience)==stats,"Actual injured waiting party stores without healing or extra XP");}
                Check(g.State.Story!.ThirdFrieza!.SurrogateOpponent is{} keptEnemy&&keptEnemy.Hp==enemyHp&&keptEnemy.Ki==enemyKi,"Arrival retains actual enemy HP/Ki rather than restarting fight");
            }
        }
        for(var variant=0;variant<7;variant++)
        {
            var g=PcSession.Restore(content,entry);
            if(variant==1)
            {var d=Clone(g.State.StoredParty.Single(p=>p.Curve==11));d.Hp=1;d.BodyFlags=192;d.Unavailable=false;g.State.Party.Add(d);while(g.State.Inventory.Count<24)g.State.Inventory.Add(new(1,200));}
            var storedGoku=g.State.StoredParty.Single(p=>p.Curve==0);
            if(variant==5){storedGoku.Level=data.Combat.LevelCaps[0];storedGoku.Hp=5;storedGoku.Ki=1;}
            if(variant==6){storedGoku.Hp=0;storedGoku.BodyFlags=128;}
            var gokuBefore=Clone(storedGoku);var activeCurves=g.State.Party.Select(p=>p.Curve).ToHashSet();var storedOther=Json(g.State.StoredParty.Where(p=>p.Curve!=0&&!activeCurves.Contains(p.Curve)));var gravity=Json(g.State.StoredGravityWins!);var zeni=g.State.Zeni;
            var intro=new HashSet<PcThirdFriezaPhase>();string? thirdBattleXp=null;string? surrogateXp=null;var setSurrogate=false;var receipt=false;var paid=false;var normalLost=false;
            for(var steps=0;g.State.Story?.ThirdFrieza is{} n;steps++)
            {
                Check(steps<1800,"Third Frieza sequence advances");
                if(g.State.Story?.ThirdFrieza?.Island?.Frame is not null){Step(g,s=>s.TickStory());continue;}
                if(g.TransformationActive){if(g.DendeDeathActive)Check(PcTransformationRenderer.Render(g).Length==256*239*4,"Dende event retains the complete original 239-row picture");Step(g,s=>{if(s.DendeDeathNeedsConfirmation)s.ConfirmDendeDeath();s.TickStory();});continue;}
                if(intro.Add(n.Phase)){Reject(g,s=>s.Story!.ThirdFrieza!.OriginX++);Reject(g,s=>s.Story!.ThirdFrieza!.Rewarded=!s.Story.ThirdFrieza.Rewarded);}
                if(g.State.Phase==PcPhase.Defeat){defeats++;normalLost=true;break;}
                if(n.Phase==PcThirdFriezaPhase.EarlySurrogateVictory){Check(variant==4&&n.SurrogateOpponent?.Hp==0&&!g.QuestFlag(8),"Actual early surrogateKO retains distinct native boundary without invented Goku arrival");break;}
                if(g.State.Phase==PcPhase.Victory)
                {
                    var before=g.State.Party.ToDictionary(p=>p.Curve!.Value,p=>(p.Experience,Eligible:p.Hp>0&&!p.Unavailable));
                    if(n.Phase==PcThirdFriezaPhase.ThirdBattle)
                    {
                        Check(!paid,"Third-form XP only once");if(variant is 1 or 2)g.State.AttackRandom=(ushort)(g.State.AttackRandom&0xFFF0);
                        var count=g.State.Inventory.Count;Step(g,s=>PcBattleDropChecks.FinishVictory(s));paid=true;
                        if(variant==2){Check(n.Phase!=PcThirdFriezaPhase.DropReceipt&&g.State.Inventory.Count==count&&!n.DropAdded,"Strict zero-row comparison rejects latch0;no invented Senzu");receipt=true;drops++;}
                        if(variant==1)Check(g.State.Inventory.Count==24&&!n.DropAdded,"Full bag skips source drop without replacement");
                        while(g.State.Story?.ThirdFrieza?.Phase==PcThirdFriezaPhase.DropReceipt){Step(g,s=>s.AdvanceDialogue());pages++;}
                        foreach(var p in g.State.Party)Check(p.Experience==Math.Min(0xFFFFFF,before[p.Curve!.Value].Experience+(before[p.Curve.Value].Eligible?20000:0)),"20000 original XP goes once to actual eligible survivors");
                        Check(g.State.Dialogue?.Script==(n.NativeTransformDialogue?65536+257:variant==1?281:280),"Occupied Dende selects original281; absent Dende selects280");
                    }
                    else{Step(g,s=>PcBattleDropChecks.FinishVictory(s));Check(surrogateXp==Json(g.State.Party.Select(p=>p.Experience)),"Zero-XP surrogate victory does not scan levels");}
                    continue;
                }
                if(g.State.Phase==PcPhase.Battle)
                {
                    if(n.Phase==PcThirdFriezaPhase.ThirdBattle)
                    {
                        thirdBattleXp??=Json(g.State.Party.Select(p=>p.Experience));
                        if(variant>0&&g.State.Battle!.Round==1)g.State.Battle!.Enemies[0].Hp=51;
                        if(variant==3)g.State.Party.Single(p=>p.Curve==1).Hp=0;
                        Round(g,true);
                    }
                    else
                    {
                        if(!setSurrogate){Check(g.State.Battle is{Encounter:110,Round:2}&&g.State.Battle!.Enemies[0] is{Id:104,Hp:2000,Ki:500},"Fresh104/2000HP replaces withdrawn55 without inheriting50HP");if(variant==1)Check(!g.State.Party.Any(p=>(p.RosterIdentity??p.Curve)==11)&&g.State.StoredParty.Single(p=>(p.RosterIdentity??p.Curve)==11) is{Hp:0,BodyFlags:128},"Freeza's scripted Dende death stores the KO record and removes him from the active party");
                        surrogateXp=Json(g.State.Party.Select(p=>p.Experience));if(variant==4)g.State.Battle!.Enemies[0].Hp=1;setSurrogate=true;File.WriteAllText(PcCapturePaths.State(content,output,$"third-{variant}-surrogate"),g.Save());}
                        Round(g,variant==4);
                    }
                    continue;
                }
                if(n.Phase is PcThirdFriezaPhase.ArrivalCaption or PcThirdFriezaPhase.ArrivalPlayback)
                {
                    Check((g.State.Dialogue?.Script==135||g.NativeGokuReturnActive)&&n.SurrogateRound==4&&g.QuestFlag(8)&&g.State.Party.Count==1,"Three completed surrogate rounds retain living foe and select actual stored Goku/caption23");
                    var actual=g.State.Party[0];Check(Json(actual)==Json(gokuBefore),"Arrival copies actual stored Goku without premature healing/growth");
                    var expected=PcReferenceCombat.LevelUp(rom,actual.ToRecord(data),0,actual.Experience,grant:(49-actual.Level)&255);var oldFlags=actual.BodyFlags;
                    while(g.State.Dialogue is not null){Step(g,s=>s.AdvanceDialogue());pages++;}
                    while(g.LateGokuMovieActive)Step(g,s=>{if(s.GokuReturnNeedsConfirmation)s.ConfirmGokuReturn();s.TickMotionAudioRelease();s.TickStory();});
                    Check((actual.Level,actual.Hp,actual.Ki,actual.MaxHp,actual.MaxKi,actual.Bp,actual.Experience)==(expected.Level,expected.Hp,expected.Ki,expected.MaxHp,expected.MaxKi,expected.Bp,expected.Experience)&&actual.BodyFlags==oldFlags,"Original Goku grant49-level additive growth/cap/HP/Ki/XP preserves readiness flags");growth++;
                    Check(g.State.Map==24&&g.State.X==1968&&g.State.Y==864&&g.State.Facing==0&&g.State.WorldPlayerGroup==0&&!g.State.Flying&&g.State.LateFriezaField is{Round:4,Opponent.Id:104,Opponent.Hp:>0}&&g.State.Story is null,"Actual solo Goku field return retains waiting roster/foe");
                    Check(Json(g.State.StoredParty.Single(p=>p.Curve==0))==Json(gokuBefore),"Only active Goku gets scripted growth; original stored record unchanged");returns++;break;
                }
                Check(g.State.Dialogue is not null,"Connected third-form field phase owns dialogue");Step(g,s=>s.AdvanceDialogue());pages++;
            }
            Check(Json(g.State.StoredParty.Where(p=>p.Curve!=0&&!activeCurves.Contains(p.Curve)))==storedOther,"Unrelated stored records remain byte-identical through actual party store");
            Check(Json(g.State.StoredGravityWins!)==gravity&&g.State.Zeni==zeni,"Training history and Zeni unchanged");
            if(variant==3)Check(normalLost&&!paid,"Gohan KO retains actual third-form defeat before XP");
            if(variant==2)Check(receipt,"Selected equality/no-drop case was exercised");
            // Combat can legitimately defeat one variant before arrival. Keep
            // that outcome; later checks must use an actual surviving normal Goku.
            if(variant is 1 or 2 && g.State.LateFriezaField is not null)arrived??=g.Save();
            File.WriteAllText(PcCapturePaths.State(content,output,$"third-{variant}-outcome"),g.Save());if(g.State.Story is null)File.WriteAllBytes(Path.Combine(PcCapturePaths.Root(content,output),$"third-{variant}-field.rgba"),PcFieldRenderer.Render(g));
        }
        var surrogate=File.ReadAllText(PcCapturePaths.State(content,output,"third-1-surrogate"));
        foreach(var (latch,action) in new[]{(1,48),(3,49)})
        {
            var skill=PcSession.Restore(content,surrogate);var foe=skill.State.Battle!.Enemies[0];foe.Style=5;foe.Attack=8;foe.Ki=500;skill.State.AttackRandom=(ushort)latch;
            Step(skill,s=>s.CommitRound([new(s.PlanningPlayers.First(i=>s.State.Party[i].Curve==1),0,0,0)]));rounds++;
            Check(skill.State.Battle!.Events.Any(e=>e.EnemyActor&&e.Action==action),"Actual native Ground Slice/Psycho Beam event owns source action");
            Check(skill.State.Battle!.Enemies[0].Ki<500&&skill.State.Battle.Events.Where(e=>e.Action==49).All(e=>e.Damage==0&&e.Kind==PcBattleEventKind.PsychoBeam),"Actual new skill spends Ki;Psycho Beam does no HP damage itself");
            while(skill.State.Battle is{} pending&&pending.EventCursor<pending.Events.Count)Step(skill,s=>s.AdvanceEvent());
            File.WriteAllText(PcCapturePaths.State(content,output,$"third-skill-{action}"),skill.Save());
        }
        Check(arrived is not null,"At least one normal Goku arrival actually completed");
        File.WriteAllText(PcCapturePaths.State(content,output,"third-arrival-field"),arrived!);
        var field=PcSession.Restore(content,arrived!);
        Reject(field,s=>s.LateFriezaField!.Round=3);Reject(field,s=>s.LateFriezaField!.Opponent.Id=56);Reject(field,s=>s.LateFriezaField!.ReadyOrder=[]);Reject(field,s=>s.LateFriezaField!.ReadyOrder=null!);Reject(field,s=>s.StoryFlags.Remove("quest:8"));
        var visible=PcFieldRenderer.Render(field);field.State.WorldPlayerGroup=255;var hidden=PcFieldRenderer.Render(field);field.State.WorldPlayerGroup=0;
        Check(!visible.SequenceEqual(hidden),"Returned Goku draws actual context17 sprite rather than disappearing in default map24 Gohan graphics");
        var cap=PcSession.Restore(content,File.ReadAllText(PcCapturePaths.State(content,output,"third-5-outcome")));Check(cap.State.Party[0] is{Hp:5,Ki:1},"Goku at cap is not silently healed by a no-op grant");
        var ko=PcSession.Restore(content,File.ReadAllText(PcCapturePaths.State(content,output,"third-6-outcome")));Check(ko.State.Party[0].Hp>0&&ko.State.Party[0].BodyFlags==128,"Source grant heals below-cap HP but does not fabricate readiness flags");
        return [$"Independent third Frieza: {returns} solo-Goku field returns,{defeats} retained defeats,{ai} pure original AI cases,{skills} Psycho Beam source cases,{rounds} normal/component rounds,{pages} dialogue confirmations,{growth} pure Goku growth/cap comparisons,{drops} selected equality/no-drop cases,{guards} malformed guards and{futures} exact saved futures pass.","Original injured records,20000XP/50HP withdrawal,fresh104/source rounds and stored-Goku growth are connected;stat/latch/fullbag/Dende/dead/cap/earlyKO components are not earned campaign acceptance. Other loading-clock histories, full audio/input/RNG history, early6E continuation, remaining NPC/ordinary-battle visuals and final encounter/endings remain unfinished. No ROM/core executes in native runtime or these checks."];
    }
}
