using System.Text.Json;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakePc;
internal sealed partial class PcGameHost
{
    private static object VerifyNappaStory(PcContent content,string output)
    {
        var routes=0;var savedStages=0;var guards=0;var repaired=0;
        void Check(bool ok,string why){if(!ok)throw new InvalidDataException(why);}
        void Canonical(PcSession g){var s=g.Save();Check(PcSession.Restore(content,s).Save()==s,"Saiyan handoff changed on reload.");savedStages++;}
        void Dialogue(PcSession g){for(var i=0;g.State.Dialogue is not null&&i<40;i++)g.AdvanceDialogue();Check(g.State.Dialogue is null,"Saiyan dialogue stuck.");}
        void Drain(PcSession g){while(g.State.Battle is{} b&&b.EventCursor<b.Events.Count)g.AdvanceEvent();}
        PcSession Fixture(int flag,bool alive=true,bool present=true,int encounter=20)
        {
            var g=PcSession.New(content,seed:0x3471,skipOpening:true);g.State.TestAssisted=true;g.State.Map=5;g.State.X=1200;g.State.Y=1200;
            g.State.Party=[PcFighter.Create(content.Data,9,1,9)];if(present)g.State.Party.Add(PcFighter.Create(content.Data,1,2,8));
            if(flag<0)g.State.Party.Insert(0,PcFighter.Create(content.Data,57,0,11));
            foreach(var p in g.State.Party){p.Hp=p.MaxHp=60000;p.Bp=2000000;}
            if(!alive&&present)g.State.Party.Single(p=>p.Curve==2).Hp=0;
            g.State.StoredParty=g.State.Party.Select(p=>JsonSerializer.Deserialize<PcFighter>(JsonSerializer.Serialize(p))!).ToList();
            if(flag>=0){var goku=PcFighter.Create(content.Data,57,0,11);goku.Hp=goku.MaxHp=60000;goku.Bp=2000000;g.State.StoredParty.Add(goku);}
            foreach(var id in new[]{9,10,16,17,18,19,25,26,27,28})g.State.StoryFlags.Add($"quest:{id}");
            if(flag>=0)g.State.StoryFlags.Add($"quest:{flag}");else g.State.StoryFlags.Add("goku:earth-arrival");
            g.State.StoryFlags.Add("chapter:saiyan-earth");g.State.Hand=Enumerable.Range(0,5).Select(_=>new PcCard(8,8,0)).ToList();
            g.BeginBattle(encounter);g.State.Battle!.Enemies[0].Hp=1;
            if(encounter==20)g.State.Story=new(){Stage=PcStoryStage.SaiyanCampaign,Saiyan=new(){Phase=PcSaiyanPhase.NappaBattle,SourceStage=5}};
            return g;
        }
        foreach(var (alive,present,encounter) in new[]{(false,true,20),(true,false,20),(true,true,3)})
        {
            var g=Fixture(-1,alive,present,encounter);g.CommitRound([new(0,0,0,g.BattleOrderTargets(0,0,0).First())]);
            Check(!g.State.Battle!.Events.Any(e=>e.Kind==PcBattleEventKind.NappaSacrifice),"Unrelated/already-dead Piccolo incorrectly repeated sacrifice.");Canonical(g);guards++;
        }
        {
            var g=Fixture(-1);var enemy=g.State.Battle!.Enemies[0];enemy.Hp=enemy.MaxHp=60000;enemy.Bp=100;
            foreach(var p in g.State.Party)p.Bp=100;
            g.CommitRound([new(0,0,0,g.BattleOrderTargets(0,0,0).First())]);
            Check(enemy.Hp>0&&!g.State.Battle.Events.Any(e=>e.Kind==PcBattleEventKind.NappaSacrifice),"Living Nappa triggered sacrifice early.");Canonical(g);guards++;
        }
        foreach(var flag in new[]{-1,3,4,5})
        {
            var g=Fixture(flag);var actor=g.State.Party.FindIndex(p=>p.Curve==2);g.CommitRound([new(actor,0,0,g.BattleOrderTargets(actor,0,0).First())]);
            Check(g.State.Phase==PcPhase.Victory&&g.State.Party.Single(p=>p.Curve==2).Hp==0,"Actual Nappa victory did not kill Piccolo.");Canonical(g);Drain(g);
            var deadXp=g.State.Party.Single(p=>p.Curve==2).Experience;
            g.CompleteVictory();while(g.State.Battle?.RewardReceipt is not null)g.AdvanceEvent();
            Check(!g.State.Party.Any(p=>p.Curve==2)&&g.State.StoredParty.Single(p=>p.Curve==2).Hp==0&&g.State.StoredParty.Single(p=>p.Curve==2).Experience==deadXp,"Piccolo survived, revived or gained Nappa victory XP.");Canonical(g);
            for(var i=0;g.State.Story?.Saiyan?.Phase!=PcSaiyanPhase.VegetaSoloBattle&&i<2200;i++)
            {
                if(g.State.Dialogue is not null)Dialogue(g);else if(g.StoryNeedsTicks)g.TickStory();
                else if(g.State.Story?.Saiyan?.Phase==PcSaiyanPhase.VegetaLateBattle)
                {
                    Check(g.State.Party.All(p=>p.Curve!=2),"Piccolo survived into the late Vegeta battle.");
                    foreach(var p in g.State.Party){p.Hp=p.MaxHp=60000;p.Bp=100;}
                    var opponent=g.State.Battle!.Enemies[0];opponent.Hp=opponent.MaxHp=60000;opponent.Bp=100;
                    g.State.Hand=Enumerable.Range(0,5).Select(_=>new PcCard(1,8,0)).ToList();
                    g.CommitRound([new(0,0,0,g.BattleOrderTargets(0,0,0).First())]);Drain(g);Canonical(g);
                }
                else throw new InvalidDataException("Lost Nappa-to-Vegeta continuation.");
            }
            Check(g.State.Story?.Saiyan?.Phase==PcSaiyanPhase.VegetaSoloBattle&&g.State.Party.Count==1&&g.State.Party[0].Curve==0,"Nappa aftermath failed to enter Goku's Vegeta duel.");Canonical(g);
            var v=g.State.Battle!.Enemies[0];v.Hp=v.MaxHp=60000;v.Bp=100;g.State.Party[0].Bp=100;g.State.Hand=Enumerable.Range(0,5).Select(_=>new PcCard(1,8,0)).ToList();
            g.CommitRound([new(0,0,0,g.BattleOrderTargets(0,0,0).First())]);Drain(g);Check(g.State.Story!.Saiyan!.Phase==PcSaiyanPhase.VegetaSoloReturnBoundary,"First Vegeta round failed to return to survivors.");Canonical(g);
            g.TickStory();Dialogue(g);Check(g.State.SaiyanField?.Phase==PcSaiyanPhase.VegetaRejoinField&&g.State.Party.All(p=>p.Curve!=2),"Piccolo returned with Vegeta survivors.");Canonical(g);
            if(flag==-1)
            {
                var old=JsonSerializer.Deserialize<PcSave>(g.Save())!;var p=old.StoredParty.Single(p=>p.Curve==2);p.Hp=p.MaxHp;
                old.Party.Add(JsonSerializer.Deserialize<PcFighter>(JsonSerializer.Serialize(p))!);old.SaiyanField!.Vegeta!.Survivors.Add(JsonSerializer.Deserialize<PcFighter>(JsonSerializer.Serialize(p))!);
                old.SaiyanField.OriginalOrder=[..old.SaiyanField.OriginalOrder,2];old.StoryFlags.Remove("nappa:piccolo-sacrificed");
                var legacy=JsonSerializer.Serialize(old);File.WriteAllText(Path.Combine(output,"legacy-survivor.json"),legacy);var copy=PcSession.Restore(content,legacy);
                Check(copy.Save()==g.Save(),"Legacy surviving-Piccolo handoff did not recover exact corrected roster.");Canonical(copy);repaired++;
                File.WriteAllText(Path.Combine(output,"survivor-field.json"),g.Save());
            }
            var npc=g.VisibleNpcs.First();g.State.X=npc.X;g.State.Y=npc.Y+1;g.Move(0,-1);
            Check(g.State.Story?.Saiyan?.Phase==PcSaiyanPhase.VegetaRejoinedBattle&&g.State.Party[0].Curve==0&&g.State.Party.All(p=>p.Curve!=2),"Piccolo reappeared when joining Vegeta.");Canonical(g);routes++;
        }
        return new{Passed=true,ConnectedArrivalRoutes=routes,CanonicalStages=savedStages,UnrelatedOrDeadGuards=guards,LegacySurvivorRepairs=repaired,AssistedSetup=true};
    }
}
