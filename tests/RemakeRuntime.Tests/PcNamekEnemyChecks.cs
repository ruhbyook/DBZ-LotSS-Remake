using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeCore.Battle;

internal static class PcNamekEnemyChecks
{
    private static PcSession Fixture(PcContent c,int group)
    {
        var g=PcSession.New(c,skipOpening:true);g.State.TestAssisted=true;g.State.Map=9;g.BeginBattle(group);
        g.State.Party=[PcFighter.Create(c.Data,0,0,20),PcFighter.Create(c.Data,10,4,20)];
        foreach(var p in g.State.Party){p.Hp=p.MaxHp=60000;p.Ki=p.MaxKi=1000;p.Bp=10000;p.BattleRage=0;}
        foreach(var e in g.State.Battle!.Enemies){e.Hp=e.MaxHp=60000;e.Ki=e.MaxKi=200;e.Bp=10000;e.Attack=8;e.Defense=8;e.Style=5;e.ActionCursor=2;e.Status=0;e.BattleRage=255;}
        g.State.Hand[0]=new(1,8,0);g.State.AttackRandom=1;return g;
    }
    internal static object Baseline(PcContent c)
    {
        var g=Fixture(c,30);var original=g.State.Battle!.Enemies.Select(e=>e.Id).ToArray();
        g.CommitRound([new(0,0,0,0)]);
        var actions=g.State.Battle!.Events.Where(e=>e.EnemyActor).Select(e=>new{Id=original[e.Actor],e.Action,e.Kind}).ToArray();
        if(!original.Contains(18)||!original.Contains(21)||actions.Length==0||actions.Any(e=>e.Action!=0))throw new Exception("Pre-change Slug/Bun physical-only reproduction differs.");
        return new{Passed=true,BeforeChange=true,Group=30,Actions=actions,MissingKiActionsReproduced=true,AssistedFixture=true,OriginalCpuExecuted=false,PlayerFilesTouched=false,GameWindowOpened=false,AudioDeviceOpened=false};
    }

