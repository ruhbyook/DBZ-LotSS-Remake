using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeCore.Random;
internal static class PcGinyuDuoChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var data=content.Data;var source=new OriginalEffectData(rom);var futures=0;var guards=0;var vectors=0;var rounds=0;
        void Check(bool value,string why){if(!value)throw new InvalidOperationException(why);}
        string Record(object o)=>JsonSerializer.Serialize(o);
        void Step(PcSession g,Action<PcSession> action){var saved=g.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Jeice/Burter canonical save");action(g);action(copy);Check(g.Save()==copy.Save(),"Jeice/Burter exact saved future");_=PcSession.Restore(content,g.Save());futures++;}
        void Reject(PcSession g,Action<PcSave> edit){var s=JsonSerializer.Deserialize<PcSave>(g.Save())!;edit(s);try{PcSession.Restore(content,Record(s));}catch(InvalidDataException){guards++;return;}throw new InvalidOperationException("Malformed Ginyu duo save accepted");}
        void Drain(PcSession g){while(g.State.Battle!.EventCursor<g.State.Battle.Events.Count)Step(g,x=>x.AdvanceEvent());}
        var script=Convert.FromHexString("0B1152D91264D91B5C1B5D0C21291013E30107056D01162B0013E3010713590D011B120C1F0C1B114E0477D91B5501");
        Check(source.ReadWord(0x06D109+48*2)==0xD94B,"Original script30 root");for(var i=0;i<script.Length;i++)Check(source.ReadByte(0x06D94B+i)==script[i],"Entire actual source script30");
        Check(source.ReadWord(0x038A11+43*2)==0x8AE3&&source.ReadWord(0x038A11+46*2)==0x8AE3,"Jeice/Burter source no-proposal resolvers");
        Check(source.ReadByte(0x0587BB)==0xC9&&source.ReadByte(0x0587BC)==78&&source.ReadByte(0x0587C3)==1&&source.ReadByte(0x058CD3)==0xA9&&source.ReadByte(0x058CD4)==24,"Original encounter4E/count1 survivor departure and result18");
        Check(source.ReadWord(0x03B6A8+85*2)==0xCE25&&source.ReadWord(0x03CE26)==32&&source.ReadByte(0x03CE48)==0xEF&&source.ReadByte(0x03CE52)==0xDF,"Native55 physical slot scan and actual28/29 flag masks");
        Check(data.Encounters.Single(e=>e.Id==78).Slots.SequenceEqual(new int?[]{null,46,43,null,null}),"Actual encounter78 sparse enemy identities");
        foreach(var id in new[]{43,46})foreach(var attack in Enumerable.Range(1,8))foreach(var ki in new[]{0,1,3,4,5,7,8,9,200,230})foreach(var cursor in Enumerable.Range(0,6))foreach(var mode in new byte[]{0,5})foreach(var latch in new byte[]{0,1})
        {
            var actor=data.CreateActor(id);actor.CardAttack=(byte)attack;actor.CurrentKi=ki;actor.ActionCursor=(byte)cursor;actor.Mode=mode;var expected=PcReferenceCombat.EnemyAction(rom,id,(byte)attack,mode,actor.CurrentHp,ki,(byte)cursor,latch);var actual=PcEnemyActions.Resolve(data,actor,latch);
            Check((actual.ActionId,actual.Metadata,actual.Scale,actor.ActionCursor,actor.Control)==(expected.Action,expected.Metadata,expected.Scale,expected.Cursor,expected.Control),$"Jeice/Burter source AI:{id}/{attack}/{ki}/{cursor}/{mode}/{latch}");vectors++;
        }
        var origin=File.ReadAllText(PcCapturePaths.State(content,output,"ginyu-pair-controlled-victory"));var g=PcSession.Restore(content,origin);
        object Earned(PcSession x)=>new{Party=x.State.Party.Select(p=>new{p.Id,p.Curve,p.Level,p.Experience,p.Hp,p.Ki,p.Bp,p.MaxHp,p.MaxKi,p.Unavailable}),x.State.StoredParty,x.State.StoredGravityWins,x.State.Inventory,x.State.Zeni};
        var preserved=Record(Earned(g));
        var steps=0;while(g.State.Phase==PcPhase.Field){Check(++steps<=24,"Normal walking reaches adjacent Ginyu encounter");if(steps==21)Check(PcGinyuDuoReference.Contact(rom,g.State)==48,"Pure source original NPC contact selects script30 at actual2028 position");Step(g,x=>x.Move(0,-1));}
        Check(steps==21&&g.State.X==896&&g.State.Y==2028&&g.State.Story?.GinyuDuo is{Phase:PcGinyuDuoPhase.Battle}&&g.State.Dialogue is null&&g.State.Battle is{Encounter:78,Round:1},"Twenty ordinary steps plus original adjacent contact enter script30 directly without inserted script31 warning");
        Check(preserved==Record(Earned(g)),"Approach/contact preserves earned party/resources/stored Goku/counters");
        Check(g.State.Battle!.Enemies.Select(e=>(e.Id,e.Hp,e.Ki,e.FormationSlot)).SequenceEqual(new[]{(46,322,230,1),(43,305,200,2)}),"Original Jeice/Burter HP/Ki and physical enemy slots");
        File.WriteAllText(PcCapturePaths.State(content,output,"ginyu-duo-battle"),g.Save());
        Reject(g,s=>s.X++);Reject(g,s=>s.Battle!.Enemies[0].FormationSlot=0);Reject(g,s=>s.StoryFlags.Remove("quest:27"));Reject(g,s=>s.Story!.GinyuDuo!.RetainedEnemyHp=[1,1]);Reject(g,s=>s.WorldPlayerGroup=0);Reject(g,s=>s.Story!.GinyuDuo!.RetainedEnemyHp=null!);
        var pending=PcSession.Restore(content,origin);pending.State.X=896;pending.State.Y=2028;pending.State.Facing=1;pending.State.PendingFieldScript=48;
        var pendingEarned=Record(Earned(pending));var migrated=PcSession.Restore(content,pending.Save());
        Check(migrated.State.Story?.GinyuDuo?.Phase==PcGinyuDuoPhase.Battle&&migrated.State.PendingFieldScript is null&&migrated.State.Battle?.Encounter==78&&pendingEarned==Record(Earned(migrated)),"Same-format older deferred script30 save resumes without replacing party/resources");
        Check(PcSession.Restore(content,migrated.Save()).Save()==migrated.Save(),"Deferred script30 migration initializes enemy/RNG ownership only once");
        var real=PcSession.Restore(content,g.Save());Step(real,x=>x.CommitRound(x.PlanningPlayers.Take(5).Select((p,i)=>new PcOrder(p,i,0,0)).ToArray()));Drain(real);rounds++;File.WriteAllText(PcCapturePaths.State(content,output,"ginyu-duo-first-round"),real.Save());
        var moves=new HashSet<int>();
        foreach(var id in new[]{43,46})foreach(var move in id==43?new[]{2,3,40,41}:new[]{2,3,43,41})foreach(var seed in new ushort[]{1,32})
        {
            var fight=PcSession.Restore(content,g.Save());var enemyIndex=id==46?0:1;var e=fight.State.Battle!.Enemies[enemyIndex];var other=fight.State.Battle.Enemies[1-enemyIndex];other.Attack=1;other.Defense=1;other.Style=0;other.Hp=other.MaxHp=60000;
            fight.State.Party[1].Hp=0;var p=fight.State.Party[0];p.Hp=p.MaxHp=60000;p.Bp=100;fight.State.Hand[0]=new(1,8,0);e.Hp=e.MaxHp=60000;e.Bp=100000;e.Attack=(byte)(move==3?8:5);e.Defense=8;e.Style=5;fight.State.AttackRandom=seed;
            e.ActionCursor=(byte)Enumerable.Range(0,6).First(c=>{var a=e.ToRecord(data);a.ActionCursor=(byte)c;return PcEnemyActions.Resolve(data,a,(byte)seed).ActionId==move;});
            var actor=e.ToRecord(data);var target=p.ToRecord(data);target.CardAttack=1;target.CardDefense=8;target.Mode=0;target.Control=128;var action=PcEnemyActions.Resolve(data,actor,(byte)seed);var random=new OriginalRandomState(seed,fight.State.DefenseRandom);
            var enemyRecords=fight.State.Battle.Enemies.Select(v=>v.ToRecord(data)).ToArray();Check(OriginalTurnPriority.Select([target],enemyRecords,random).Actor is{Side:BattleSide.Opponent} a&&a.Index==enemyIndex,"Actual Ginyu skill wins source card priority");
            var attributes=Enumerable.Range(0,128).Select(i=>DbzLotss.RemakeCore.Battle.Power.CardBattlePower.GetOriginalCardAttribute((byte)i)).ToArray();OriginalAutomaticTarget.Select(data.Combat.TargetPolicies[id],BattleSide.Opponent,actor,[target],data.Combat.TargetWeights,attributes,random);var latch=random.AdvanceAttack();
            var modifier=AttackScaleSetup.Evaluate(move,false,0,latch,0).Modifier;var calc=PcReferenceCombat.Calculate(rom,actor,target,78,0,latch,modifier,1,true);var flags=ActionPropertyFlagConsumer.Apply(data.Actions.Single(a=>a.Id==move).Flags,calc.Hits,calc.Rank);var amount=flags.HitCount==0||flags.Rank<2?0:Math.Min(target.CurrentHp,calc.Damage);
            Step(fight,x=>x.CommitRound([new(0,0,0,enemyIndex)]));var first=fight.State.Battle.Events[0];Check(first.EnemyActor&&first.Actor==enemyIndex&&first.Action==move&&first.Damage==amount&&first.Missed==(flags.HitCount==0),$"Actual Jeice/Burter first attack matches pure source:{id}/{move}/{seed}:actual{Record(first)},expected{Record(calc)}");
            Check(fight.State.Battle.Enemies[enemyIndex].Ki==e.Ki-fight.State.Battle.Events.Where(v=>v.EnemyActor&&v.Actor==enemyIndex&&v.Kind==PcBattleEventKind.Damage).Sum(v=>data.Actions.Single(a=>a.Id==v.Action).KiCost),"Actual Jeice/Burter actions spend Ki once");moves.Add(move);Drain(fight);rounds++;
        }
        Check(moves.SetEquals(new[]{2,3,40,41,43}),"All five Jeice/Burter Ki actions execute independently");
        foreach(var killed in new[]{0,1})
        {
            var win=PcSession.Restore(content,g.Save());foreach(var p in win.State.Party){p.Hp=p.MaxHp=60000;p.Bp=0x700000;}win.State.Hand=Enumerable.Range(0,5).Select(_=>new PcCard(8,8,0)).ToList();foreach(var e in win.State.Battle!.Enemies){e.Attack=1;e.Defense=1;e.Style=0;}
            var xp=win.State.Party.Select(p=>p.Experience).ToArray();var survivor=win.State.Battle.Enemies[1-killed];var hp=survivor.Hp;var ki=survivor.Ki;var stored=Record(new{win.State.StoredParty,win.State.StoredGravityWins,win.State.Inventory,win.State.Zeni});
            Step(win,x=>x.CommitRound([new(0,0,0,killed)]));rounds++;
            Check(win.State.Phase==PcPhase.Victory&&win.State.Battle!.Enemies[killed].Hp==0&&win.State.Battle.Enemies[1-killed].Hp==hp&&win.State.Battle.Enemies[1-killed].Ki==ki&&win.State.Battle.Enemies[1-killed].Unavailable,"Killing either enemy withdraws the survivor without deleting HP/Ki");
            Check(win.State.Battle.Events.Count(v=>v.Kind==PcBattleEventKind.StoryDeparture)==1&&win.State.Battle.EscapedSlots.SetEquals(new[]{1-killed}),"Scripted survivor departure has its own saved event and physical outcome");Reject(win,s=>s.Battle!.EscapedSlots.Clear());Reject(win,s=>s.Battle!.EscapedSlots.Add(9));Reject(win,s=>s.Battle!.Events[^1]=s.Battle.Events[^1] with{Ko=true});
            Drain(win);Step(win,x=>PcBattleDropChecks.FinishVictory(x));Check(win.State.Party.Select(p=>p.Experience).SequenceEqual(xp.Select(v=>v+6000))&&win.State.Story?.GinyuDuo?.Phase==PcGinyuDuoPhase.ReturnRequest,"Only the knocked-out enemy awards source6000XP,once");
            Reject(win,s=>s.Story!.GinyuDuo!.RetainedEnemyHp=[1,1]);Step(win,x=>x.TickStory());
            Check(win.State.Story is null&&win.State.Phase==PcPhase.Field&&win.State.X==896&&win.State.Y==2028&&win.QuestFlag(27)&&win.QuestFlag(31)&&!win.QuestFlag(killed==0?28:29),"Source native55 reveals the actual distant survivor and preserves encounter spawn");
            Check(win.VisibleNpcs.Any(n=>n.Id==(killed==0?83:82))&&!win.VisibleNpcs.Any(n=>n.Id is 79 or 80)&&stored==Record(new{win.State.StoredParty,win.State.StoredGravityWins,win.State.Inventory,win.State.Zeni}),"Correct original distant field NPC,stored trained Goku/counters and resources retained");
            File.WriteAllText(PcCapturePaths.State(content,output,$"ginyu-duo-controlled-{(killed==0?"burter":"jeice")}-survivor"),win.Save());File.WriteAllBytes(Path.Combine(PcCapturePaths.Root(content,output),$"ginyu-duo-return-{killed}.rgba"),PcFieldRenderer.Render(win));
        }
        var loss=PcSession.Restore(content,g.Save());loss.State.Party[0].Hp=0;Check(PcZarbonReference.Defeat(rom,data,loss.State),"Original map16 Gohan defeat predicate");Step(loss,x=>x.CommitRound([new(1,0,0,0)]));Drain(loss);Check(loss.State.Phase==PcPhase.Defeat&&loss.State.Battle!.EscapedSlots.Count==0,"Gohan defeat grants no scripted victory/departure");
        var early=PcSession.Restore(content,origin);early.State.StoredParty.Single(p=>p.Curve==0).Level=35;early.State.StoryFlags.Remove("quest:18");early.State.StoryFlags.Add("quest:17");
        for(var i=0;early.State.Story is null;i++){Check(i<24,"Level35 contact reaches native Goku request");Step(early,x=>x.Move(0,-1));}
        Check(early.State.Story?.GinyuDuo?.Phase==PcGinyuDuoPhase.EarlyGokuRequest&&early.State.Battle is null&&early.State.WorldPlayerGroup==0&&early.QuestFlag(33)&&early.StoryNeedsTicks,"Source level34/35 branch retains actual native5C/5D/quest33 cinematic10 request");
        File.WriteAllText(PcCapturePaths.State(content,output,"ginyu-duo-early-goku-request"),early.Save());
        return [$"Independent Jeice/Burter:ordinary21-step contact connects source script30/encounter78 without extra dialogue. {vectors} source AI vectors,all five Ki actions in16 controlled rounds,both survivor/6000XP/native55 field outcomes,{rounds} normal/component rounds,{guards} malformed-owner guards and{futures} canonical saved futures pass. Actual stored Goku/gravity history stays intact;existing format34 assets suffice.","The preceding post-Recoome save has controlled ancestry;first new round retains its current stats/cards. Altered-stat skill/victory/KO/level fixtures remain component evidence. Early-Goku cinematic10,script31 chase/retry,following script32/Ginyu/body-change story,full choreography/audio/global cadence and complete campaign/PC acceptance remain unfinished. No runtime ROM/raw scripts/CPU/SPC/APU/reference assembly."];
    }
}
