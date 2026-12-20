using System.Text.Json;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

internal static class PcLateVegetaChecks
{
    internal static string[] Run(PcContent content,byte[] rom)
    {
        var data=content.Data;var futures=0;var source=new OriginalEffectData(rom);
        void Check(bool value,string name){if(!value)throw new InvalidOperationException(name);}
        void Step(PcSession g,Action<PcSession> action)
        {var saved=g.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Late Vegeta canonical save");action(g);action(copy);Check(copy.Save()==g.Save(),"Late Vegeta saved future");futures++;}
        void Reject(PcSession g,Action<PcSave> mutation,string name)
        {var s=JsonSerializer.Deserialize<PcSave>(g.Save())!;mutation(s);try{PcSession.Restore(content,JsonSerializer.Serialize(s));}catch(Exception e)when(e is InvalidDataException or InvalidOperationException or ArgumentException){return;}throw new InvalidOperationException("Accepted "+name);}
        void Bytes(int address,string hex)
        {var expected=Convert.FromHexString(hex);for(var i=0;i<expected.Length;i++)Check(source.ReadByte(address+i)==expected[i],$"Late Vegeta source bytes {address+i:X6}");}
        Check(source.ReadWord(0x03DDC3)==0xE00A,"Stage8 selects E00A");
        Bytes(0x03E00A,"AD400CC903B0016B");
        Check(Enumerable.Range(0,7).Select(i=>(int)source.ReadWord(0x03E01D+i*2)).SequenceEqual(new[]{0xE02B,0xE05F,0xDE7A,0xDE9D,0xDEC8,0xDEF2,0xE06B}),"Actual stage8 sequence skips Nappa flight and greeting");
        Bytes(0x03E042,"A0930022AC8900");
        Bytes(0x03E06B,"226CDF03A9808D24008DD401A98422A18504ADD3018DD501A9098D6116A9018DDA01A9808DFA156B");
        Bytes(0x06D396,"13611608111500A0D301059E00");
        Bytes(0x03E22E,"2219E4032214E50322FDEF03A00000982261E403A9018DBB01");
        PcSession Fixture()
        {
            var g=PcSession.New(content,skipOpening:true);g.State.Map=5;g.State.X=1312;g.State.Y=1178;g.State.WorldPlayerGroup=2;
            g.State.Party=[PcFighter.Create(data,9,1,9),PcFighter.Create(data,1,2,8)];
            g.State.StoredParty=g.State.Party.Select(Clone).ToList();var earned=PcFighter.Create(data,57,0,9);earned.Hp=3;earned.Ki=1;earned.Experience+=73;g.State.StoredParty.Add(earned);
            foreach(var q in new[]{5,7,9,10,16,17,18,19,25,26,27,28,208})g.State.StoryFlags.Add($"quest:{q}");
            g.State.Story=new(){Stage=PcStoryStage.SaiyanCampaign,Saiyan=new(){Phase=PcSaiyanPhase.VegetaLateBoundary,SourceStage=8}};
            Step(g,x=>x.TickStory());Check(g.State.Battle?.Encounter==21&&g.State.Story.Saiyan.Phase==PcSaiyanPhase.VegetaLateBattle,"Flag5 enters actual preliminary Vegeta encounter");
            var p=g.State.Party[0];p.Hp=p.MaxHp=60000;p.Bp=100;p.Ki=p.MaxKi=80;g.State.Party[1].Hp=0;
            var v=g.State.Battle!.Enemies[0];v.Hp=v.MaxHp=60000;v.Bp=100;v.Ki=v.MaxKi=100;
            return g;
        }
        void Round(PcSession g)
        {
            g.State.Hand[0]=new(1,8,0);var v=g.State.Battle!.Enemies[0];v.Attack=1;v.Defense=8;v.Style=0;
            Step(g,x=>x.CommitRound([new(0,0,0,x.BattleOrderTargets(0,0,0).First())]));var count=g.State.Battle!.Events.Count;Check(count>0,"Actual late Vegeta round emits attacks");
            for(var i=0;i<count;i++){Check(g.State.Phase==PcPhase.Battle,"Late arrival waits for final attack event");Step(g,x=>x.AdvanceEvent());}
        }
        string Economy(PcSession g)=>JsonSerializer.Serialize(new{g.State.Hand,g.State.EnemyCardIdentities,g.State.Inventory,g.State.Zeni,g.State.AttackRandom,g.State.DefenseRandom});
        var game=Fixture();Round(game);Round(game);
        Check(game.State.Story!.Saiyan!.Phase==PcSaiyanPhase.VegetaLateBattle&&game.State.Battle!.Round==3,"First two rounds retain Vegeta without arrival");Round(game);
        var owner=game.State.Story.Saiyan;
        Check(owner.Phase==PcSaiyanPhase.VegetaLateArrival&&owner.SourceStage==8&&owner.SuspendedBattle?.Round==4&&game.State.Battle is null&&game.State.Dialogue?.Script==0x93,"Third completed round starts the distinct Goku sensing sequence");
        var retained=JsonSerializer.Serialize(owner.SuspendedBattle);var economy=Economy(game);var before=game.State.Party.Select(Clone).ToList();var earned=Clone(game.State.StoredParty.Single(p=>p.Curve==0));
        Reject(game,s=>s.Story!.Scene=null,"missing approach scene");
        Reject(game,s=>s.Story!.Saiyan!.SuspendedBattle=null,"missing preliminary fight");
        Reject(game,s=>s.Story!.Saiyan!.SuspendedBattle!.Round=3,"early arrival");
        Reject(game,s=>s.Story!.Saiyan!.SuspendedBattle!.Enemies[0].Hp=0,"defeated arrival foe");
        Reject(game,s=>s.Story!.Saiyan!.SuspendedBattle!.Enemies[0].FormationSlot=4,"foreign enemy card");
        Reject(game,s=>s.Story!.Saiyan!.SuspendedBattle!.RewardsGranted=true,"rewarded preliminary encounter");
        Reject(game,s=>s.Story!.Saiyan!.SuspendedBattle!.EventCursor--,"unconsumed attack event");
        Reject(game,s=>s.Story!.Saiyan!.SourceStage=6,"Nappa source stage");
        Reject(game,s=>s.StoryFlags.Remove("quest:5"),"missing late route flag");
        Reject(game,s=>s.Story!.Scene!.Step=6,"Nappa greeting in Vegeta arrival");
        Reject(game,s=>s.Dialogue!.Script=0x8E,"wrong sensing message");
        Reject(game,s=>s.StoryFlags.Add("goku:earth-arrival"),"already-arrived Goku");
        var pages=new List<int>();var approach=0;var rasters=new HashSet<string>();
        for(var i=0;game.State.Story.Saiyan.Phase!=PcSaiyanPhase.VegetaLateReturn&&i<400;i++)
        {
            if(game.State.Dialogue is {} d){pages.Add(d.Script);Step(game,x=>x.AdvanceDialogue());}
            else{if(game.State.Story.Scene!.Step==1)approach++;Step(game,x=>x.TickStory());}
            if(game.State.Story.Scene is {} scene){Check(retained==JsonSerializer.Serialize(owner.SuspendedBattle),"Arrival retains exact preliminary battle");if(scene.Step==1&&scene.Frames%21==0)rasters.Add(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(PcEarlyStoryRenderer.Render(game))));}
        }
        Check(owner.Phase==PcSaiyanPhase.VegetaLateReturn&&game.State.Dialogue is null&&game.State.Story.Scene is null,"Son dialogue queues source field exit without extra greeting");
        Check(pages.Contains(0x93)&&pages.Contains(0x8F)&&pages.Contains(0x90)&&pages.All(p=>p is 0x93 or 0x8F or 0x90),"Distinct exact late Vegeta message sequence");
        Check(approach==data.EarthParty.ApproachFrames.Length&&rasters.Count>=3,"Existing independent approach animation is reused");
        Check(economy==Economy(game)&&JsonSerializer.Serialize(game.State.Party.Take(2))==JsonSerializer.Serialize(before)&&JsonSerializer.Serialize(game.State.Party[2])==JsonSerializer.Serialize(earned),"Approach does not heal,spend cards,draw RNG or remove KO slots");
        Reject(game,s=>s.Story!.Saiyan!.SuspendedBattle=null,"missing field-exit context");
        Step(game,x=>x.TickStory());
        Check(owner.Phase==PcSaiyanPhase.VegetaNegotiation&&owner.SourceStage==9&&owner.SuspendedBattle is null&&game.State.Battle is null&&game.State.Dialogue?.Script==0x9E,"Stage9 scripted exit enters negotiation");
        Check(game.State.Party.Count==2&&game.State.Party[0].Experience==before[0].Experience&&game.State.Party[0].Hp==before[0].Hp&&game.State.StoredParty.Single(p=>p.Curve==2).Hp==0&&game.State.Party[1].Hp==3&&game.State.Party[1].Ki==1&&economy==Economy(game),"Scripted exit grants no XP and retains damage,KO storage,Goku and economy");
        void Relocate(PcSession g)
        {
            while(g.State.Dialogue is not null)Step(g,x=>x.AdvanceDialogue());Step(g,x=>x.TickStory());
            Check(g.State.Story!.Saiyan!.Phase==PcSaiyanPhase.VegetaRelocation&&g.State.Party.Single().Curve==0&&g.State.Party[0].Hp==3&&g.State.Party[0].Ki==1,"Late route connects earned Goku relocation");
            for(var i=0;g.State.Story.Saiyan.Phase==PcSaiyanPhase.VegetaRelocation&&i<600;i++)g.TickStory();
            Check(g.State.Dialogue?.Script==0xA1,"Late route reaches solo challenge");
            while(g.State.Dialogue is not null)Step(g,x=>x.AdvanceDialogue());
            Check(g.State.Story.Saiyan.Phase==PcSaiyanPhase.VegetaSoloBattle&&g.State.Story.Saiyan.SourceStage==10&&g.State.Battle?.Encounter==21,"Late route enters fresh solo Vegeta battle");
        }
        Relocate(game);
        var early=Fixture();var xp=early.State.Party[0].Experience;early.State.Battle!.Enemies[0].Hp=0;early.State.Phase=PcPhase.Victory;Step(early,x=>PcBattleDropChecks.FinishVictory(x));
        Check(early.State.Story!.Saiyan!.SourceStage==8&&early.State.Dialogue?.Script==0x9E&&early.State.Party.All(p=>p.Curve!=0)&&early.State.Party[0].Experience==xp+1300,"An assisted early victory grants source XP and skips timed arrival");Relocate(early);
        var lost=Fixture();lost.State.Party[0].Hp=0;lost.State.Phase=PcPhase.Defeat;Step(lost,x=>x.AdvanceEvent());
        Check(lost.State.Phase==PcPhase.Defeat&&!lost.StoryNeedsTicks&&lost.State.Party.All(p=>p.Curve!=0),"Actual defeat is not turned into a win or early arrival");
        return [$"Independent late Vegeta route passes {futures} canonical saved futures: actual three-round arrival,exact sensing/approach/son sequence,no-XP stage9 exit and both relocation routes.",
            "IDA-checked stage8 dispatch,threshold,script and exit bytes match the development ROM. Damage/Ki/cards/RNG,KO storage and earned Goku survive;early-win XP and defeat remain distinct. No CPU or player files used.",
            "Fixtures use synthetic stats and an assisted early victory. Full Vegeta victory cinematic,Gohan support/rage,Spirit Bomb,presentation/audio and complete independent campaign remain unfinished."];
    }
    private static PcFighter Clone(PcFighter p)=>JsonSerializer.Deserialize<PcFighter>(JsonSerializer.Serialize(p))!;
}
