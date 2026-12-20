using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeDataCompiler;
internal static class PcVegetaChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var data=content.Data;var futures=0;var compared=0;
        void Check(bool ok,string name){if(!ok)throw new InvalidOperationException(name);}
        void Step(PcSession g,Action<PcSession> action)
        {var s=g.Save();var other=PcSession.Restore(content,s);Check(s==other.Save(),"Vegeta canonical save");action(g);action(other);Check(g.Save()==other.Save(),"Vegeta saved future");futures++;}
        void Reject(PcSession g,Action<PcSave> change,string name)
        {var s=JsonSerializer.Deserialize<PcSave>(g.Save())!;change(s);try{PcSession.Restore(content,JsonSerializer.Serialize(s));}catch(Exception e)when(e is InvalidDataException or InvalidOperationException or ArgumentException){return;}throw new InvalidOperationException("Accepted "+name);}
        void Dialogue(PcSession g){for(var i=0;g.State.Dialogue is not null&&i<30;i++)Step(g,x=>x.AdvanceDialogue());Check(g.State.Dialogue is null,"Vegeta dialogue releases");}
        void Win(PcSession g)
        {if(g.State.Battle!.Encounter==20){foreach(var p in g.State.Party.Where(p=>p.Curve==2))p.Hp=0;g.State.StoryFlags.Add("nappa:piccolo-sacrificed");}foreach(var e in g.State.Battle!.Enemies)e.Hp=0;g.State.Battle.Events.Clear();g.State.Battle.NativeSkills=null;g.State.Battle.NativeActionCompletions=null;g.State.Battle.SkillVisuals=null;g.State.Battle.Hud=null;g.State.Battle.PhysicalVisuals=null;g.State.Battle.EventCursor=0;g.State.Phase=PcPhase.Victory;Step(g,x=>PcBattleDropChecks.FinishVictory(x));}
        PcSession Fixture(int flag)
        {
            var g=PcSession.New(content,skipOpening:true);g.State.Map=5;g.State.X=1312;g.State.Y=1178;g.State.Facing=2;g.State.WorldPlayerGroup=2;
            g.State.Party=[PcFighter.Create(data,9,1,9),PcFighter.Create(data,1,2,8)];g.State.StoredParty=g.State.Party.Select(Clone).ToList();
            var earned=PcFighter.Create(data,0x39,0,9);earned.Hp=3;earned.Ki=1;earned.Experience+=73;g.State.StoredParty.Add(earned);
            foreach(var q in new[]{9,10,16,17,18,19,25,26,27,28,208})g.State.StoryFlags.Add($"quest:{q}");
            if(flag>=0)g.State.StoryFlags.Add($"quest:{flag}");else{g.State.Party.Add(Clone(earned));g.State.WorldPlayerGroup=0;g.State.StoryFlags.Add("goku:earth-arrival");}
            g.State.PendingFieldScript=73;g.ContinuePendingStory();Dialogue(g);Win(g);Win(g);
            for(var i=0;i<30&&g.StoryNeedsTicks;i++)Step(g,x=>x.TickStory());Win(g);
            for(var i=0;g.State.Story!.Saiyan!.Phase!=PcSaiyanPhase.VegetaRelocationBoundary&&i<400;i++)
            {if(g.State.Dialogue is not null)Dialogue(g);else if(g.StoryNeedsTicks)Step(g,x=>x.TickStory());else throw new InvalidOperationException("Lost negotiation continuation.");}
            Check(g.State.Story!.Saiyan!.Phase==PcSaiyanPhase.VegetaRelocationBoundary,"Actual Nappa aftermath reaches relocation owner");return g;
        }
        var source=PcReferenceCombat.VegetaRoute(rom);var route=PcVegetaRoute.Frames;
        Check(source.Length==route.Count&&route.Count==488,"Source relocation duration includes setup/zero-count ticks");
        for(var i=0;i<route.Count;i++)Check(route[i].X==source[i].X&&route[i].Y==source[i].Y&&route[i].Facing==source[i].Facing,$"Pure source route frame{i}");
        Check(route[^1].X==584&&route[^1].Y==688,"Source relocation displacement");
        foreach(var ki in new[]{0,12,24,25,49,50,100})foreach(byte attack in new byte[]{1,4,7,8})foreach(byte mode in new byte[]{0,5})foreach(byte cursor in new byte[]{0,1,2,3,5})foreach(var giant in new[]{false,true})
        {
            var actor=data.CreateActor(15);actor.CurrentKi=ki;actor.CardAttack=attack;actor.Mode=mode;actor.ActionCursor=cursor;
            var actual=PcEnemyActions.Resolve(data,actor,1,giant);var expected=PcReferenceCombat.EnemyAction(rom,15,attack,mode,240,ki,cursor,1,giant);
            Check(actual.ActionId==expected.Action&&actual.Metadata==expected.Metadata&&actual.Scale==expected.Scale&&actor.ActionCursor==expected.Cursor,$"Vegeta source AI {ki}/{attack}/{mode}/{cursor}/{giant}: got{actual.ActionId}/{actual.Metadata}/{actual.Scale}/{actor.ActionCursor},expected{expected}");compared++;
        }
        var actions=new HashSet<int>();
        foreach(byte cursor in new byte[]{1,2})
        {
            var combat=PcSession.New(content,skipOpening:true);combat.State.Party=[PcFighter.Create(data,0x39,0,9)];
            var player=combat.State.Party[0];player.Hp=player.MaxHp=60000;player.Bp=100;combat.State.Hand[0]=new(1,8,0);combat.BeginBattle(21);
            var enemy=combat.State.Battle!.Enemies[0];enemy.Hp=enemy.MaxHp=60000;enemy.Bp=100;enemy.Ki=enemy.MaxKi=100;enemy.Attack=8;enemy.Defense=8;enemy.Style=5;enemy.ActionCursor=cursor;
            Step(combat,x=>x.CommitRound([new(0,0,0,x.BattleOrderTargets(0,0,0).First())]));foreach(var ev in combat.State.Battle.Events.Where(e=>e.EnemyActor))actions.Add(ev.Action);
            Check(combat.State.Battle.Enemies[0].Ki<100,"Executed Vegeta attack spends Ki");
        }
        Check(actions.Contains(10)&&actions.Contains(28),"Actual isolated Vegeta beam and Bakuhatsuha rounds");
        foreach(var flag in new[]{-1,3,4})
        {
            var g=Fixture(flag);var original=g.State.Party.Select(Clone).ToList();var resources=JsonSerializer.Serialize(new{g.State.Inventory,g.State.Hand,g.State.Zeni,g.State.AttackRandom,g.State.DefenseRandom});
            Step(g,x=>x.TickStory());var v=g.State.Story!.Saiyan!.Vegeta!;
            Check(g.State.Party.Count==1&&g.State.Party[0].Curve==0&&JsonSerializer.Serialize(g.State.Party[0])==JsonSerializer.Serialize(original.Single(p=>p.Curve==0)),"Split preserves earned Goku");
            Check(JsonSerializer.Serialize(v.Survivors)==JsonSerializer.Serialize(original.Where(p=>p.Curve!=0))&&v.OriginX==1312&&v.OriginY==1178,"Split retains active survivors and original coordinates");
            Check(g.State.Story.Saiyan.OriginalOrder.SequenceEqual(original.Select(p=>p.Curve!.Value)),"Native0C retains original party order for later chapter restoration");
            Reject(g,s=>s.Story!.Scene=null,"missing relocation scene");
            Reject(g,s=>s.Flying=false,"missing flight state");Reject(g,s=>s.Story!.Scene!.Frames=99,"wrong flight clock");Reject(g,s=>s.X++,"wrong route coordinate");
            Reject(g,s=>s.Story!.Saiyan!.Vegeta=null,"missing survivor owner");Reject(g,s=>s.Story!.Saiyan!.Vegeta!.Survivors.Add(Clone(s.Party[0])),"Goku in survivor group");
            Reject(g,s=>s.Story!.Saiyan!.Vegeta!.Survivors[0].Hp=0,"KO in active bench");Reject(g,s=>s.Story!.Saiyan!.Vegeta!.Survivors[0].Hp=999999,"invalid survivor HP");
            for(var i=0;g.State.Story.Saiyan.Phase==PcSaiyanPhase.VegetaRelocation&&i<600;i++)
            {
                if(flag==-1&&i is 200 or 520){var path=Path.Combine(output,$"vegeta-relocation10507-{i}.rgba");if(!File.Exists(path))File.WriteAllBytes(path,PcEarlyStoryRenderer.Render(g));}
                Step(g,x=>x.TickStory());
            }
            Check(g.State.Story.Saiyan.Phase==PcSaiyanPhase.VegetaChallenge&&g.State.Dialogue?.Script==161&&g.State.X==1896&&g.State.Y==1866&&!g.State.Flying,"Flight/land/two24-tick holds reach source challengeA1");
            Check(g.QuestFlag(8)&&!g.QuestFlag(9)&&!g.QuestFlag(10)&&g.State.Story.Scene!.Actors.Single()==new PcStoryActor(19,1896,1826,0),"Source flags and Vegeta placement");
            Check(JsonSerializer.Serialize(new{g.State.Inventory,g.State.Hand,g.State.Zeni,g.State.AttackRandom,g.State.DefenseRandom})==resources,"Flight never spends resources or random state");
            Dialogue(g);Check(g.State.Battle?.Encounter==21&&g.State.Party.Count==1&&g.State.Story.Saiyan.SourceStage==10,"Source solo Vegeta stage10 begins");
            var victory=PcSession.Restore(content,g.Save());Win(victory);Check(victory.State.Story!.Saiyan!.Phase==PcSaiyanPhase.VegetaVictoryBoundary,"Early actual victory keeps cinematic continuation");
            var p=g.State.Party[0];p.Hp=p.MaxHp=60000;p.Ki=p.MaxKi=100;p.Bp=100;g.State.Hand[0]=new(1,8,0);
            var e=g.State.Battle!.Enemies[0];e.Hp=e.MaxHp=60000;e.Ki=e.MaxKi=100;e.Bp=100;e.Attack=1;e.Defense=8;e.Style=0;
            Step(g,x=>x.CommitRound([new(0,0,0,x.BattleOrderTargets(0,0,0).First())]));Check(g.State.Phase==PcPhase.Battle,"Real solo round survives");
            var count=g.State.Battle!.Events.Count;for(var i=0;i<count;i++)Step(g,x=>x.AdvanceEvent());
            Check(g.State.Story.Saiyan.Phase==PcSaiyanPhase.VegetaSoloReturnBoundary&&g.State.Phase==PcPhase.Field&&g.State.Battle is null&&g.State.Story.Saiyan.Vegeta!.RetainedBattle?.Round==2,"First round retains duel for source field return");
            Reject(g,s=>s.Story!.Saiyan!.Vegeta!.RetainedBattle!.Round=3,"wrong solo return round");Reject(g,s=>s.Story!.Saiyan!.Vegeta!.RetainedBattle!.Enemies[0].Hp=0,"dead retained Vegeta");
        }
        return [$"Independent Vegeta relocation/split/challenge/first duel pass {futures} canonical saved futures,all {route.Count} source movement frames and {compared} pure-source enemy materializations.",
            "Source route2 is scripted field movement,not a cinematic. It preserves earned Goku,survivors and resources,sets landing flags,places Vegeta and begins solo stage10 encounter21; first real round retains its field-return owner.",
            "Assisted Nappa setup and isolated altered-stat rounds are component evidence. Gohan support/rage,full choreography/audio and complete campaign remain unfinished."];
    }
    private static PcFighter Clone(PcFighter p)=>JsonSerializer.Deserialize<PcFighter>(JsonSerializer.Serialize(p))!;
}
