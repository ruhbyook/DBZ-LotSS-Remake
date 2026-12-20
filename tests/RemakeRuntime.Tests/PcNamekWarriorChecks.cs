using System.Text.Json;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
internal static class PcNamekWarriorChecks
{
    internal static PcSession Field(PcContent content,string fixture,int npc=60,bool repeat=false)
    {
        var g=PcSession.Restore(content,File.ReadAllText(fixture));g.State.TestAssisted=true;
        g.State.Map=9;g.State.RoomDoor=null;g.State.Flying=false;g.State.NamekField=null;g.State.CaveProgress=null;g.State.CaveBoulder=null;
        g.State.Party.RemoveAll(p=>p.Curve==11); // Declared assisted no-rescued-child fixture.
        foreach(var flag in new[]{4,5,27,28,30})g.State.StoryFlags.Remove($"quest:{flag}");if(repeat)g.State.StoryFlags.Add("quest:4");
        var actor=content.Data.Map(9).Npcs.Single(n=>n.Id==npc);g.State.X=actor.X+(npc==61?7:0);g.State.Y=actor.Y+8;g.State.Facing=1;
        return PcSession.Restore(content,g.Save());
    }
    internal static object Baseline(PcContent content,byte[] rom,string fixture)
    {
        var g=Field(content,fixture);var before=File.ReadAllText(fixture);g.Talk();var message=g.State.Dialogue?.Script;var pages=0;
        while(g.State.Dialogue is not null&&pages++<12)g.AdvanceDialogue();
        var s=new OriginalEffectData(rom);var script=Convert.FromHexString("0C1E0C1B13410C2013A20E201126044CD51A410C1AA20E01");
        if(s.ReadWord(0x06D109+20*2)!=0xD53B||!Enumerable.Range(0,script.Length).All(i=>s.ReadByte(0x06D53B+i)==script[i]))throw new InvalidDataException("Original warrior script changed.");
        if(File.ReadAllText(fixture)!=before)throw new InvalidDataException("Source checkpoint changed.");
        return new{Passed=g.State.Battle?.Encounter==38,Baseline=true,FirstMessage=message,OriginalEncounter=38,OriginalForcedRun=true,OriginalEntryFlags=new[]{30,27},NativePending=g.State.PendingFieldScript,NativeStory=g.State.Story?.Stage,NativeEncounter=g.State.Battle?.Encounter,Pages=pages,AssistedFixture=true,OriginalCpuExecuted=false,PlayerFilesTouched=false};
    }
    internal static object Run(PcContent content,byte[] rom,string fixture,string report)
    {
        var checks=0;var futures=0;var battles=0;var retreats=0;var terminalLosses=0;var rounds=0;var guards=0;var recovery=0;
        void Check(bool ok,string why){checks++;if(!ok)throw new InvalidOperationException(why);}
        var seed=File.ReadAllText(fixture);var source=new OriginalEffectData(rom);var script=Convert.FromHexString("0C1E0C1B13410C2013A20E201126044CD51A410C1AA20E01");
        Check(source.ReadWord(0x06D109+20*2)==0xD53B,"Source warrior entry root");foreach(var i in Enumerable.Range(0,script.Length))Check(source.ReadByte(0x06D53B+i)==script[i],"Full source warrior battle/return script");
        void Step(PcSession g,Action<PcSession> action,bool raster=false)
        {
            var save=g.Save();var copy=PcSession.Restore(content,save);Check(copy.Save()==save,"Warrior canonical save");action(g);action(copy);Check(g.Save()==copy.Save(),"Warrior exact saved action");Check(PcSession.Restore(content,g.Save()).Save()==g.Save(),"Warrior canonical action result");futures++;
            if(raster)Check((g.State.Battle is null?PcFieldRenderer.Render(g):PcBattleRenderer.Render(g)).AsSpan().SequenceEqual(g.State.Battle is null?PcFieldRenderer.Render(copy):PcBattleRenderer.Render(copy)),"Warrior saved raster");
        }
        void Reject(PcSession g,Action<PcSave> edit)
        {var state=JsonSerializer.Deserialize<PcSave>(g.Save())!;edit(state);try{PcSession.Restore(content,JsonSerializer.Serialize(state));}catch(InvalidDataException){guards++;return;}throw new InvalidOperationException("Malformed warrior owner accepted");}
        void Talk(PcSession g)
        {
            var repeated=g.QuestFlag(4);Step(g,x=>x.Talk());if(!repeated)Check(g.State.Dialogue?.Script==191,"First warrior warning retained");
            var pages=0;while(g.State.Dialogue is not null){Check(++pages<10,"Warrior warning finishes");Step(g,x=>x.AdvanceDialogue());}
            Check(g.NamekWarriorBattleActive&&g.State.Battle?.Encounter==38&&g.State.PendingFieldScript is null,"Message event23 starts actual warrior encounter26hex");
            Check(g.QuestFlag(4)&&g.QuestFlag(27)&&g.QuestFlag(30)&&!g.QuestFlag(5)&&!g.QuestFlag(28),"Original entry flags applied before combat without a fake rescue/fusion");battles++;
            var rendered=PcBattleRenderer.Render(g);var art=content.Pixels(content.Data.BattleArtwork!.Backgrounds[4]);
            Check(rendered.AsSpan(128*4,4).SequenceEqual(art.AsSpan((PcBattleRenderer.FirstRow*256+128)*4,4)),"Original forced background04 appears in native battle");
        }
        void Drain(PcSession g)
        {var frames=0;while(g.State.Battle is{} b&&b.EventCursor<b.Events.Count){Check(++frames<10000,"Warrior battle playback terminates");Step(g,x=>{if(x.BattlePresentationActive)x.TickBattlePresentation();else x.AdvanceEvent();});}}
        string Resources(PcSession g)=>JsonSerializer.Serialize(new{Party=g.State.Party.Select(p=>new{p.Id,p.Curve,p.Level,p.Hp,p.Ki,p.Bp,p.MaxHp,p.MaxKi,p.Experience}),g.State.Zeni,Inventory=g.State.Inventory.Select(i=>i.Id)});
        foreach(var npc in new[]{60,61})foreach(var repeat in new[]{false,true})
        {
            var g=Field(content,fixture,npc,repeat);Talk(g);var owner=g.State.Story!.Warriors!;
            Check(owner.Npc==npc,"Actual first matching warrior retained");
            Reject(g,s=>s.Story!.Warriors!.Npc=59);Reject(g,s=>s.Story!.Warriors!.OriginY++);Reject(g,s=>s.Story!.Warriors!.Facing=0);
            Reject(g,s=>s.StoryFlags.Remove("quest:27"));Reject(g,s=>s.StoryFlags.Remove("quest:30"));Reject(g,s=>s.Story!.Stage=PcStoryStage.NamekCui);
            Reject(g,s=>s.Story!.HealingTank=new());Reject(g,s=>s.Battle!.Encounter=36);Reject(g,s=>s.RoomDoor=24);
            var resource=Resources(g);var a=g.State.AttackRandom;var d=g.State.DefenseRandom;var flags=g.State.StoryFlags.ToHashSet();var position=(g.State.X,g.State.Y,g.State.Facing);
            Check(g.CanAttemptRun&&g.CanOpenCharacterTools,"Warrior battle exposes Run and PC testing controls");Step(g,x=>Check(x.TryRun(),"Source control20 forces retreat without a roll"),true);
            Check(g.State.Story is null&&g.State.Battle is null&&g.State.Phase==PcPhase.Field&&g.State.AttackRandom==a&&g.State.DefenseRandom==d,"Retreat clears owner and preserves RNG");
            Check(Resources(g)==resource&&flags.SetEquals(g.State.StoryFlags)&&position==(g.State.X,g.State.Y,g.State.Facing),"Retreat preserves XP/resources,entry flags and location");retreats++;
            Talk(g);Step(g,x=>x.TryRun());retreats++;
        }
        // A21C checks required Gohan, then both original warriors. A first
        // warrior KO is source loss81, before the opponent-victory counter.
        foreach(var npc in new[]{60,61})foreach(var targetIdentity in new[]{35,36})
        {
            var g=Field(content,fixture,npc);Talk(g);g.State.Party[0].Bp=0xFFFFFF;
            var selected=g.State.Battle!.Enemies.FindIndex(enemy=>enemy.Id==targetIdentity);
            Check(selected>=0,"Actual scenario26hex has both source warrior identities");
            g.State.Battle.Enemies[selected].Hp=1;
            var xp=g.State.Party.Select(player=>player.Experience).ToArray();
            var flags=g.State.StoryFlags.ToHashSet();var stock=g.State.Inventory.ToArray();var zeni=g.State.Zeni;
            var count=0;
            while(g.State.Phase==PcPhase.Battle)
            {
                Check(++count<=10,"Bounded real first-warrior KO component");g.State.Hand[0]=new(8,8,1);
                Step(g,x=>x.CommitRound(new[]{new PcOrder(0,0,0,selected)}));rounds++;Drain(g);
            }
            Check(g.State.Battle.Enemies[selected].Hp==0&&g.State.Battle.Enemies[1-selected].Hp>0,
                "Only the chosen source warrior fell");
            Check(g.State.Phase==PcPhase.Defeat&&g.NamekWarriorBattleActive&&g.State.Party[0].Hp>0,
                "First warrior KO retains source loss81 with a living Gohan");
            var ended=g.Save();try{g.CompleteVictory();throw new Exception("Warrior loss accepted victory.");}catch(InvalidOperationException){}
            Check(g.Save()==ended&&g.State.Party.Select(player=>player.Experience).SequenceEqual(xp)&&
                flags.SetEquals(g.State.StoryFlags)&&g.State.Inventory.SequenceEqual(stock)&&g.State.Zeni==zeni,
                "Source loss grants no XP, stock, money or quest reward");terminalLosses++;
        }
        var required=Field(content,fixture);Talk(required);
        var gohan=required.State.Party.FindIndex(player=>
            (DbzLotss.RemakeCore.Battle.Power.CardBattlePower.GetOriginalCardAttribute((byte)player.Id)&127)==9);
        Check(gohan>=0&&required.State.Party.Where((player,index)=>index!=gohan).Any(player=>player.Hp>0),
            "Required-Gohan control retains another living fighter");
        required.State.Party[gohan].Hp=0;var other=required.PlanningPlayers.First();
        var requiredBefore=required.Save();
        Step(required,x=>x.CommitRound(new[]{new PcOrder(other,0,0,0)}));
        Check(required.State.Phase==PcPhase.Defeat&&required.State.Battle!.Events.Count==0&&
            required.State.Party[other].Hp>0,"Required Gohan KO ends warrior combat before another action");
        var unchanged=PcSession.Restore(content,requiredBefore);
        Check(required.State.AttackRandom==unchanged.State.AttackRandom&&
            required.State.DefenseRandom==unchanged.State.DefenseRandom&&required.State.Hand.SequenceEqual(unchanged.State.Hand),
            "Already-lost warrior entry consumes no card or RNG");terminalLosses++;

