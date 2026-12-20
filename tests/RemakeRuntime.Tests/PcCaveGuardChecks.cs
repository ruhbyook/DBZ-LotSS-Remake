using System.Text.Json;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
internal static class PcCaveGuardChecks
{
    internal static PcSession Fixture(PcContent content)
    {
        var g=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;
        g.State.Map=2;g.State.RoomDoor=null;g.State.X=640;g.State.Y=324;g.State.Facing=1;g.State.WorldPlayerGroup=0;
        g.State.Flying=false;g.State.FieldTravel=null;g.State.StoryFlags.Remove("quest:10");
        return PcSession.Restore(content,g.Save());
    }
    internal static object Baseline(PcContent content,byte[] rom)
    {
        var source=new OriginalEffectData(rom);var bytes=Convert.FromHexString("1B122D056700110E0317D20110100C0A248F0E1A8011101013801187240F0710182D0568001008248F0710101A801101");
        if(source.ReadWord(0x06D109+3*2)!=0xD20B||!bytes.Select((b,i)=>source.ReadByte(0x06D20B+i)==b).All(b=>b))throw new InvalidDataException("Original fake Raditz script changed.");
        var g=Fixture(content);g.Talk();var first=g.State.Dialogue?.Script;var pages=0;
        while(g.State.Dialogue is not null&&pages++<12)g.AdvanceDialogue();
        return new{Passed=g.State.Battle?.Encounter==14,Baseline=true,ExpectedEncounter=14,ExpectedIntro=103,FirstMessage=first,NativePending=g.State.PendingFieldScript,NativeEncounter=g.State.Battle?.Encounter,AssistedFixture=true,OriginalCpuExecuted=false,PlayerFilesTouched=false};
    }
    internal static object Run(PcContent content,byte[] rom,string report)
    {
        var checks=0;var futures=0;var wins=0;var rounds=0;var guards=0;var rasters=0;
        void Check(bool ok,string why){checks++;if(!ok)throw new InvalidOperationException(why);}
        var source=new OriginalEffectData(rom);var baseline=JsonSerializer.Serialize(Baseline(content,rom));Check(baseline.Contains("\"Passed\":true"),"Cave guard baseline now reaches native encounter14");
        Check(content.Data.CaveGuardArt is{Images.Length:3} art&&art.Images.All(a=>a.Length==15),"Three bundled source fade sequences");
        void Step(PcSession g,Action<PcSession> action,bool draw=false)
        {
            var save=g.Save();var copy=PcSession.Restore(content,save);Check(copy.Save()==save,"Cave guard canonical boundary");action(g);action(copy);Check(g.Save()==copy.Save(),"Cave guard exact saved future");Check(PcSession.Restore(content,g.Save()).Save()==g.Save(),"Cave guard canonical result");futures++;
            if(draw){Check((g.State.Battle is null?PcFieldRenderer.Render(g):PcBattleRenderer.Render(g)).AsSpan().SequenceEqual(g.State.Battle is null?PcFieldRenderer.Render(copy):PcBattleRenderer.Render(copy)),"Saved cave guard rendering");rasters++;}
        }
        void Reject(PcSession g,Action<PcSave> edit)
        {var state=JsonSerializer.Deserialize<PcSave>(g.Save())!;edit(state);try{PcSession.Restore(content,JsonSerializer.Serialize(state));}catch(InvalidDataException){guards++;return;}throw new InvalidOperationException("Malformed cave guard owner accepted");}
        void Intro(PcSession g,bool walk)
        {
            if(walk)Step(g,x=>x.Move(0,-1));else Step(g,x=>x.Talk());
            Check(g.State.Story?.CaveGuard?.Phase==PcCaveGuardPhase.Introduction&&g.State.Dialogue?.Script==103&&g.State.PendingFieldScript is null,"Talk and physical contact start original fake Raditz introduction");
            Reject(g,x=>x.Story!.CaveGuard!.OriginY++);Reject(g,x=>x.Story!.CaveGuard!.Facing=0);Reject(g,x=>x.StoryFlags.Add("quest:10"));Reject(g,x=>x.Dialogue!.Script=104);Reject(g,x=>x.Story!.Warriors=new());Reject(g,x=>x.Story!.CaveGuard!.Timer=1);
            var count=0;while(g.State.Dialogue is not null){Check(++count<=8,"Five original introductory pages terminate");Step(g,x=>x.AdvanceDialogue(),count==1);}
            Check(g.CaveGuardBattleActive&&g.State.Battle?.Encounter==14&&!g.QuestFlag(10),"Original encounter0E starts without granting completion flag");
            Reject(g,x=>x.Battle!.Encounter=5);Reject(g,x=>x.Story!.CaveGuard!.Phase=PcCaveGuardPhase.BeforeDisguise);Reject(g,x=>x.Story!.Stage=PcStoryStage.NamekWarriors);
            var img=PcBattleRenderer.Render(g);var bg=content.Pixels(content.Data.BattleArtwork!.Backgrounds[13]);Check(img.AsSpan(128*4,4).SequenceEqual(bg.AsSpan((PcBattleRenderer.FirstRow*256+128)*4,4)),"Original combat background13 selected (planning argument03 is separate)");
            var a=g.State.AttackRandom;var d=g.State.DefenseRandom;Step(g,x=>Check(!x.TryRun(),"Original native12 control40 refuses escape"));Check(g.State.AttackRandom==a&&g.State.DefenseRandom==d&&!g.QuestFlag(10),"Refused Run draws no RNG and does not defeat guard");
        }
        void Drain(PcSession g)
        {for(var i=0;g.State.Battle is{} b&&b.EventCursor<b.Events.Count;i++){Check(i<20000,"Cave guard battle playback bound");if(g.BattlePresentationActive)g.TickBattlePresentation();else g.AdvanceEvent();}}
        foreach(var full in new[]{false,true})
        {
            var g=Fixture(content);if(full)g.State.Inventory=Enumerable.Range(0,24).Select(_=>new PcInventoryItem(1,128)).ToList();Intro(g,full);
            foreach(var p in g.State.Party){p.Bp=0xFFFFFF;p.Hp=p.MaxHp=60000;}foreach(var e in g.State.Battle!.Enemies)e.Hp=1;
            var xp=g.State.Party[0].Experience;var expected=g.State.Battle.Enemies.Sum(e=>content.Data.Actor(e.Id).Experience);var stock=g.State.Inventory.Count;
            for(var i=0;g.State.Phase==PcPhase.Battle;i++)
            {Check(i<12,"Assisted native cave guard victory bound");g.State.Hand[0]=new(8,8,1);var target=g.State.Battle!.Enemies.FindIndex(e=>e.Hp>0&&!e.Unavailable);Step(g,x=>x.CommitRound(new[]{new PcOrder(0,0,0,target)}));rounds++;Drain(g);}
            Check(g.State.Phase==PcPhase.Victory&&!g.QuestFlag(10),"Actual native damage wins before completion flag");Step(g,x=>x.CompleteVictory());Drain(g);
            Check(g.State.Phase==PcPhase.Field&&g.State.Story?.CaveGuard?.Phase==PcCaveGuardPhase.BeforeDisguise&&!g.QuestFlag(10),"Ordinary reward cleanup enters source postbattle wait");
            Check(g.State.Party[0].Experience==xp+expected&&(!full||g.State.Inventory.Count==24),"Original XP and full-bag item suppression");
            var awarded=g.State.Inventory.Select(i=>i.Id).ToArray();var rewardXp=g.State.Party[0].Experience;var phases=new HashSet<PcCaveGuardPhase>();var ticks=0;var pages=0;
            while(g.State.Story?.CaveGuard is{} n)
            {
                Check(++ticks<240,"Fake Raditz reveal and return bound");var first=phases.Add(n.Phase);
                if(first)File.WriteAllText(Path.Combine(Path.GetDirectoryName(report)!,"guard13546-"+full+"-"+n.Phase+".pcsave.json"),g.Save());
                if(n.Phase>=PcCaveGuardPhase.RaditzFade)Check(g.QuestFlag(10)&&g.VisibleNpcs.All(p=>p.Id!=49),"Completed impostor remains hidden while named reveal owns actor");
                if(g.State.Dialogue is not null){Check(g.State.Dialogue.Script==104,"Original impostor-reveal conversation");Step(g,x=>x.AdvanceDialogue(),first);pages++;}
                else {Check(g.StoryNeedsTicks,"Saved cave guard phase owns its clock");Step(g,x=>x.TickStory(),first);}
                Check(g.State.Party[0].Experience==rewardXp&&g.State.Inventory.Select(i=>i.Id).SequenceEqual(awarded),"Reveal does not duplicate XP or invent another item reward");
            }
            Check(phases.Count==9&&pages==3&&g.State.Phase==PcPhase.Field&&g.State.PendingFieldScript is null&&g.QuestFlag(10),"Complete disguise fades, three source pages and ordinary control return");
            Check((g.State.X,g.State.Y,g.State.Facing)==(640,324,1),"Original cave contact location retained");Step(g,x=>x.Talk());Check(g.State.Story is null&&g.State.Battle is null&&g.State.PendingFieldScript is null&&g.State.Dialogue?.Script is not(103 or 104),"Defeated fake Raditz cannot retrigger; ordinary empty Talk is retained");wins++;
        }
        var lost=Fixture(content);Intro(lost,false);foreach(var p in lost.State.Party)p.Hp=0;Step(lost,x=>x.CommitRound(Array.Empty<PcOrder>()));Check(lost.State.Phase==PcPhase.Defeat&&lost.CaveGuardBattleActive&&!lost.QuestFlag(10),"Ordinary defeat does not remove guard or grant victory");
        var old=Fixture(content);old.State.PendingFieldScript=3;var raw=old.Save();var recovered=PcSession.Restore(content,raw);Check(recovered.State.Dialogue?.Script==103&&recovered.State.PendingFieldScript is null,"Old nearby stopped script3 recovers");File.WriteAllText(Path.Combine(Path.GetDirectoryName(report)!,"guard13546-pending.pcsave.json"),raw);
        var remote=Fixture(content);remote.State.X=32;remote.State.Y=64;remote.State.PendingFieldScript=3;var untouched=PcSession.Restore(content,remote.Save());Check(untouched.State.PendingFieldScript==3&&untouched.State.Story is null,"Remote request does not fabricate cave contact");
        // Compare the offline mask selection with the retained pure original
        // fade routine. No CPU, cartridge interpreter or audio engine executes.
        var masks=0;
        foreach(var phase in Enumerable.Range(0,3))foreach(var frame in Enumerable.Range(0,15))
        {
            var mem=new DbzLotss.RemakeCore.Content.Effects.EffectVmMemory(new byte[0x20000]);var actor=source.ReadWord(0x059B89);mem.WriteByte(actor+0x29,(phase==1?15:143)-frame);mem.WriteWord(0x803,0x9000);mem.WriteByte(0x805,0x7E);mem.WriteWord(0x806,8);
            for(var i=0;i<8;i++)mem.WriteByte(0x9000+i,255);var result=new OriginalActorFade(source,mem).ExecuteTick(0);var timer=14-frame;var mask=source.ReadWord(0x05C273+(phase==1?timer:timer|16)*2);
            Check(result.Mask==mask&&Enumerable.Range(0,8).All(i=>mem.ReadByte(0x9000+i)==(byte)(mask>>((i&1)*8))),"Pure original fade mask and all source bit planes");masks++;
        }
        return new{Passed=true,Checks=checks,NativeVictories=wins,ActualRounds=rounds,ExactSavedFutures=futures,MalformedStatesRejected=guards,SavedRasters=rasters,OriginalFadeMasks=masks,AssistedFixtures=true,OriginalCpuExecuted=false,RuntimeRomAccessed=false,PlayerFilesTouched=false,AudioDeviceOpened=false,GameWindowOpened=false,HumanKiSessionsUsed=0,FullCampaignComplete=false};
    }

}
