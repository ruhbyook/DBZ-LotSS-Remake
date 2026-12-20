using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Power;
using DbzLotss.RemakeCore.Random;
internal static class PcNamekBoboChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var data=content.Data;var source=new OriginalEffectData(rom);var vectors=0;var futures=0;var attacks=0;
        void Check(bool value,string why){if(!value)throw new InvalidOperationException(why);}
        void Step(PcSession g,Action<PcSession> action)
        {var saved=g.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Bobo canonical save");action(g);action(copy);Check(copy.Save()==g.Save(),"Bobo exact saved future");_=PcSession.Restore(content,g.Save());futures++;}
        void Reject(PcSession g,Action<PcSave> edit)
        {var s=JsonSerializer.Deserialize<PcSave>(g.Save())!;edit(s);try{PcSession.Restore(content,JsonSerializer.Serialize(s));}catch(InvalidDataException){return;}throw new InvalidOperationException("Malformed western guard owner accepted");}
        void Drain(PcSession g){while(g.State.Battle!.EventCursor<g.State.Battle.Events.Count)Step(g,x=>x.AdvanceEvent());}
        var script=Convert.FromHexString("1B12116C03E9D7010C1E248F1C1A8011240F1C01");
        Check(source.ReadWord(0x06D109+40*2)==0xD7E1&&source.ReadWord(0x038A11+29*2)==0x8AE3,"Original guard script and no-proposal resolver");
        for(var i=0;i<script.Length;i++)Check(source.ReadByte(0x06D7E1+i)==script[i],"Complete source western guard script");
        Check(data.Encounters.Single(e=>e.Id==108).Slots.SequenceEqual(new int?[]{29,null,null,null,null})&&data.Actor(29).Experience==280,"Actual Bobo encounter and original280XP");
        foreach(var attack in Enumerable.Range(1,8))foreach(var ki in new[]{0,1,3,4,7,8,9,90})foreach(var cursor in Enumerable.Range(0,6))foreach(var mode in new byte[]{0,5})foreach(var latch in new byte[]{0,1})
        {
            var actor=data.CreateActor(29);actor.CardAttack=(byte)attack;actor.Mode=mode;actor.CurrentKi=ki;actor.ActionCursor=(byte)cursor;
            var actual=PcEnemyActions.Resolve(data,actor,latch);var expected=PcReferenceCombat.EnemyAction(rom,29,(byte)attack,mode,actor.CurrentHp,ki,(byte)cursor,latch);
            Check((actual.ActionId,actual.Metadata,actual.Scale,actor.ActionCursor,actor.Control)==(expected.Action,expected.Metadata,expected.Scale,expected.Cursor,expected.Control),"Bobo action/cursor/side data match actual pure source resolver");vectors++;
        }
        using var parentContent=new PcContent(Path.Combine(output,"pc-namek-fairy-assets28","game.pcdata"),intermediateFormat:28);
        var origin=File.ReadAllText(PcCapturePaths.State(content,output,"western-guard-battle"));var entered=PcSession.Restore(content,origin);
        Check(entered.State.Story?.Bobo?.Phase==PcNamekBoboPhase.Battle&&entered.State.Battle is{Encounter:108,Round:1}&&entered.State.Battle.Enemies[0].Hp==114&&entered.State.Battle.Enemies[0].Ki==90&&!entered.QuestFlag(30),"Actual ordinary walking starts unmodified guard HP/Ki without granting passage");
        Reject(entered,s=>s.Story!.Bobo!.OriginX++);Reject(entered,s=>s.Map=11);Reject(entered,s=>s.StoryFlags.Add("quest:30"));Reject(entered,s=>s.Battle!.Encounter=109);Reject(entered,s=>s.Story!.Bobo!.Timer=1);
        // The protected previous-format boundary is a real pending request
        // from the prior component route,not a replayed or fabricated battle.
        var prior=Path.Combine(output,"independent-test-states","12D6B521A8A271D17823F1CB9C6B2D86E8B809F78CA0DFA19F5B2559BEDCEDBD","3d77a890112d4165bdf77fe7c17ac1e6","nail-request.pcsave.json");
        if(File.Exists(prior))
        {
            var old=JsonSerializer.Deserialize<PcSave>(File.ReadAllText(prior))!;var migrated=PcSession.Restore(content,File.ReadAllText(prior));
            Check(migrated.State.Story?.Bobo?.Phase==PcNamekBoboPhase.Battle&&migrated.State.PendingFieldScript is null&&migrated.State.Battle?.Encounter==108,"Parent28 pending western guard request migrates once");
            Check(old.Party.Select(p=>(p.Hp,p.Ki,p.Bp,p.Experience,p.Level)).SequenceEqual(migrated.State.Party.Select(p=>(p.Hp,p.Ki,p.Bp,p.Experience,p.Level)))&&old.Zeni==migrated.State.Zeni&&JsonSerializer.Serialize(old.Inventory)==JsonSerializer.Serialize(migrated.State.Inventory),"Migration retains earned party/resources");Check(PcSession.Restore(content,migrated.Save()).Save()==migrated.Save(),"Migrated encounter does not initialize twice");
        }
        PcSession Fight(long power=100)
        {
            var g=PcSession.Restore(content,origin);g.State.Story=null;g.State.Battle=null;g.State.Phase=PcPhase.Field;g.State.PendingFieldScript=40;
            var p=PcFighter.Create(data,9,1,28);p.Hp=p.MaxHp=60000;p.Bp=power;p.Ki=p.MaxKi=100;g.State.Party=[p];g.State.StoredParty=[PcFighter.Create(data,57,0,26),PcFighter.Create(data,61,2,37)];
            // Reload this older pending request through normal content ancestry.
            g.State.Content=parentContent.Identity;
            return PcSession.Restore(content,g.Save());
        }
        // Earlier field-copy fixtures deliberately used synthetic level14
        // companions. Preserve those migration bytes,but battle-test the
        // actual Dende1/Emi0 forms rather than inventing nonexistent curves.
        var companions=Fight();companions.State.Party.Add(PcFighter.Create(data,97,11,1));
        companions.State.Party.Add(new(){Id=84,Curve=12,Level=0,Hp=51,MaxHp=51,Ki=6,MaxKi=6,Bp=0});
        Step(companions,x=>x.CommitRound([new(0,0,0,0)]));Drain(companions);
        Check(companions.State.Party[1].Level==1&&companions.State.Party[2].Level==0,"Actual Dende/child forms survive an ordinary guard round without reconstruction");
        var seen=new HashSet<int>();
        foreach(var move in new[]{3,28})foreach(var seed in new ushort[]{1,17,32,64,127,128,253})foreach(var card in new byte[]{1,8})
        {
            var g=Fight();g.State.Party[0].Level=1;g.State.Party[0].Experience=0;g.State.Hand[0]=new(1,8,0);var e=g.State.Battle!.Enemies[0];e.Hp=e.MaxHp=60000;e.Bp=50000;e.Ki=e.MaxKi=90;e.Attack=card;e.Defense=8;e.Style=5;
            e.ActionCursor=(byte)Enumerable.Range(0,6).First(c=>{var a=e.ToRecord(data);a.ActionCursor=(byte)c;return PcEnemyActions.Resolve(data,a,(byte)seed).ActionId==move;});g.State.AttackRandom=seed;
            var actor=e.ToRecord(data);var target=g.State.Party[0].ToRecord(data);target.CardAttack=1;target.CardDefense=8;target.Mode=0;target.Control=0x80;
            var action=PcEnemyActions.Resolve(data,actor,(byte)seed);var random=new OriginalRandomState(seed,g.State.DefenseRandom);
            Check(OriginalTurnPriority.Select([target],[actor],random).Actor is{Side:BattleSide.Opponent,Index:0},$"Bobo first action selected by original priority:move{move}/seed{seed}/card{card}/rage{actor.PriorityValue}/{target.PriorityValue}");
            var attributes=Enumerable.Range(0,128).Select(i=>CardBattlePower.GetOriginalCardAttribute((byte)i)).ToArray();OriginalAutomaticTarget.Select(data.Combat.TargetPolicies[29],BattleSide.Opponent,actor,[target],data.Combat.TargetWeights,attributes,random);
            var latch=random.AdvanceAttack();// 05:B7AC supplies the Energy Wave modifier before damage.
            var modifier=(byte)(move==3?(source.ReadByte(0x0D8200+target.CardId)>=128?1:(latch&15)<3?1:(latch&15)<9?2:(latch&15)<13?3:4):0);
            var expected=PcReferenceCombat.Calculate(rom,actor,target,108,0,latch,modifier,1,true);var amount=expected.Hits==0||expected.Rank<2?0:Math.Min(target.CurrentHp,expected.Damage);
            Step(g,x=>x.CommitRound([new(0,0,0,0)]));var first=g.State.Battle.Events[0];Check(first.EnemyActor&&first.Action==move&&first.Damage==amount&&first.Missed==(expected.Hits==0),$"Actual Bobo Ki attack matches pure source first hit/damage:move{move}/seed{seed}/card{card}/latch{latch},actual={JsonSerializer.Serialize(first)},expected={JsonSerializer.Serialize(expected)},amount{amount}");
            var events=g.State.Battle.Events.Where(v=>v.EnemyActor&&v.Kind==PcBattleEventKind.Damage).ToArray();Check(g.State.Battle!.Enemies[0].Ki==90-events.Sum(v=>data.Actions.Single(a=>a.Id==v.Action).KiCost),"Bobo spends selected Ki once per action");seen.Add(first.Action);attacks++;Drain(g);
        }
        Check(seen.SetEquals(new[]{3,28}),"Real Energy Wave and Bakuhatsuha execute independently");
        var victory=Fight(0x700000);var hero=victory.State.Party[0];victory.State.Hand=Enumerable.Range(0,5).Select(_=>new PcCard(8,8,0)).ToList();var xp=hero.Experience;
        var stored=JsonSerializer.Serialize(victory.State.StoredParty);var itemIds=JsonSerializer.Serialize(victory.State.Inventory.Select(i=>i.Id));var money=victory.State.Zeni;
        var rounds=0;while(victory.State.Phase==PcPhase.Battle){Check(++rounds<10,"Assisted guard fight terminates");var slot=Enumerable.Range(0,5).First(i=>!victory.State.Battle!.UsedCards.Contains(i));Step(victory,x=>x.CommitRound([new(0,slot,0,0)]));Drain(victory);}
        hero=victory.State.Party[0];var expectedLevel=PcReferenceCombat.LevelUp(rom,hero.ToRecord(data),1,xp+280);
        Check(victory.State.Phase==PcPhase.Victory&&!victory.QuestFlag(30)&&hero.Experience==xp,"Passage remains locked until real victory rewards complete");
        Step(victory,x=>PcBattleDropChecks.FinishVictory(x));Check(!victory.QuestFlag(30)&&victory.State.Story?.Bobo is{Phase:PcNamekBoboPhase.Returning,ReturnFrame:0}&&victory.VisibleNpcs.Any(n=>n.Id==76),"Recorded field rebuild precedes flag30 and guard removal");
        Check((hero.Level,hero.Experience,hero.Hp,hero.Ki,hero.MaxHp,hero.MaxKi,hero.Bp)==(expectedLevel.Level,expectedLevel.Experience,expectedLevel.Hp,expectedLevel.Ki,expectedLevel.MaxHp,expectedLevel.MaxKi,expectedLevel.Bp),$"Actual guard280XP and earned level gains match source:actual={JsonSerializer.Serialize(hero)},expected={JsonSerializer.Serialize(expectedLevel)}");
        Check(itemIds==JsonSerializer.Serialize(victory.State.Inventory.Select(i=>i.Id))&&victory.State.Inventory.All(i=>{var a=source.ReadByte(0x01C584+i.Id);return i.Attributes==(a|((a&0xC0)==0x80?1:0));}),"Field reload retains inventory and source field usability");
        Check(stored==JsonSerializer.Serialize(victory.State.StoredParty)&&victory.State.Zeni==money,"Guard reward preserves stored Goku/Piccolo and coins");Reject(victory,s=>s.StoryFlags.Add("quest:30"));Reject(victory,s=>s.Story!.Bobo!.Timer=15);
        File.WriteAllBytes(Path.Combine(output,"bobo11074-fade.rgba"),PcFieldRenderer.Render(victory));
        for(var tick=1;tick<=312;tick++)
        {
            Step(victory,x=>x.TickStory());
            if(tick==216)Check(victory.QuestFlag(30)&&victory.VisibleNpcs.Any(n=>n.Id==76),"Source flag30 commits before the three-frame dissolve holds.");
            if(tick==221)File.WriteAllBytes(Path.Combine(output,"bobo11074-fade.rgba"),PcFieldRenderer.Render(victory));
            if(tick==263)Check(!victory.VisibleNpcs.Any(n=>n.Id==76),"Source first interaction object is gone at the final mask.");
            if(tick<312)Check(victory.StoryNeedsTicks,"Both source auxiliaries retain ownership until release.");
        }
        Check(victory.State.Story is null&&victory.State.Map==15,"Recorded native12/8F/0F return releases ordinary controls.");
        var earned=hero.Experience;for(var i=0;i<12;i++)Step(victory,x=>{x.State.EncounterDelay=59;x.Move(0,-1);});Check(victory.State.Story is null&&victory.State.Y<788&&hero.Experience==earned,"Ordinary walking passes removed guard without repeated fight or XP");
        File.WriteAllText(PcCapturePaths.State(content,output,"bobo-victory"),victory.Save());File.WriteAllBytes(Path.Combine(output,"bobo11074-cleared.rgba"),PcFieldRenderer.Render(victory));
        // Continue the real cleared-field owner through the eastern passage
        // and world flight. The approach coordinate/encounter delay are
        // controlled component inputs,not an earned uninterrupted route.
        var unchanged=JsonSerializer.Serialize(new{victory.State.Party,victory.State.StoredParty,victory.State.Inventory,victory.State.Zeni});
        victory.State.X=1508;victory.State.Y=896;
        for(var i=0;i<10&&victory.State.Map==15;i++)Step(victory,x=>{x.State.EncounterDelay=59;x.Move(1,0);});
        Check(victory.State.Map==19&&victory.State.X==128&&victory.State.Y==32,"Cleared west map crosses original right passage");
        for(var i=0;i<470&&victory.State.Map==19;i++)Step(victory,x=>{x.State.EncounterDelay=59;x.Move(0,1);});
        Check(victory.State.Map==11&&victory.State.X==600&&victory.State.Y==472,"Actual south passage reaches original world return");
        Step(victory,x=>x.ToggleFlight());for(var i=0;i<74;i++)Step(victory,x=>{x.State.EncounterDelay=59;x.Move(1,0,true);});for(var i=0;i<22;i++)Step(victory,x=>{x.State.EncounterDelay=59;x.Move(0,1,true);});Step(victory,x=>x.ToggleFlight());
        Check(victory.State.X==896&&victory.State.Y==560&&!victory.State.Flying,"Ordinary PC flight/landing reaches Guru-house approach");
        for(var i=0;i<24&&victory.State.Story?.Guru is null;i++)Step(victory,x=>{x.State.EncounterDelay=59;x.Move(0,-1);});
        Check(victory.State.Map==11&&victory.State.RoomDoor is null&&victory.State.PendingFieldScript is null&&victory.State.Story?.Guru is{},"Actual world type05 contact starts original Guru script2C owner before generic interior entry");
        Check(unchanged==JsonSerializer.Serialize(new{victory.State.Party,victory.State.StoredParty,victory.State.Inventory,victory.State.Zeni}),"Onward passage/flight/entry cannot heal,relevel or change resources");
        File.WriteAllText(PcCapturePaths.State(content,output,"guru-entry-request"),victory.Save());
        var defeat=Fight(1);defeat.State.Party[0].Hp=1;defeat.State.Party[0].Bp=1;var beforeXp=defeat.State.Party[0].Experience;rounds=0;
        while(defeat.State.Phase==PcPhase.Battle){Check(++rounds<20,"Lethal guard fixture terminates");var slot=Enumerable.Range(0,5).First(i=>!defeat.State.Battle!.UsedCards.Contains(i));Step(defeat,x=>x.CommitRound([new(0,slot,0,0)]));Drain(defeat);}
        Check(defeat.State.Phase==PcPhase.Defeat&&!defeat.QuestFlag(30)&&defeat.State.Party[0].Experience==beforeXp,"Actual defeat grants no passage or XP");
        for(var frame=0;frame<15;frame++)for(var pose=0;pose<2;pose++)Check(content.Pixels($"story/namek/bobo/out/{frame}/{pose}").SequenceEqual(PcNamekFairyReference.Fade(rom,true,frame,pose,26,28)),"Guard fade pixels match actual pure source planar routine");
        return [$"Independent western guard Bobo:{vectors} pure-source AI cases,{attacks} actual Energy Wave/Bakuhatsuha first-hit comparisons,30 original fade poses and{futures} canonical saved futures pass. Ordinary encounter108,280XP/levels,defeat,flag30/object removal,field return,walking and parent28 migration are connected.","Altered-stat component fixtures do not establish an earned uninterrupted campaign. Full guard battle/transition/audio/input/RNG cadence,Nail/Guru and later game remain unfinished."];
    }
}
