using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeDataCompiler;

internal static class PcLateNappaChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var data=content.Data;var futures=0;
        void Check(bool ok,string name){if(!ok)throw new InvalidOperationException(name);}
        void Step(PcSession g,Action<PcSession> action)
        {var s=g.Save();var other=PcSession.Restore(content,s);Check(s==other.Save(),"Late Nappa canonical save");action(g);action(other);Check(g.Save()==other.Save(),"Late Nappa saved future");futures++;}
        void Reject(PcSession g,Action<PcSave> change,string name)
        {var state=JsonSerializer.Deserialize<PcSave>(g.Save())!;change(state);try{PcSession.Restore(content,JsonSerializer.Serialize(state));}catch(Exception e)when(e is InvalidDataException or InvalidOperationException or ArgumentException){return;}throw new InvalidOperationException("Accepted "+name);}
        string Battle(PcSession g)=>JsonSerializer.Serialize(g.State.Battle??g.State.Story!.Saiyan!.SuspendedBattle);
        string Economy(PcSession g)=>JsonSerializer.Serialize(new{g.State.Hand,g.State.EnemyCardIdentities,g.State.Inventory,g.State.Zeni,g.State.AttackRandom,g.State.DefenseRandom});
        void Dialogue(PcSession g,List<int>? pages=null)
        {for(var i=0;g.State.Dialogue is {} d&&i<30;i++){pages?.Add(d.Script);Step(g,x=>x.AdvanceDialogue());}Check(g.State.Dialogue is null,"Late Nappa dialogue releases");}
        void Win(PcSession g)
        {foreach(var e in g.State.Battle!.Enemies)e.Hp=0;g.State.Battle.Events.Clear();g.State.Battle.PhysicalVisuals=null;g.State.Battle.EventCursor=0;g.State.Phase=PcPhase.Victory;Step(g,x=>PcBattleDropChecks.FinishVictory(x));}
        PcSession Fixture(int flag)
        {
            var g=PcSession.New(content,skipOpening:true);g.State.Map=5;g.State.X=1312;g.State.Y=1178;g.State.Facing=2;g.State.WorldPlayerGroup=2;
            g.State.Party=[PcFighter.Create(data,9,1,9),PcFighter.Create(data,1,2,8)];g.State.StoredParty=g.State.Party.Select(Clone).ToList();
            var earned=PcFighter.Create(data,0x39,0,9);earned.Hp=3;earned.Ki=1;earned.Experience+=73;g.State.StoredParty.Add(earned);
            for(var c=3;c<=6;c++)g.State.StoredParty.Add(PcFighter.Create(data,data.EarthReturn.HumanActors[c-3],c,9));
            foreach(var q in new[]{9,10,16,17,18,19,25,26,27,28,208})g.State.StoryFlags.Add($"quest:{q}");
            if(flag>=0)g.State.StoryFlags.Add($"quest:{flag}");else{g.State.Party.Add(Clone(earned));g.State.WorldPlayerGroup=0;g.State.StoryFlags.Add("goku:earth-arrival");}
            g.State.PendingFieldScript=73;g.ContinuePendingStory();Dialogue(g);Win(g);Win(g);
            for(var i=0;i<30&&g.StoryNeedsTicks;i++)Step(g,x=>x.TickStory());
            Check(g.State.Story!.Saiyan!.Phase==PcSaiyanPhase.NappaBattle&&g.State.Battle?.Encounter==20,"Assisted one/five Saibaman outcomes reach actual Nappa");
            return g;
        }
        var expected=PcReferenceCombat.Flight(rom);var flight=PcSaiyanFlight.Frames;
        Check(flight.Count==expected.Length&&flight.Count==97,"Source flight duration");
        for(var i=0;i<expected.Length;i++)Check(flight[i].Scale==expected[i].Scale&&flight[i].ScreenMask==expected[i].ScreenMask,$"Pure source flight frame{i}");
        Check(flight.Any(f=>f.ScreenMask==0)&&flight.Any(f=>f.ScreenMask==1),"Source white/background flash phases");
        var g=Fixture(3);g.State.Party[1].Hp=0; // A physical KO slot must survive the interruption.
        var p=g.State.Party[0];p.Hp=p.MaxHp=60000;p.Bp=100;p.Ki=p.MaxKi=65;
        var n=g.State.Battle!.Enemies[0];n.Hp=n.MaxHp=60000;n.Bp=100;n.Ki=n.MaxKi=65;
        void Round(PcSession game)
        {
            game.State.Hand[0]=new(1,8,0);var e=game.State.Battle!.Enemies[0];e.Attack=1;e.Defense=8;e.Style=0;
            Step(game,x=>x.CommitRound([new(0,0,0,0)]));
            var count=game.State.Battle!.Events.Count;Check(count>0,"Real round creates presentation");
            for(var i=0;i<count;i++)
            {
                if(i<count-1)Check(game.State.Phase==PcPhase.Battle,"Arrival waits for final event");
                Step(game,x=>x.AdvanceEvent());
            }
        }
        Round(g);Round(g);Check(g.State.Story!.Saiyan!.Phase==PcSaiyanPhase.NappaBattle,"No early flight");Round(g);
        Check(g.State.Story!.Saiyan!.Phase==PcSaiyanPhase.NappaFlight&&g.State.Story.Saiyan.SourceStage==6&&g.State.Story.Saiyan.SuspendedBattle?.Round==4,"Three completed rounds start flight");
        var retained=Battle(g);var economy=Economy(g);var party=JsonSerializer.Serialize(g.State.Party);
        Reject(g,s=>s.Story!.Saiyan!.SuspendedBattle=null,"missing retained battle");
        Reject(g,s=>s.Story!.Saiyan!.SuspendedBattle!.Enemies[0].Hp=0,"defeated retained Nappa");
        Reject(g,s=>s.Story!.Saiyan!.SuspendedBattle!.RewardsGranted=true,"repeated retained rewards");
        Reject(g,s=>s.Story!.Saiyan!.SuspendedBattle!.EventCursor--,"unfinished presentation");
        Reject(g,s=>s.Story!.Saiyan!.SuspendedBattle!.Enemies[0].FormationSlot=4,"wrong retained formation");
        Reject(g,s=>s.Story!.Scene!.Frames=97,"completed flight clock");
        Reject(g,s=>s.Story!.Saiyan!.SourceStage=5,"wrong retained source stage");
        Reject(g,s=>s.Story!.Saiyan!.SuspendedBattle!.AcidTargets.Add(8),"invalid retained acid mask");
        Reject(g,s=>s.StoryFlags.Remove("quest:3"),"wrong round branch");
        var snapshots=new List<string>();
        for(var i=0;g.State.Story.Saiyan.Phase==PcSaiyanPhase.NappaFlight&&i<110;i++)
        {
            if(i is 1 or 40 or 80)
            {var pixels=PcEarlyStoryRenderer.Render(g);Check(pixels.Length==256*224*4,"Flight raster dimensions");var file=Path.Combine(output,$"late-nappa-flight10479-{i}.rgba");if(!File.Exists(file))File.WriteAllBytes(file,pixels);snapshots.Add(file);}
            Step(g,x=>x.TickStory());
        }
        Check(g.State.Phase==PcPhase.Battle&&Battle(g)==retained&&Economy(g)==economy&&JsonSerializer.Serialize(g.State.Party)==party,"Flight retains exact fight/economy/KO slots");
        // Winning after the flight but before the later approach keeps source stage6
        // through victory presentation, then follows the post-victory stage7 branch.
        var flightWin=PcSession.Restore(content,g.Save());Win(flightWin);
        for(var i=0;flightWin.StoryNeedsTicks&&i<30;i++){Step(flightWin,x=>x.TickStory());if(flightWin.State.Dialogue is not null)break;}
        Check(flightWin.State.Dialogue?.Script==156&&flightWin.State.Story!.Saiyan!.SourceStage==6,"Stage6 victory remains loadable");
        Dialogue(flightWin);Step(flightWin,x=>x.TickStory());Check(flightWin.State.Dialogue?.Script==155&&flightWin.State.Story!.Saiyan!.SourceStage==7,"Stage6 victory chooses actual late arrival");
        for(var i=0;i<4;i++)Round(g);
        Check(g.State.Story.Saiyan.Phase==PcSaiyanPhase.NappaRoundArrival&&g.State.Story.Saiyan.SuspendedBattle?.Round==8&&g.State.Story.Scene?.Step==1,"Seven completed rounds start approach without sensing");
        retained=Battle(g);economy=Economy(g);var earned=Clone(g.State.StoredParty.Single(f=>f.Curve==0));var pages=new List<int>();var approach=0;
        for(var i=0;g.State.Story.Saiyan.Phase==PcSaiyanPhase.NappaRoundArrival&&i<300;i++)
        {
            if(g.State.Dialogue is not null)Dialogue(g,pages);
            else{if(g.State.Story.Scene?.Step==1)approach++;Step(g,x=>x.TickStory());}
        }
        var arriving=g.State.Party.Single(f=>f.Curve==0);
        Check(g.State.Phase==PcPhase.Battle&&g.State.Story.Saiyan.SourceStage==7&&!g.QuestFlag(1)&&!g.QuestFlag(3)&&g.State.StoryFlags.Contains("goku:earth-arrival"),"Source stage7 and cleared arrival flags resume ongoing fight");
        Check(Battle(g)==retained&&Economy(g)==economy&&g.State.Party.Count==3&&g.State.Party[1].Hp==0&&JsonSerializer.Serialize(arriving)==JsonSerializer.Serialize(earned),"Goku joins exact retained fight without healing or compacting KOs");
        Check(approach==data.EarthParty.ApproachFrames.Length&&pages.Contains(143)&&pages.Contains(144)&&pages.Count(p=>p==149)==5&&!pages.Contains(142)&&!pages.Contains(155)&&!pages.Contains(157),"Source mid-battle approach/son/apology/greeting sequence");
        Round(g);Check(g.State.Phase==PcPhase.Battle&&g.State.Story.Scene is null,"No duplicate late arrival");
        Win(g);for(var i=0;g.StoryNeedsTicks&&i<30;i++){Step(g,x=>x.TickStory());if(g.State.Dialogue is not null)break;}
        Dialogue(g);Step(g,x=>x.TickStory());Check(g.State.Dialogue?.Script==158,"Already-arrived route proceeds to Vegeta negotiation");Dialogue(g);
        Check(g.State.Story.Saiyan.Phase==PcSaiyanPhase.VegetaRelocationBoundary,"Retains actual next relocation owner");
        var waiting=Fixture(4);waiting.State.Party[1].Hp=0;
        waiting.State.Party[0].Hp=waiting.State.Party[0].MaxHp=60000;waiting.State.Party[0].Bp=100;
        waiting.State.Battle!.Enemies[0].Hp=waiting.State.Battle.Enemies[0].MaxHp=60000;waiting.State.Battle.Enemies[0].Bp=100;
        for(var i=0;i<7;i++)Round(waiting);
        Check(waiting.State.Phase==PcPhase.Battle&&!waiting.State.Story!.Saiyan!.FlightSeen&&waiting.State.Story.Saiyan.SourceStage==5,"Flag4 does not use flag3 round arrival");
        foreach(var flag in new[]{3,4,5,-1})
        {
            var late=Fixture(flag);Win(late);for(var i=0;late.StoryNeedsTicks&&i<30;i++){Step(late,x=>x.TickStory());if(late.State.Dialogue is not null)break;}
            Check(late.State.Dialogue?.Script==156,"Nappa source aftermath message");Dialogue(late);Step(late,x=>x.TickStory());
            if(flag==5){Check(late.State.Story!.Saiyan!.Phase==PcSaiyanPhase.VegetaLateBoundary&&late.State.Story.Saiyan.SourceStage==8&&late.State.Battle is null,"Flag5 retains source stage8 Vegeta continuation");continue;}
            var latePages=new List<int>();
            for(var i=0;late.State.Story!.Saiyan!.Phase!=PcSaiyanPhase.VegetaRelocationBoundary&&i<400;i++)
            {
                Check(late.State.Battle is null,"Nappa victory never starts another Nappa");
                if(late.State.Dialogue is not null)Dialogue(late,latePages);else if(late.StoryNeedsTicks)Step(late,x=>x.TickStory());else throw new InvalidOperationException("Lost late Nappa aftermath.");
            }
            Check(latePages.Contains(158),"Every connected victory route reaches negotiation");
            if(flag>=0)Check(latePages.Contains(155)&&latePages.Contains(143)&&latePages.Contains(144)&&latePages.Contains(157)&&!latePages.Contains(149),"Post-victory sensing/late greeting differs from mid-battle greeting");
            else Check(latePages.All(p=>p==158),"Already-present Goku skips arrival replay");
        }
        return [$"Independent late Nappa continuation passes {futures} canonical saved futures and all {flight.Count} pure-source flight matrix/mask frames.",
            "Real rounds trigger flight after three and retained-fight Goku arrival after seven; damage/Ki/cards/RNG/KO slots persist, Goku keeps earned stats, and post-victory flags3/4 use their own greeting before Vegeta negotiation.",
            "Saibaman setup and post-victory results are explicitly assisted fixtures. Vegeta relocation/duels,full scene/audio/frame RNG and the complete independent campaign remain unfinished."];
    }
    private static PcFighter Clone(PcFighter p)=>JsonSerializer.Deserialize<PcFighter>(JsonSerializer.Serialize(p))!;
}
