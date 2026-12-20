using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Damage;
internal static class PcGinyuFieldChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var data=content.Data;var source=new OriginalEffectData(rom);var futures=0;var guards=0;var vectors=0;var control=0;var rounds=0;
        void Check(bool yes,string why){if(!yes)throw new InvalidOperationException(why);}
        string Record(object o)=>JsonSerializer.Serialize(o);
        void Step(PcSession g,Action<PcSession> act){var saved=g.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Ginyu field canonical save");act(g);act(copy);Check(copy.Save()==g.Save(),"Ginyu field exact saved future");_=PcSession.Restore(content,g.Save());futures++;}
        void Reject(PcSession g,Action<PcSave> edit){var s=JsonSerializer.Deserialize<PcSave>(g.Save())!;edit(s);try{PcSession.Restore(content,Record(s));}catch(InvalidDataException){guards++;return;}throw new InvalidOperationException("Malformed Ginyu field save accepted");}
        void Drain(PcSession g){while(g.State.Battle!.EventCursor<g.State.Battle.Events.Count)Step(g,x=>x.AdvanceEvent());}
        var script=Convert.FromHexString("0563011610101B5F10201B610564011610101B6010100C130C0E0C0A2D0565010B10FED8120ED91B5C0C21291013E30107056D01162B0013E3010713590D011B120D1F0D1B0C140C150C160C17114D042AD901101001");
        Check(source.ReadWord(0x06D109+47*2)==0xD8D7,"Original script2F root");for(var i=0;i<script.Length;i++)Check(source.ReadByte(0x06D8D7+i)==script[i],"Complete retained source field script before encounter77");
        Check(data.Encounters.Single(e=>e.Id==77).Slots.SequenceEqual(new int?[]{null,40,37,null,null})&&data.Actor(37).Experience+data.Actor(40).Experience==7100,"Actual Guldo/Recoome sparse formation and7100XP");
        foreach(var id in new[]{37,40})foreach(var attack in Enumerable.Range(1,8))foreach(var ki in new[]{0,1,2,3,4,7,8,9,10,11,12,200,270})foreach(var cursor in Enumerable.Range(0,6))foreach(var mode in new byte[]{0,5})foreach(var latch in new byte[]{0,1})
        {
            var actor=data.CreateActor(id);actor.CardAttack=(byte)attack;actor.Mode=mode;actor.CurrentKi=ki;actor.ActionCursor=(byte)cursor;
            var expected=PcReferenceCombat.EnemyAction(rom,id,(byte)attack,mode,actor.CurrentHp,ki,(byte)cursor,latch);var actual=PcEnemyActions.Resolve(data,actor,latch);
            Check((actual.ActionId,actual.Metadata,actual.Scale,actor.ActionCursor,actor.Control)==(expected.Action,expected.Metadata,expected.Scale,expected.Cursor,expected.Control),$"Ginyu source AI:{id}/attack{attack}/ki{ki}/cursor{cursor}/mode{mode}/latch{latch}:actual{Record(new{actual,actor.ActionCursor,actor.Control})},expected{Record(expected)}");vectors++;
        }
        foreach(var action in new[]{33,34})foreach(var bp in new[]{100,15500,100000})foreach(var latch in Enumerable.Range(0,16))foreach(var history in new[]{(0,0),(0x81,4),(0xFF,4),(0x85,1)})
        {
            var actor=data.CreateActor(37);actor.Mode=5;actor.CardAttack=8;actor.CardDefense=8;actor.ActionId=(byte)action;var entry=data.ResolveAction(37,action==33?2:3,8);actor.ActionMetadata=entry.Metadata;actor.ActionScale=entry.Scale;actor.Control=0;
            var target=data.CreateActor(9,1,30);target.BaseBattlePower=bp;target.CurrentHp=target.MaxHp=60000;target.CardAttack=1;target.CardDefense=8;target.Control=128;target.StatusCounter=(byte)history.Item1;target.OriginalStatusGate=(byte)history.Item2;
            var expected=PcGinyuFieldReference.Control(rom,actor,target,action,(byte)latch);
            var calc=PcReferenceCombat.Calculate(rom,actor,target,77,0,(byte)latch,0,1,true);var prepared=PcGinyuControlSkills.Prepare(action,BattleResultState.FromDamage(calc.Damage,calc.Hits,calc.Rank));var flags=ActionPropertyFlagConsumer.Apply(data.Actions.Single(a=>a.Id==action).Flags,prepared.HitCount,prepared.Rank);var result=new BattleResultState(flags.HitCount,flags.Rank,prepared.Damage24);
            PcGinyuControlSkills.Apply(action,(byte)latch,target,new[]{target,actor});if(action==33)PostDamageController.Apply(target,result,BattleSide.Player,scenarioId:77);
            Check((result.HitCount,result.Rank,result.Damage24,target.CurrentHp,target.StatusCounter,target.OriginalStatusGate)==(expected.Hits,expected.Rank,expected.Damage,expected.Hp,expected.Status,expected.Gate),$"Guldo control skill source result/status:{action}/bp{bp}/latch{latch}/history{history}:actual{Record(new{result,target.CurrentHp,target.StatusCounter,target.OriginalStatusGate})},expected{Record(expected)}");
            Check(action==34?target.Control==128&&actor.Control==0:target.Control==240&&actor.Control==112,"Headbutt terminates both teams' remaining orders;Time Freeze leaves other orders intact");control++;
        }
        var origin=File.ReadAllText(PcCapturePaths.State(content,output,"ginyu-script2f-request"));var g=PcSession.Restore(content,origin);
        var goku=Record(g.State.StoredParty.Single(p=>p.Curve==0));var wins=Record(g.State.StoredGravityWins!);var resources=Record(new{g.State.Inventory,g.State.Zeni,g.State.Hand,g.State.AttackRandom,g.State.DefenseRandom});
        Step(g,x=>x.TickStory());Check(g.State.Story?.GinyuField?.Phase==PcGinyuFieldPhase.FadeIn&&g.State.X==896&&g.State.Y==2048,"Actual source scene00 reconstruction uses spawn896/2048 and typed PC field owner");
        Reject(g,s=>s.X++);Reject(g,s=>s.Story!.GinyuField!.Timer=33);Reject(g,s=>s.Story!.GinyuField!.FreezeClock=1);Reject(g,s=>s.StoryFlags.Add("quest:19"));
        var pages=new List<int>();var ticks=0;var seen=new HashSet<PcGinyuFieldPhase>();
        while(g.State.Phase==PcPhase.Field)
        {
            Check(++ticks<200,"Ginyu field sequence reaches battle");var phase=g.State.Story!.GinyuField!.Phase;
            if(seen.Add(phase))File.WriteAllBytes(Path.Combine(PcCapturePaths.Root(content,output),$"ginyu-field-{phase}.rgba"),PcFieldRenderer.Render(g));
            if(g.State.Dialogue is{} d){pages.Add(d.Script);Step(g,x=>x.AdvanceDialogue());}else Step(g,x=>x.TickStory());
        }
        Check(pages.Count(p=>p==355)==6&&pages.Count(p=>p==356)==4&&pages.Count(p=>p==357)==2,"All twelve actual Ginyu field dialogue pages precede the battle");
        Check(g.State.Party.Select(p=>p.Curve).SequenceEqual(new int?[]{1,7})&&g.State.Battle is{Encounter:77,Round:1}&&g.State.Battle.Enemies.Select(e=>(e.Id,e.Hp,e.Ki,e.FormationSlot)).SequenceEqual(new[]{(40,364,200,1),(37,296,270,2)}),"Original active Gohan/Vegeta and enemy HP/Ki/physical slots retained");
        Check(goku==Record(g.State.StoredParty.Single(p=>p.Curve==0))&&wins==Record(g.State.StoredGravityWins!),"Actual stored trained Goku/gravity counters remain intact");
        File.WriteAllText(PcCapturePaths.State(content,output,"ginyu-pair-battle"),g.Save());Reject(g,s=>s.Battle!.Enemies[0].FormationSlot=0);Reject(g,s=>s.Story!.GinyuField!.Phase=PcGinyuFieldPhase.SkillsDialogue);Reject(g,s=>s.StoryFlags.Add("quest:31"));
        var actualMoves=new HashSet<int>();var actualControlSkips=0;
        foreach(var id in new[]{37,40})foreach(var move in id==37?new[]{2,33,34,35}:new[]{2,3,38,39})foreach(var seed in new ushort[]{1,32})
        {
            var fight=PcSession.Restore(content,g.Save());var enemyIndex=id==40?0:1;var e=fight.State.Battle!.Enemies[enemyIndex];fight.State.Battle.Enemies[1-enemyIndex].Hp=0;
            fight.State.Party[1].Hp=0;var p=fight.State.Party[0];p.Hp=p.MaxHp=60000;p.Bp=100;p.Ki=p.MaxKi=100;
            fight.State.Hand[0]=new(1,8,0);e.Hp=e.MaxHp=60000;e.Bp=100000;e.Attack=(byte)(move==3?8:5);e.Defense=8;e.Style=5;fight.State.AttackRandom=seed;
            e.ActionCursor=(byte)Enumerable.Range(0,6).First(c=>{var r=e.ToRecord(data);r.ActionCursor=(byte)c;return PcEnemyActions.Resolve(data,r,(byte)seed).ActionId==move;});
            var actor=e.ToRecord(data);var target=p.ToRecord(data);target.CardAttack=1;target.CardDefense=8;target.Mode=0;target.Control=128;
            var action=PcEnemyActions.Resolve(data,actor,(byte)seed);var random=new DbzLotss.RemakeCore.Random.OriginalRandomState(seed,fight.State.DefenseRandom);
            Check(OriginalTurnPriority.Select([target],[actor],random).Actor is{Side:BattleSide.Opponent},"Actual Ginyu action wins source card priority");
            var attributes=Enumerable.Range(0,128).Select(i=>DbzLotss.RemakeCore.Battle.Power.CardBattlePower.GetOriginalCardAttribute((byte)i)).ToArray();OriginalAutomaticTarget.Select(data.Combat.TargetPolicies[id],BattleSide.Opponent,actor,[target],data.Combat.TargetWeights,attributes,random);var latch=random.AdvanceAttack();
            int amount;bool miss;
            if(move is 33 or 34){var expected=PcGinyuFieldReference.Control(rom,actor,target,move,latch);amount=target.CurrentHp-expected.Hp;miss=expected.Hits==0;}
            else{var modifier=AttackScaleSetup.Evaluate(move,false,0,latch,0).Modifier;var calc=PcReferenceCombat.Calculate(rom,actor,target,77,0,latch,modifier,1,true);var flags=ActionPropertyFlagConsumer.Apply(data.Actions.Single(a=>a.Id==move).Flags,calc.Hits,calc.Rank);amount=flags.HitCount==0||flags.Rank<2?0:Math.Min(target.CurrentHp,calc.Damage);miss=flags.HitCount==0;}
            Step(fight,x=>x.CommitRound([new(0,0,0,enemyIndex)]));var first=fight.State.Battle.Events[0];Check(first.EnemyActor&&first.Actor==enemyIndex&&first.Action==move&&first.Damage==amount&&first.Missed==miss,$"Actual Ginyu skill first event matches source:{id}/{move}/seed{seed}:actual{Record(first)},expected{amount}/{miss}");
            Check(fight.State.Battle.Enemies[enemyIndex].Ki==e.Ki-fight.State.Battle.Events.Where(ev=>ev.EnemyActor&&ev.Actor==enemyIndex&&ev.Kind is PcBattleEventKind.Damage or PcBattleEventKind.TimeFreeze).Sum(ev=>data.Actions.Single(a=>a.Id==ev.Action).KiCost),"Actual Ginyu actions spend their Ki exactly once");
            actualControlSkips+=fight.State.Battle.Events.Count(ev=>ev.Kind==PcBattleEventKind.StatusSkipped);actualMoves.Add(move);Drain(fight);rounds++;
        }
        Check(actualMoves.SetEquals(new[]{2,3,33,34,35,38,39})&&actualControlSkips>0,"All seven Ginyu Ki actions and actual Time Freeze skipped turns execute independently");
        // Real first round from the saved connected party,without stat/card edits.
        var real=PcSession.Restore(content,g.Save());var orders=real.PlanningPlayers.Take(5).Select((p,i)=>new PcOrder(p,i,0,1)).ToArray();Step(real,x=>x.CommitRound(orders));Drain(real);rounds++;
        File.WriteAllText(PcCapturePaths.State(content,output,"ginyu-pair-first-round"),real.Save());
        // Controlled component continuations prove individual KO,win/loss,
        // status/save/reward behavior;they are not an earned campaign victory.
        var win=PcSession.Restore(content,g.Save());foreach(var p in win.State.Party){p.Hp=p.MaxHp=60000;p.Bp=0x700000;}win.State.Hand=Enumerable.Range(0,5).Select(_=>new PcCard(8,8,0)).ToList();var xp=win.State.Party.Select(p=>p.Experience).ToArray();
        var battleRounds=0;while(win.State.Phase==PcPhase.Battle){Check(++battleRounds<20,"Controlled Ginyu pair victory terminates");var target=win.State.Battle!.Enemies[1].Hp>0?1:0;Step(win,x=>x.CommitRound(x.PlanningPlayers.Take(5).Select((p,i)=>new PcOrder(p,i,0,target)).ToArray()));Drain(win);rounds++;}
        Check(win.State.Phase==PcPhase.Victory&&win.State.Party.Select(p=>p.Experience).SequenceEqual(xp),"Defeating the pair queues rewards without premature XP");
        Step(win,x=>PcBattleDropChecks.FinishVictory(x));Check(win.State.Story?.GinyuField?.Phase==PcGinyuFieldPhase.ReturnRequest&&win.State.Party.Select(p=>p.Experience).SequenceEqual(xp.Select(v=>v+7100)),"Both original enemy identities award7100XP once");
        Step(win,x=>x.TickStory());Check(win.State.Story is null&&win.State.Phase==PcPhase.Field&&win.State.X==896&&win.State.Y==2048,"Script2F ends at ordinary field after native KO/temporary-state cleanup");
        Check(goku==Record(win.State.StoredParty.Single(p=>p.Curve==0))&&wins==Record(win.State.StoredGravityWins!),"Victory preserves trained Goku and gravity history");
        File.WriteAllText(PcCapturePaths.State(content,output,"ginyu-pair-controlled-victory"),win.Save());
        foreach(var dead in new[]{0,1})
        {
            var defeat=PcSession.Restore(content,g.Save());defeat.State.Party[dead].Hp=0;
            var expected=PcZarbonReference.Defeat(rom,data,defeat.State);Check(expected==(dead==0),"Map16 source05:A202 requires Gohan when Goku is absent");
            Step(defeat,x=>x.CommitRound(x.PlanningPlayers.Take(5).Select((p,i)=>new PcOrder(p,i,0,0)).ToArray()));Drain(defeat);Check(dead!=0||defeat.State.Phase==PcPhase.Defeat,"Gohan KO ends the fight despite living Vegeta");
        }
        // Preserve the genuine earlier-Goku branch,never silently run the late fight.
        var early=PcSession.Restore(content,origin);early.State.StoredParty.Single(p=>p.Curve==0).Level=33;early.State.StoryFlags.Remove("quest:18");early.State.StoryFlags.Add("quest:16");early=PcSession.Restore(content,early.Save());
        for(var i=0;early.State.Story?.GinyuField?.Phase!=PcGinyuFieldPhase.EarlyGokuRequest;i++){Check(i<200,"Early Goku field request terminates");if(early.State.Dialogue is not null)Step(early,x=>x.AdvanceDialogue());else Step(early,x=>x.TickStory());}
        Check(early.State.Battle is null&&early.StoryNeedsTicks&&early.State.WorldPlayerGroup==0&&early.QuestFlag(33),"Earlier Goku arrival remains an explicit unfinished cinematic request");File.WriteAllText(PcCapturePaths.State(content,output,"ginyu-early-goku-request"),early.Save());
        return [$"Independent script2F:{pages.Count} original dialogue pages,field reconstruction/freeze/removal/flags and actual encounter77 are connected. {vectors} source AI vectors,{control} Guldo control-skill source comparisons,{rounds} normal/component rounds,{guards} malformed-owner guards and{futures} canonical saved futures pass. Controlled victory awards7100XP once and returns to field;actual trained Goku/gravity history remains stored.","Only the first round uses the unmodified connected party;controlled stat/KO/level variants are component evidence,not earned full campaign acceptance. Earlier-Goku cinematic10 branch,following script30/Ginyu story,full choreography/audio/global cadence and complete PC game remain unfinished. Player runtime executes no ROM/raw scripts/CPU/SPC/APU/reference assembly."];
    }
}