        var live=Field(content,fixture);Talk(live);
        foreach(var player in live.State.Party)player.Hp=player.MaxHp=60000;
        foreach(var enemy in live.State.Battle!.Enemies)enemy.Hp=enemy.MaxHp=60000;
        live.State.Hand[0]=new(1,8,1);var liveRound=live.State.Battle.Round;
        Step(live,x=>x.CommitRound(new[]{new PcOrder(0,0,0,0)}));rounds++;Drain(live);
        Check(live.State.Phase==PcPhase.Battle&&live.State.Battle!.Round==liveRound+1&&
            live.State.Battle.Enemies.All(enemy=>enemy.Hp>0)&&live.State.Party[0].Hp>0,
            "Both source warriors and Gohan ready permit an ordinary real round");
        var lost=Field(content,fixture);Talk(lost);foreach(var p in lost.State.Party)p.Hp=0;Step(lost,x=>x.CommitRound(Array.Empty<PcOrder>()));Check(lost.State.Phase==PcPhase.Defeat&&lost.NamekWarriorBattleActive,"Actual lost warrior battle retains ordinary defeat");
        // Old pending20 saves recover only at the authenticated nearby NPC.
        foreach(var npc in new[]{60,61})
        {
            var old=Field(content,fixture,npc,true);old.State.PendingFieldScript=20;var text=old.Save();var recovered=PcSession.Restore(content,text);
            Check(recovered.NamekWarriorBattleActive&&recovered.State.Battle!.Encounter==38,"Exact old pending warrior request recovers");var saved=recovered.Save();Check(PcSession.Restore(content,saved).Save()==saved,"Recovered warrior save does not repeat battle initialization");recovery++;
            if(npc==60)File.WriteAllText(Path.Combine(Path.GetDirectoryName(report)!,"namek13524-pending.pcsave.json"),text);
        }
        var remote=Field(content,fixture,60,true);remote.State.X=32;remote.State.Y=168;remote.State.PendingFieldScript=20;var untouched=PcSession.Restore(content,remote.Save());Check(untouched.State.PendingFieldScript==20&&untouched.State.Story is null,"Remote unsupported pending request does not invent combat");
        var rescued=Field(content,fixture);rescued.State.StoryFlags.Add("quest:5");Step(rescued,x=>x.Talk());var pages2=0;while(rescued.State.Story is null&&rescued.State.Dialogue is not null){Check(++pages2<12,"Rescued village conversation terminates");Step(rescued,x=>x.AdvanceDialogue());}
        Check(rescued.State.Story?.Stage==PcStoryStage.NamekSurvivors&&!rescued.NamekWarriorBattleActive,"Rescued-child route keeps the existing card/recruitment service");
        Check(File.ReadAllText(fixture)==seed,"Read-only later checkpoint preserved");
        return new{Passed=true,Checks=checks,WarriorBattles=battles,ForcedRetreats=retreats,NativeVictories=0,SourceTerminalLosses=terminalLosses,ActualRounds=rounds,ExactSavedFutures=futures,MalformedStatesRejected=guards,OldRequestsRecovered=recovery,AssistedFixtures=true,OriginalCpuExecuted=false,RuntimeRomAccessed=false,PlayerFilesTouched=false,AudioDeviceOpened=false,GameWindowOpened=false,HumanKiSessionsUsed=0,FullCampaignComplete=false};
    }

}
