using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Power;
using DbzLotss.RemakeCore.Random;

internal static class PcNamekDodoriaChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var data=content.Data;var source=new OriginalEffectData(rom);var vectors=0;var futures=0;var attacks=0;var victories=0;
        void Check(bool yes,string why){if(!yes)throw new InvalidOperationException(why);}
        void Step(PcSession g,Action<PcSession> action,bool raster=false)
        {
            var saved=g.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Dodoria canonical save");
            action(g);action(copy);Check(g.Save()==copy.Save(),"Dodoria saved future");_=PcSession.Restore(content,g.Save());
            if(raster)Check(PcEarlyStoryRenderer.Render(g).AsSpan().SequenceEqual(PcEarlyStoryRenderer.Render(copy)),"Dodoria saved raster");futures++;
        }
        void Reject(PcSession g,Action<PcSave> change)
        {var s=JsonSerializer.Deserialize<PcSave>(g.Save())!;change(s);try{PcSession.Restore(content,JsonSerializer.Serialize(s));}catch(InvalidDataException){return;}throw new InvalidOperationException("Malformed Dodoria owner accepted");}
        void Drain(PcSession g){while(g.State.Battle!.EventCursor<g.State.Battle.Events.Count)Step(g,x=>x.AdvanceEvent());}
        var script=Convert.FromHexString("1B1C1B12031970018003240F1C1A4F160C1813E81515132400901B1A06802D1B4C0B2167D6053001126AD605D200134F16800C1811250476D60113850D03248F1C101005D3001613E30106030E6801E002040103055E011610201A78161B091704131F121513A001141324008701");
        Check(source.ReadWord(0x06D109+26*2)==0xD63C&&source.ReadWord(0x038A11+27*2)==0x8AE3,"Original Dodoria field/AI entries");
        for(var i=0;i<script.Length;i++)Check(source.ReadByte(0x06D63C+i)==script[i],"Complete original Dodoria script");
        Check(source.ReadWord(0x03B6A8+0x4C*2)==0xCC5F&&source.ReadByte(0x03CC60)==5&&source.ReadByte(0x03CC6B)==2,"Native4C looks for identity5 and sets quest33");
        foreach(var attack in Enumerable.Range(1,8))foreach(var ki in new[]{0,1,3,4,5,6,7,120})foreach(var cursor in Enumerable.Range(0,6))foreach(var mode in new byte[]{0,5})foreach(var latch in new byte[]{0,1})
        {
            var actor=data.CreateActor(27);actor.CardAttack=(byte)attack;actor.Mode=mode;actor.CurrentKi=ki;actor.ActionCursor=(byte)cursor;
            var action=PcEnemyActions.Resolve(data,actor,latch);var original=PcReferenceCombat.EnemyAction(rom,27,(byte)attack,mode,actor.CurrentHp,ki,(byte)cursor,latch);
            Check((action.ActionId,action.Metadata,action.Scale,actor.ActionCursor,actor.Control)==(original.Action,original.Metadata,original.Scale,original.Cursor,original.Control),"Pure source Dodoria AI/cursor/side data");vectors++;
        }
        PcSession Field(int identity=1,bool prior=false)
        {
            var g=PcSession.New(content,skipOpening:true);g.State.Map=9;g.State.X=336;g.State.Y=896;g.State.WorldPlayerGroup=1;
            var p=PcFighter.Create(data,9,1,9);p.Hp=p.MaxHp=60000;p.Bp=100;p.RosterIdentity=identity;g.State.Party=[p];g.State.StoredParty=[PcFighter.Create(data,57,0,16)];
            g.State.StoryFlags.UnionWith(["quest:0","quest:3","quest:7","quest:27","quest:29","quest:197"]);if(prior)g.State.StoryFlags.Add("quest:33");return g;
        }
        void Enter(PcSession g,int message,bool capture=false)
        {
            var resources=JsonSerializer.Serialize(new{g.State.Party,g.State.Hand,g.State.Inventory,g.State.AttackRandom,g.State.DefenseRandom,g.State.Zeni});
            Step(g,x=>x.Move(0,0));Check(g.State.Story?.Stage==PcStoryStage.NamekDodoria&&g.QuestFlag(24)&&g.State.PendingFieldScript is null,"Actual ship field gate starts Dodoria once");
            Reject(g,s=>s.Story!.Dodoria!.OriginX++);Reject(g,s=>s.Story!.Dodoria!.Timer=33);Reject(g,s=>s.StoryFlags.Remove("quest:24"));Reject(g,s=>s.Story!.Cui=new());
            for(var i=0;i<33;i++)Step(g,x=>x.TickStory());Check(g.State.Story!.Dodoria!.Phase==PcNamekDodoriaPhase.Beam,"Lead-in reaches fixed beam scene");
            for(var i=0;i<195;i++)
            {
                Check(PcEarlyStoryRenderer.Render(g).AsSpan().SequenceEqual(content.Pixels(data.NamekDodoria.BeamFrames[i])),"Exact ordinary beam frame order");
                if(capture&&i is 0 or 194)File.WriteAllBytes(Path.Combine(output,$"pc-dodoria10843-beam{i}.rgba"),PcEarlyStoryRenderer.Render(g));
                Step(g,x=>x.TickStory(),i==97);
            }
            for(var i=0;i<33+128;i++)Step(g,x=>x.TickStory());
            Check(g.State.Dialogue?.Script==message&&!g.StoryNeedsTicks,"Actual dialogue branch waits for player");Reject(g,s=>s.Story!.Dodoria!.Dialogue=1);Reject(g,s=>s.Story!.Scene!.Frames++);
            Reject(g,s=>{s.Story!.Dodoria!.Dialogue=message==0x130?0xD2:0x130;s.Dialogue!.Script=s.Story.Dodoria.Dialogue;});
            Check(JsonSerializer.Serialize(new{g.State.Party,g.State.Hand,g.State.Inventory,g.State.AttackRandom,g.State.DefenseRandom,g.State.Zeni})==resources,"Story preserves party/resources/RNG");
            if(capture)File.WriteAllBytes(Path.Combine(output,"pc-dodoria10843-field.rgba"),PcEarlyStoryRenderer.Render(g));
            while(g.State.Dialogue is not null)Step(g,x=>x.AdvanceDialogue());
            Check(g.State.Phase==PcPhase.Battle&&g.State.Battle is{Encounter:37}&&g.State.Battle.Enemies.Single().Id==27,"Actual dialogue enters encounter25hex/Dodoria27");
            Reject(g,s=>s.Battle!.Encounter=36);Reject(g,s=>s.Story!.Dodoria!.Phase=PcNamekDodoriaPhase.Explosions);
        }
        foreach(var (identity,prior,message) in new[]{(1,false,0x130),(11,false,0x130),(5,false,0xD2),(1,true,0xD2)})
        {
            var g=Field(identity,prior);Enter(g,message,identity==11);var xp=g.State.Party[0].Experience;
            var dead=PcFighter.Create(data,3,4,9);dead.Hp=0;dead.Status=3;g.State.Party.Add(dead);
            g.State.Party[0].Bp=0xFFFFFF;g.State.Battle!.Enemies[0].Hp=1;
            for(var rounds=0;g.State.Phase==PcPhase.Battle;rounds++){Check(rounds<20,"Assisted Dodoria victory terminates");g.State.Hand[0]=new(8,8,0);Step(g,x=>x.CommitRound([new(0,0,0,0)]));Drain(g);}
            Check(g.State.Phase==PcPhase.Victory,"Dodoria reaches actual victory");Step(g,x=>PcBattleDropChecks.FinishVictory(x));
            Check(g.State.Party[0].Experience==xp+3100&&g.State.Party.Count==1&&g.State.StoredParty.Single(p=>p.Curve==4) is{Hp:0,Unavailable:true,Status:0,ActionCursor:0},"Original3100 XP and KO/status cleanup once");
            Check(g.State.Story!.Dodoria!.Phase==PcNamekDodoriaPhase.VictoryWait&&g.State.Dialogue is null,"Victory retains field owner");
            for(var i=0;i<16;i++)Step(g,x=>x.TickStory());Check(g.State.Dialogue?.Script==0xD3,"Source wait10hex then Bulma aftermath");
            while(g.State.Dialogue is not null)Step(g,x=>x.AdvanceDialogue());
            Check(g.State.Story?.Stage==PcStoryStage.NamekGokuShip&&g.StoryNeedsTicks&&g.State.Map==9,"Dodoria aftermath connects the Goku ship story");var saved=g.Save();Check(!g.Move(0,0)&&g.Save()==saved,"Cannot retrigger Dodoria or duplicate rewards");victories++;
        }
        var sawDamage=false;var sawMiss=false;var sawKo=false;
        foreach(var seed in new ushort[]{0,1,15,255})foreach(byte attack in new byte[]{4,8})foreach(byte defense in new byte[]{1,8})foreach(var power in new[]{1L,100L,1000L})foreach(var hp in new[]{1,40000})
        {
            var g=PcSession.New(content,skipOpening:true);var p=PcFighter.Create(data,9,1,9);p.Hp=hp;p.MaxHp=60000;p.Bp=100;g.State.Party=[p];g.State.StoredParty=[PcFighter.Create(data,57,0,16)];g.State.Hand[0]=new(1,defense,0);g.BeginBattle(37);
            var e=g.State.Battle!.Enemies[0];e.Hp=e.MaxHp=60000;e.Bp=power;e.Ki=e.MaxKi=100;e.Attack=attack;e.Defense=8;e.Style=5;
            e.ActionCursor=(byte)Enumerable.Range(0,6).First(c=>{var a=e.ToRecord(data);a.ActionCursor=(byte)c;return PcEnemyActions.Resolve(data,a,(byte)seed).ActionId==32;});g.State.AttackRandom=seed;
            var actor=e.ToRecord(data);var target=p.ToRecord(data);target.CardAttack=1;target.CardDefense=defense;target.Mode=0;target.Control=0x80;
            var action=PcEnemyActions.Resolve(data,actor,(byte)seed);Check(action.ActionId==32&&action.KiCost==6,"Actual Mouth Blast cursor/cost");
            var random=new OriginalRandomState(seed,g.State.DefenseRandom);Check(OriginalTurnPriority.Select([target],[actor],random).Actor is{Side:BattleSide.Opponent,Index:0},"Dodoria first source action");
            var attributes=Enumerable.Range(0,128).Select(i=>CardBattlePower.GetOriginalCardAttribute((byte)i)).ToArray();OriginalAutomaticTarget.Select(data.Combat.TargetPolicies[27],BattleSide.Opponent,actor,[target],data.Combat.TargetWeights,attributes,random);
            var latch=random.AdvanceAttack();var expected=PcReferenceCombat.Calculate(rom,actor,target,37,0,latch,0,1,true);var amount=expected.Hits==0||expected.Rank<2?0:Math.Min(hp,expected.Damage);
            Step(g,x=>x.CommitRound([new(0,0,0,0)]));var first=g.State.Battle.Events[0];
            Check(first.EnemyActor&&first.Action==32&&first.Damage==amount&&first.Missed==(expected.Hits==0)&&first.Ko==(amount==hp),"Actual Mouth Blast equals pure source first damage");
            var events=g.State.Battle.Events.Where(v=>v.EnemyActor&&v.Kind==PcBattleEventKind.Damage).ToArray();Check(g.State.Battle.Enemies[0].Ki==100-events.Sum(v=>data.Actions.Single(a=>a.Id==v.Action).KiCost),"Actual selected Ki costs spent once");
            Check(g.State.Party[0].Hp==hp-g.State.Battle.Events.Where(v=>v.EnemyActor&&v.Target==0&&v.Kind is PcBattleEventKind.Damage or PcBattleEventKind.FollowUp or PcBattleEventKind.Counterattack).Sum(v=>v.Damage),"Mouth Blast andseparate physical follow-ups account forHP exactly once");sawDamage|=amount>0;sawMiss|=expected.Hits==0;sawKo|=first.Ko;attacks++;Drain(g);
        }
        Check(sawDamage&&sawMiss&&sawKo,$"Mouth Blast hit/miss/lethal coverage:{sawDamage}/{sawMiss}/{sawKo}");
        var defeat=Field();Enter(defeat,0x130);defeat.State.Party[0].Hp=1;defeat.State.Party[0].Bp=1;defeat.State.Battle!.Enemies[0].Bp=0xFFFFFF;
        for(var i=0;i<8&&defeat.State.Phase==PcPhase.Battle;i++){Step(defeat,x=>x.CommitRound([new(0,0,0,0)]));Drain(defeat);}
        Check(defeat.State.Phase==PcPhase.Defeat&&!defeat.PendingDodoriaAftermath,"Defeat never advances story");
        var compatibility="Parent19 save fixture unavailable.";var parentPath=Path.Combine(output,"pc-cui-assets19/game.pcdata");
        if(File.Exists(parentPath))
        {
            using var parent=new PcContent(parentPath,intermediateFormat:19);var old=PcSession.New(parent,skipOpening:true);var saved=old.Save();var migrated=PcSession.Restore(content,saved);var expected=JsonSerializer.Deserialize<PcSave>(saved)!;expected.Content=content.Identity;
            Check(migrated.Save()==JsonSerializer.Serialize(expected),"Actual parent19 save only normalizes content identity");var again=PcSession.Restore(content,migrated.Save());migrated.Move(1,0);again.Move(1,0);Check(migrated.Save()==again.Save(),"Migrated save deterministic future");compatibility="Actual parent19 save preserves state and deterministic future.";
            old.State.Map=9;old.State.X=336;old.State.Y=896;old.State.WorldPlayerGroup=1;old.State.PendingFieldScript=26;old.State.StoryFlags.UnionWith(["quest:0","quest:3","quest:7","quest:24","quest:27","quest:29"]);
            var resources=JsonSerializer.Serialize(new{old.State.Party,old.State.Hand,old.State.Inventory,old.State.AttackRandom,old.State.DefenseRandom,old.State.Zeni});
            var resumed=PcSession.Restore(content,old.Save());Check(resumed.State.Story?.Dodoria?.Phase==PcNamekDodoriaPhase.EntryFade&&resumed.State.PendingFieldScript is null,"Parent19 unfinished Dodoria request resumes its new PC owner");
            Check(JsonSerializer.Serialize(new{resumed.State.Party,resumed.State.Hand,resumed.State.Inventory,resumed.State.AttackRandom,resumed.State.DefenseRandom,resumed.State.Zeni})==resources,"Pending request migration preserves earned resources");Step(resumed,x=>x.TickStory());compatibility+=" Its unfinished script26 resumes without losing earned resources.";
        }
        return [$"Independent Dodoria:{vectors} pure-source AI vectors,{attacks} exact source Mouth Blast first attacks,{victories} assisted victories,{futures} canonical saved futures pass. Actual field gate,195 decoded frames,Tien/prior-flag dialogue branches,3100 XP,KO cleanup,defeat and retained aftermath pass.",compatibility,
            "Field explosion choreography,complete flash/zoom/global scene timing/audio and gravity/later campaign remain unfinished. Synthetic stats/assisted finishes are component checks,not an earned full campaign."];
    }
}
