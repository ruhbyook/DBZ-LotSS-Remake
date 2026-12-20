using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeDataCompiler;

internal static class PcNamekCuiChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var data=content.Data;var source=new OriginalEffectData(rom);var vectors=0;var futures=0;var waves=0;var victories=0;
        void Check(bool yes,string why){if(!yes)throw new InvalidOperationException(why);}
        void Step(PcSession g,Action<PcSession> action,bool raster=false)
        {var saved=g.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Cui canonical save");action(g);action(copy);Check(copy.Save()==g.Save(),"Cui saved future");_=PcSession.Restore(content,g.Save());if(raster)Check(PcFieldRenderer.Render(g).AsSpan().SequenceEqual(PcFieldRenderer.Render(copy)),"Cui retained field raster");futures++;}
        void Reject(PcSession g,Action<PcSave> change)
        {var state=JsonSerializer.Deserialize<PcSave>(g.Save())!;change(state);try{PcSession.Restore(content,JsonSerializer.Serialize(state));}catch(InvalidDataException){return;}throw new InvalidOperationException("Malformed Cui story accepted");}
        var script=Convert.FromHexString("1B12031B4C02A408240F1B10182D05CE0011240433D601248F1B1A71160C1D01");
        Check(source.ReadWord(0x06D109+25*2)==0xD61C&&source.ReadWord(0x038A11+24*2)==0x8AE6,"Original Cui field/AI selectors");
        for(var i=0;i<script.Length;i++)Check(source.ReadByte(0x06D61C+i)==script[i],"Complete original Cui field script");
        foreach(var attack in Enumerable.Range(1,8))foreach(var ki in new[]{0,1,5,6,11,12,16,100})foreach(var cursor in Enumerable.Range(0,6))foreach(var mode in new byte[]{0,5})foreach(var latch in new byte[]{0,1})
        {
            var actor=data.CreateActor(24);actor.CardAttack=(byte)attack;actor.Mode=mode;actor.CurrentKi=ki;actor.ActionCursor=(byte)cursor;
            var action=PcEnemyActions.Resolve(data,actor,latch);var original=PcReferenceCombat.EnemyAction(rom,24,(byte)attack,mode,actor.CurrentHp,ki,(byte)cursor,latch);
            Check((action.ActionId,action.Metadata,action.Scale,actor.ActionCursor,actor.Control)==(original.Action,original.Metadata,original.Scale,original.Cursor,original.Control),"Pure original Cui action/cursor/side-data comparison");vectors++;
        }
        PcSession Field(ushort seed=1,int count=3)
        {
            var g=PcSession.New(content,seed,skipOpening:true);g.State.Map=9;g.State.X=560;g.State.Y=2216;g.State.WorldPlayerGroup=1;g.State.Facing=1;
            g.State.Party=[];for(var i=0;i<count;i++){var p=PcFighter.Create(data,9,1,9);p.MaxHp=65535;p.Hp=60000;p.Ki=Math.Min(5,p.MaxKi);p.Bp=10000+i*300;p.Status=0;p.ActionCursor=2;g.State.Party.Add(p);}
            g.State.StoryFlags.UnionWith(["quest:0","quest:30","quest:197"]);return g;
        }
        void EnterBattle(PcSession g,bool capture=false)
        {
            var economy=(g.State.AttackRandom,g.State.DefenseRandom,g.State.Zeni,JsonSerializer.Serialize(g.State.Party),JsonSerializer.Serialize(g.State.Inventory));
            Step(g,x=>x.Move(0,0));Check(g.State.Story?.Stage==PcStoryStage.NamekCui&&g.State.PendingFieldScript is null,"Actual grounded field gate starts Cui");
            Reject(g,s=>s.Story!.Cui!.Timer=15);Reject(g,s=>s.Story!.Cui!.OriginX++);Reject(g,s=>s.StoryFlags.Add("quest:29"));Reject(g,s=>s.Dialogue=new(){Script=6});
            for(var i=0;i<15;i++)Step(g,x=>x.TickStory(),true);
            Check(g.State.Story!.Cui!.Phase==PcNamekCuiPhase.Pause,"Original15-tick appearance");
            if(capture)File.WriteAllBytes(Path.Combine(output,"pc-cui10780-field.rgba"),PcFieldRenderer.Render(g));
            Reject(g,s=>s.Story!.Cui!.Timer=24);
            for(var i=0;i<24;i++)Step(g,x=>x.TickStory());Check(g.State.Dialogue?.Script==0xCE,"Original24-tick pause then Cui dialogue");
            Check(economy==(g.State.AttackRandom,g.State.DefenseRandom,g.State.Zeni,JsonSerializer.Serialize(g.State.Party),JsonSerializer.Serialize(g.State.Inventory)),"No field appearance resource/RNG changes");
            while(g.State.Dialogue is not null)Step(g,x=>x.AdvanceDialogue());
            Check(g.State.Phase==PcPhase.Battle&&g.State.Battle is{Encounter:36}&&g.State.Battle.Enemies.Single().Id==24,"Actual encounter24hex enters independent combat");
            Reject(g,s=>s.Story!.Cui!.Phase=PcNamekCuiPhase.Pause);Reject(g,s=>s.Battle!.Encounter=35);
        }
        foreach(var attack in new byte[]{2,5,8})
        {
            var g=Field((ushort)(20+attack),1);EnterBattle(g);
            var enemy=g.State.Battle!.Enemies.Single();enemy.Attack=attack;enemy.Style=5;enemy.Ki=100;enemy.Bp=19000;
            g.State.Party[0].Bp=1;var hp=g.State.Party[0].Hp;
            Step(g,x=>x.CommitRound([new(0,0,0,0)]));
            var events=g.State.Battle!.Events.Where(e=>e.EnemyActor&&e.Kind==PcBattleEventKind.Damage).ToArray();Check(events.Length>0,"Cui really attacks in an independent round");
            var expected=data.ResolveAction(24,1,attack).ActionId;Check(events.All(e=>e.Action==expected)&&g.State.Battle.Enemies[0].Ki==100-data.Actions.Single(a=>a.Id==expected).KiCost,"Real Cui Energy Wave variant and single Ki debit");
            Check(g.State.Party[0].Hp==hp-g.State.Battle.Events.Where(e=>e.EnemyActor&&e.Target==0&&e.Kind is PcBattleEventKind.Damage or PcBattleEventKind.FollowUp or PcBattleEventKind.Counterattack).Sum(e=>e.Damage),"Cui casts andseparate follow-ups account forHP exactly once");waves+=events.Length;
            while(g.State.Battle.EventCursor<g.State.Battle.Events.Count)Step(g,x=>x.AdvanceEvent());
        }
        foreach(var count in new[]{2,4,8})
        {
            var g=Field((ushort)(100+count),count);var removed=g.State.Party[1];removed.Curve=4;removed.Hp=0;removed.Status=3;removed.ActionCursor=5;var removedXp=removed.Experience;
            g.State.Party.Add(new(){Id=84,Curve=12,RosterIdentity=12,Level=0,Hp=51,MaxHp=51,Ki=6,MaxKi=6,Bp=0});
            EnterBattle(g,count==2);var xp=g.State.Party[0].Experience;var hand=g.State.Hand.Count;g.State.Party[0].Bp=0xFFFFFF;g.State.Battle!.Enemies[0].Hp=1;
            var rounds=0;while(g.State.Phase==PcPhase.Battle)
            {Check(++rounds<20,"Assisted Cui victory terminates");Step(g,x=>x.CommitRound([new(0,0,0,0)]));while(g.State.Battle!.EventCursor<g.State.Battle.Events.Count)Step(g,x=>x.AdvanceEvent());}
            Check(g.State.Phase==PcPhase.Victory&&!g.QuestFlag(29),"Actual victory waits for completion;quest29 is not granted early");
            Step(g,x=>PcBattleDropChecks.FinishVictory(x),true);
            Check(g.State.Story?.Cui?.Phase==PcNamekCuiPhase.Vanishing&&g.State.Battle is null&&g.State.Party.Count==count&&!g.QuestFlag(29),"XP/KO cleanup precede vanish");
            Check(g.State.Party[0].Experience==xp+1600&&g.State.Party.Last() is{Curve:12,Level:0,Bp:0,Experience:1600},"Original1600 XP once,including capped child");
            Check(g.State.StoredParty.Single(p=>p.Curve==4) is{Hp:0,Unavailable:true,Status:0,ActionCursor:0}&&g.State.StoredParty.Single(p=>p.Curve==4).Experience==removedXp,"KO identity stored without recovery or XP");
            Check(g.State.Party.All(p=>p.Status==0&&p.ActionCursor==0)&&g.State.StoryFlags.Contains("quest:197"),"Original cleanup and unrelated flag retained");
            Reject(g,s=>s.Story!.Cui!.Timer=15);
            for(var i=0;i<15;i++)Step(g,x=>x.TickStory(),true);
            Check(g.State.Story is null&&g.QuestFlag(29)&&g.State.X==560&&g.State.Y==2216&&g.State.Map==9,"Original hide/quest29/end resumes same field");
            var reward=g.State.Party[0].Experience;Step(g,x=>x.Move(0,0));Check(g.State.Story is null&&g.State.PendingFieldScript is null&&g.State.Party[0].Experience==reward,"Cui completion cannot retrigger or duplicate XP");victories++;
        }
        var defeat=Field(7,1);EnterBattle(defeat);defeat.State.Party[0].Hp=1;defeat.State.Party[0].Bp=1;defeat.State.Battle!.Enemies[0].Bp=0xFFFFFF;
        for(var i=0;i<8&&defeat.State.Phase==PcPhase.Battle;i++){Step(defeat,g=>g.CommitRound([new(0,0,0,g.BattleOrderTargets(0,0,0).First())]));while(defeat.State.Battle!.EventCursor<defeat.State.Battle.Events.Count)Step(defeat,g=>g.AdvanceEvent());}
        Check(defeat.State.Phase==PcPhase.Defeat&&!defeat.QuestFlag(29),"Defeat does not award Cui completion");
        return [$"Independent Cui: {vectors} pure-source action/cursor/side-data vectors,{waves} actual Energy Wave attacks,{victories} assisted victories,{futures} canonical saved futures; field appearance/dialogue,XP/KO cleanup,defeat and one-time return pass.",
            "Cui source combat flash/zoom,support-item/Vegeta-followup behavior,complete battle presentation/audio and full campaign remain unfinished. Altered-party/stat fixtures are component evidence,not an earned uninterrupted route."];
    }
}