    internal static object Run(PcContent c,byte[] rom)
    {
        int[] ids=[2,4,52,5,7,8,18,19,20,21,22,23,26,28,32,35,36,103];var assertions=0;var ai=0;var copies=0;var rounds=0;var futures=0;var guards=0;var animations=0;
        void Check(bool ok,string why){assertions++;if(!ok)throw new Exception(why);}
        void Step(PcSession g,Action<PcSession> action)
        {var save=g.Save();var other=PcSession.Restore(c,save);Check(save==other.Save(),"Native enemy canonical save");action(g);action(other);Check(g.Save()==other.Save(),"Native enemy saved next action");_=PcSession.Restore(c,g.Save());futures++;}
        foreach(var id in ids)
        {
            Check(PcEnemyActions.Supports(id),"Missing native enemy resolver "+id);
            foreach(byte attack in new byte[]{1,6,8})foreach(var ki in new[]{0,5,9,10,200})foreach(byte mode in new byte[]{0,5})foreach(byte cursor in new byte[]{0,5})foreach(byte latch in new byte[]{0,1})foreach(var hp in id==7?new[]{49,50,305,306}:new[]{300})
            {
                var a=c.Data.CreateActor(id);a.CurrentHp=hp;a.MaxHp=60000;a.CurrentKi=ki;a.CardAttack=attack;a.Mode=mode;a.ActionCursor=cursor;byte once=0;
                var native=PcEnemyActions.ResolveWithState(c.Data,a,latch,ref once,0);var original=PcReferenceCombat.EnemyAction(rom,id,attack,mode,hp,ki,cursor,latch,maxHp:60000);
                Check((native.ActionId,native.Metadata,native.Scale,a.ActionCursor,a.Control,once)==(original.Action,original.Metadata,original.Scale,original.Cursor,original.Control,original.OnceFlags),$"Native enemy{id} differs at atk{attack}/ki{ki}/mode{mode}/cursor{cursor}/latch{latch}/hp{hp}: {native} vs {original}");ai++;
            }
        }
        foreach(var kind in new[]{0,1,2,3,4,5})foreach(var power in new[]{1,1001,0xFFFFFF})
        {
            var actor=c.Data.CreateActor(5);actor.FavoriteCardStyle=6;actor.Defense=actor.DefenseScale=31;
            var players=new[]{c.Data.CreateActor(0,0,20),c.Data.CreateActor(10,3,20),c.Data.CreateActor(9,1,20)};
            for(var i=0;i<3;i++){players[i].CurrentHp=300;players[i].MaxHp=900+i;players[i].BaseBattlePower=power+i;players[i].EffectiveBattlePower=0xFFFFFF;}
            players[0].CurrentHp=500;
            if(kind==1)players[2].CurrentHp=500;
            if(kind==2){players[0].CardId=0x54;players[1].CardId=0x61;players[2].CardId=16;}
            if(kind==3)players[0].SlotFlags=0;
            if(kind==4)players[0].CardId=35;
            if(kind==5)players[0].CardId=74;
            var expected=PcEnemyCopyReference.Apply(rom,actor,players);var index=PcEnemyCopy.Apply(actor,players);
            Check((index,actor.CardId,actor.CurrentHp,actor.MaxHp,actor.CurrentKi,actor.MaxKi,actor.BaseBattlePower,actor.Level,actor.Defense,actor.FavoriteCardStyle,actor.SlotFlags)==(expected.Index,expected.Id,expected.Hp,expected.MaxHp,expected.Ki,expected.MaxKi,expected.Bp,expected.Level,expected.Defense,expected.Favorite,expected.Flags),"Copy matches original highest-current-HP,last-tie,excluded/sparse,giant and24-bit body fields");copies++;
        }
        Console.WriteLine($"PASS {ai} source AI cases and {copies} source Copy cases;checking actual native rounds.");
        var actions=new HashSet<int>();var ordinaryRewards=0;PcSession? copied=null;
        foreach(var id in ids)
        {
            var group=c.Data.Encounters.First(e=>e.Slots.Contains(id)).Id;var g=Fixture(c,group);var originalIds=g.State.Battle!.Enemies.Select(e=>e.Id).ToArray();
            if(id==7)g.State.Battle.Enemies.First(e=>e.Id==7).Hp=305;
            Step(g,x=>x.CommitRound([new(0,0,0,0)]));rounds++;
            var b=g.State.Battle!;var actorIndex=Array.IndexOf(originalIds,id);Check(b.Events.Any(e=>e.EnemyActor&&e.Actor==actorIndex&&e.Action!=0),"Actual native enemy round must use its restored Ki action: "+id);
            foreach(var ev in b.Events.Where(e=>e.EnemyActor))actions.Add(ev.Action);
            if(id==5)
            {
                var at=b.Events.FindIndex(e=>e.Kind==PcBattleEventKind.Copy);Check(at>=0,"Actual Imite round produces Copy");var ev=b.Events[at];
                var before=b.Hud!.Frames[at];var after=b.Hud.Frames[at+1];var source=before.Party[ev.Target];
                var max=before.Party.Where(p=>p.Hp>0).Max(p=>p.Hp);Check(source.Hp==max&&after.Enemies[ev.Actor].Id==source.Id&&after.Enemies[ev.Actor].MaxHp==source.MaxHp&&after.Enemies[ev.Actor].Bp==source.Bp-(source.Bp>>2)&&after.Enemies[ev.Actor].Ki==0,"Copy HUD follows selected physical source and applied body,without Ki refund");
                Check(b.Enemies[ev.Actor].CopyOrigin==5&&g.State.EnemyCardIdentities[b.Enemies[ev.Actor].FormationSlot]==5,"Copy retains original Imite formation/reward identity");copied=g;
                var reward=(int)typeof(PcSession).GetMethod("OrdinaryReward",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static)!.Invoke(null,[c.Data,g.State,b])!;
                Check(reward==originalIds.Sum(i=>c.Data.Actor(i).Experience),"Copied body does not replace Imite's XP reward");ordinaryRewards++;
            }
            while(b.EventCursor<b.Events.Count)
            {
                if(b.Events[b.EventCursor].Action is 16 or 64)
                {
                    Step(g,x=>x.BeginBattlePresentation());_=PcBattleRenderer.Render(g);
                    Step(g,x=>{for(var t=0;t<3;t++)x.TickBattlePresentation();});_=PcBattleRenderer.Render(g);animations++;
                    while(g.BattlePresentationActive)g.TickBattlePresentation();_=PcSession.Restore(c,g.Save());
                }
                else Step(g,x=>x.AdvanceEvent());
            }
            Check(g.State.Phase is PcPhase.Battle or PcPhase.Victory,"Native ordinary encounter retains live owner");
            if(id==5&&g.State.Phase==PcPhase.Battle)
            {g.State.Hand[0]=new(1,8,0);Step(g,x=>x.CommitRound([new(0,0,0,0)]));rounds++;Check(g.State.Battle!.Events.All(e=>e.Action!=64),"Copied body continues next round with depleted Ki,without repeating Copy");}
        }
        Check(actions.Contains(64)&&actions.Contains(16)&&actions.Contains(13)&&actions.Contains(31)&&actions.Contains(26),"Native rounds cover Copy,Split Form,self-destruct,paralyze beam andparalysis");
        if(copied is null)throw new Exception("Missing copied native continuation");
        foreach(var kind in new[]{0,1,2})
        {
            var state=JsonSerializer.Deserialize<PcSave>(copied.Save())!;
            var body=state.Battle!.Enemies.Single(e=>e.CopyOrigin is not null);
            if(kind==0)body.CopyOrigin=3;
            if(kind==1)state.EnemyCardIdentities[body.FormationSlot]=3;
            if(kind==2)body.BattleRage=null;
            try{PcSession.Restore(c,JsonSerializer.Serialize(state));throw new Exception("Invalid Copy origin accepted");}catch(InvalidDataException){guards++;}
        }
        var namekCopy=Fixture(c,15);namekCopy.State.Party[0]=PcFighter.Create(c.Data,35);namekCopy.State.Party[0].Curve=8;namekCopy.State.Party[0].Hp=namekCopy.State.Party[0].MaxHp=65000;namekCopy.State.Party[0].Bp=10000;namekCopy.State.Hand[0]=new(1,8,0);
        var imite=namekCopy.State.Battle!.Enemies.Single(e=>e.Id==5);var imiteLevel=imite.Level;
        Step(namekCopy,x=>x.CommitRound([new(0,0,0,0)]));rounds++;
        var copiedNpc=namekCopy.State.Battle!.Enemies.Single(e=>e.FormationSlot==imite.FormationSlot);
        Check(copiedNpc.Id==35&&copiedNpc.Level==imiteLevel&&copiedNpc.ToRecord(c.Data).Level==imiteLevel,"Copy of a preset Namekian body retains Imite level on next-round materialization");
        var explicitFlags=PcFighter.Create(c.Data,16,1,20);explicitFlags.BodyFlags=64;explicitFlags.CopyOrigin=5;Check(explicitFlags.ToRecord(c.Data).SlotFlags==64,"Explicit copied giant flags remain physical,not inferred from artwork identity");
        var inferred=PcFighter.Create(c.Data,16,1,20);Check((inferred.ToRecord(c.Data).SlotFlags&2)!=0,"Legacy giant without physical flags retains inferred giant marker");
        return new{Passed=true,Assertions=assertions,EnemyIdentities=ids,SourceAiCases=ai,SourceCopyCases=copies,NativeRounds=rounds,ExactSavedFutures=futures,NativeMovieSamples=animations,OriginalRewardChecks=ordinaryRewards,MalformedCopySavesRejected=guards,Actions=actions.Order().ToArray(),OriginalCpuExecuted=false,RuntimeRomRequired=false,PlayerFilesTouched=false,GameWindowOpened=false,AudioDeviceOpened=false,AssistedFixtures=true,HumanKiSessionsUsed=0,FullCampaignComplete=false};
    }
}
