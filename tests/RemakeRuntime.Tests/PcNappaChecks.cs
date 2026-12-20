using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeDataCompiler;

internal static class PcNappaChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var data=content.Data;var futures=0;var compared=0;
        void Check(bool ok,string name){if(!ok)throw new InvalidOperationException(name);}
        void Step(PcSession g,Action<PcSession> action)
        {var s=g.Save();var other=PcSession.Restore(content,s);Check(s==other.Save(),"Nappa canonical save");action(g);action(other);Check(g.Save()==other.Save(),"Nappa saved future");futures++;}
        void Reject(Action action,string name){try{action();}catch(Exception e)when(e is InvalidDataException or InvalidOperationException or ArgumentException){return;}throw new InvalidOperationException("Accepted "+name);}
        foreach(var id in new[]{6,14})foreach(var hp in new[]{19,20,275,276})foreach(var ki in new[]{0,4,6,8,10,65})
        foreach(byte attack in new byte[]{1,4,7,8})foreach(byte mode in new byte[]{0,5})foreach(byte cursor in new byte[]{0,5})foreach(byte latch in new byte[]{0,1})
        {
            var actor=data.CreateActor(id);actor.CurrentHp=hp;actor.CurrentKi=ki;actor.CardAttack=attack;actor.Mode=mode;actor.ActionCursor=cursor;
            var actual=PcEnemyActions.Resolve(data,actor,latch);var expected=PcReferenceCombat.EnemyAction(rom,id,attack,mode,hp,ki,cursor,latch);
            Check(actual.ActionId==expected.Action&&actual.Metadata==expected.Metadata&&actual.Scale==expected.Scale&&actor.ActionCursor==expected.Cursor&&actor.Control==expected.Control,
                $"Source enemy materialization {id}/{hp}/{ki}/{attack}/{mode}/{cursor}/{latch}: got{actual.ActionId}/{actual.Metadata}/{actual.Scale}/{actor.ActionCursor}/{actor.Control},expected{expected}");compared++;
        }
        PcSession Fixture(int flag)
        {
            var g=PcSession.New(content,skipOpening:true);g.State.Map=5;g.State.X=1312;g.State.Y=1178;g.State.Facing=2;g.State.WorldPlayerGroup=2;
            g.State.Party=[PcFighter.Create(data,9,1,9),PcFighter.Create(data,1,2,8)];g.State.StoredParty=g.State.Party.Select(Clone).ToList();
            var earned=PcFighter.Create(data,0x39,0,9);earned.Hp=3;earned.Ki=1;earned.Experience+=73;g.State.StoredParty.Add(earned);
            for(var c=3;c<=6;c++)g.State.StoredParty.Add(PcFighter.Create(data,data.EarthReturn.HumanActors[c-3],c,9));
            foreach(var q in new[]{9,10,16,17,18,19,25,26,27,28,208})g.State.StoryFlags.Add($"quest:{q}");
            if(flag>=0)g.State.StoryFlags.Add($"quest:{flag}");else {g.State.Party.Add(Clone(earned));g.State.WorldPlayerGroup=0;g.State.StoryFlags.Add("goku:earth-arrival");}
            g.State.PendingFieldScript=73;g.ContinuePendingStory();return g;
        }
        void Dialogue(PcSession g){for(var i=0;g.State.Dialogue is not null&&i<25;i++)Step(g,x=>x.AdvanceDialogue());Check(g.State.Dialogue is null,"Nappa dialogue releases");}
        void Win(PcSession g)
        {foreach(var e in g.State.Battle!.Enemies)e.Hp=0;g.State.Battle.Events.Clear();g.State.Battle.PhysicalVisuals=null;g.State.Battle.EventCursor=0;g.State.Phase=PcPhase.Victory;Step(g,x=>PcBattleDropChecks.FinishVictory(x));}
        foreach(var flag in new[]{-1,0,1,2})foreach(var sensing in new[]{false,true})
        {
            var g=Fixture(flag);if(sensing)g.State.StoryFlags.Add("quest:6");
            var stored=JsonSerializer.Serialize(g.State.StoredParty.Single(p=>p.Curve==0));Dialogue(g);Check(g.State.Battle?.Encounter==18,"Source solo battle retained");Win(g);
            var pages=new List<int>();var ticks=0;var group=0;var approach=0;var restored=false;
            for(var i=0;i<1500&&g.State.Story!.Saiyan!.Phase!=PcSaiyanPhase.NappaBattle;i++)
            {
                if(g.State.Dialogue is {} d)
                {
                    if(g.State.Story.Scene is {Step:6})
                    {
                        var earned=g.State.StoredParty.Single(p=>p.Curve==0);var arriving=g.State.Party.Single(p=>p.Curve==0);
                        Check(arriving.Hp==earned.Hp&&arriving.Ki==earned.Ki&&arriving.Experience==earned.Experience&&arriving.Bp==earned.Bp,"Arrival itself never heals/reconstructs earned Goku");restored=true;
                    }
                    pages.Add(d.Script);Step(g,x=>x.AdvanceDialogue());
                }
                else if(g.StoryNeedsTicks)
                {
                    if(g.State.Story.Scene is {Kind:PcEarlySceneKind.GokuArrival,Step:1})approach++;
                    Step(g,x=>x.TickStory());ticks++;
                }
                else if(g.State.Battle?.Encounter==19){group++;Win(g);}
                else throw new InvalidOperationException("Lost Goku/Nappa continuation.");
            }
            Check(g.State.Battle?.Encounter==20&&g.State.Story!.Saiyan!.SourceStage==5,"Goku arrival reaches Nappa stage5");
            Check(group==(flag==1?0:1),"Source flag1 skips five-Saibaman group");
            if(flag>=0)
            {
                Check(approach==data.EarthParty.ApproachFrames.Length,"Full reused approach phases");
                var expectedSensing=flag==0&&sensing?155:142;
                Check(pages.Contains(expectedSensing)&&pages.Contains(143)&&pages.Contains(144)&&pages.Count(p=>p==149)==5&&!pages.Contains(145),"Source battlefield sensing/son/apology/greeting sequence");
                var goku=g.State.Party.Single(p=>p.Curve==0);var earned=g.State.StoredParty.Single(p=>p.Curve==0);
                var expected=PcReferenceCombat.LevelUp(rom,earned.ToRecord(data),0,earned.Experience+(flag==0?data.Actor(6).Experience*5:0));
                Check(restored&&goku.Hp==expected.Hp&&goku.Ki==expected.Ki&&goku.Experience==expected.Experience&&goku.Bp==expected.Bp,"Later group victory retains real earned XP/level healing");
            }
            else Check(approach==0&&pages.Count==0,"Already-arrived Goku is not replayed");
            Check(JsonSerializer.Serialize(g.State.StoredParty.Single(p=>p.Curve==0))==stored&&g.State.Facing==2&&g.QuestFlag(208),"Stored earned Goku/facing/extended flags persist");
            Win(g);for(var i=0;g.StoryNeedsTicks&&i<30;i++)Step(g,x=>x.TickStory());
            Check(g.QuestFlag(7)&&g.State.Dialogue?.Script==156,"Source Nappa hide/wait/Vegeta aftermath dialogue");Dialogue(g);
            Check(g.State.Story!.Saiyan!.Phase==PcSaiyanPhase.NappaAftermathBoundary,"Retain later arrival/Vegeta cinematic owner");
        }
        // Ordinary real combat exercises both Nappa branches and acid state.
        var observed=new HashSet<int>();
        foreach(var seed in Enumerable.Range(0,2))
        {
            var g=PcSession.New(content,(ushort)seed,skipOpening:true);g.State.Party=[PcFighter.Create(data,0,0,1)];
            var p=g.State.Party[0];p.Hp=p.MaxHp=60000;p.Bp=100;p.Ki=p.MaxKi=65;g.State.Hand[0]=new(1,8,0);g.BeginBattle(20);
            var e=g.State.Battle!.Enemies.Single();e.Hp=e.MaxHp=60000;e.Bp=100;e.Ki=e.MaxKi=65;e.Attack=8;e.Defense=8;e.Style=5;g.State.AttackRandom=(ushort)seed;
            Step(g,x=>x.CommitRound([new(0,0,0,0)]));foreach(var hit in g.State.Battle.Events.Where(e=>e.EnemyActor))observed.Add(hit.Action);
        }
        Check(observed.Contains(28)&&observed.Any(a=>a is 2 or 3 or 10),$"Real Nappa beam and Bakuhatsuha branches: {string.Join(",",observed)}");
        var acid=PcSession.New(content,skipOpening:true);acid.State.Party=[PcFighter.Create(data,0,0,1)];
        var victim=acid.State.Party[0];victim.Hp=victim.MaxHp=60000;victim.Bp=100;acid.State.Hand[0]=new(1,8,0);acid.BeginBattle(18);
        var attacker=acid.State.Battle!.Enemies.Single();attacker.Hp=attacker.MaxHp=60000;attacker.Bp=100;attacker.Ki=attacker.MaxKi=65;attacker.Style=5;attacker.Attack=8;attacker.Defense=8;
        var defense=data.Actor(0).Defense;Step(acid,x=>x.CommitRound([new(0,0,0,0)]));
        var reduced=(defense>>1)+((defense>>1)>>1);Check(acid.State.Battle.Events.Any(e=>e.EnemyActor&&e.Action==12)&&acid.State.Party[0].BattleDefense==reduced&&acid.State.Battle.AcidTargets.Contains(0),"Acid defense persists with saved target mask");
        while(acid.State.Battle.EventCursor<acid.State.Battle.Events.Count)Step(acid,x=>x.AdvanceEvent());
        attacker=acid.State.Battle.Enemies.Single();attacker.Style=5;attacker.Ki=65;Step(acid,x=>x.CommitRound([new(0,0,0,0)]));
        Check(acid.State.Party[0].BattleDefense==reduced,"Acid cannot reduce same player defense twice");
        var bad=Fixture(0);Dialogue(bad);Win(bad);bad.TickStory();bad.State.Story!.Scene!.Step=6;
        Reject(()=>PcSession.Restore(content,bad.Save()),"invalid arrival phase/restored roster");
        return [$"Independent Goku-to-Nappa continuation passes {futures} canonical saved futures and {compared} pure source enemy materialization comparisons.",
            "Early/after-group Goku preserves earned stats,source greetings and group-skip branches; stage5 Nappa reaches its source aftermath owner. Nappa beam/Bakuhatsuha,Saibaman own-HP self-destruction,acid once-per-target defense and saved state are checked.",
            "Later Nappa/Goku/Vegeta scenes,full battle AI/counters/followups,exact choreography/audio/frame RNG and complete campaign remain unfinished."];
    }
    private static PcFighter Clone(PcFighter p)=>JsonSerializer.Deserialize<PcFighter>(JsonSerializer.Serialize(p))!;
}
