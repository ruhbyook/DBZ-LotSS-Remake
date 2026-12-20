using System.Text.Json;
using System.Security.Cryptography;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakePc;
internal sealed partial class PcGameHost
{
    internal static object VerifyCampaignTriggers(PcContent content,string reference,string output)
    {
        if(Directory.Exists(output))throw new IOException("Choose fresh campaign-trigger evidence.");
        Directory.CreateDirectory(output);var checks=0;var saves=0;var futures=0;var rows=0;var pages=0;var rounds=0;
        void Check(bool ok,string why){checks++;if(!ok)throw new InvalidDataException(why);}
        string Json(object x)=>JsonSerializer.Serialize(x);
        var rom=File.ReadAllBytes(reference);var header=rom.Length%0x8000;
        byte Source(int address)=>rom[header+((address>>16)&127)*0x8000+(address&0x7FFF)];
        void Pin(int address,string bytes){var expected=Convert.FromHexString(bytes);Check(expected.Select((v,i)=>Source(address+i)==v).All(v=>v),"IDA source pin "+address.ToString("X6"));}
        Pin(0x03D3B5,"06020600");
        Pin(0x03F247,"ADD7013011AD73012920D00AAD73014AB0042200F303");
        Pin(0x03F300,"A9022221F003B008B9020BC909B0116BA9012221F003B007B9020BC90AB0016BAD730109208D7301A9088D7401");
        Pin(0x03F561,"AD71014A901AADA301C908D013ADA501C90AD00CA94022DEF7039CD9019C61166B");
        Pin(0x03F583,"A90322ACAE03BD70012511D011ADA401C9C8B00AA9298DD801A9808D48166B");
        Pin(0x06D7F5,"1B122D05E5001C08241B490C03116D0308D80105E600161020248F1710101A711601");
        // The source masks every bitplane equally; both Nail poses use
        // six unflipped8-pixel pieces aligned to the composite's8-column grid.
        for(var frame=0;frame<15;frame++)
            Check(Source(0x05C273+((14-frame)|16)*2)==PcNailDoubleRules.FadeMask(frame)&&Source(0x05C274+((14-frame)|16)*2)==PcNailDoubleRules.FadeMask(frame),"Original outgoing dissolve mask.");
        foreach(var pose in new[]{0,1})
        {
            var at=0x020000|Source(0x0281F0+pose*2)|(Source(0x0281F1+pose*2)<<8);var correct=Source(at)==0;var pieces=0;
            for(var p=at+1;Source(p)!=128;p+=4)
            {
                correct&=(Source(p+2)&0xC0)==0;pieces++;
                var x=unchecked((sbyte)Source(p+3))+8;
                for(var frame=0;frame<15;frame++)for(var px=0;px<8;px++)
                    correct&=PcNailDoubleRules.ColumnVisible(frame,x+px)==((Source(0x05C273+((14-frame)|16)*2)&(1<<(7-px)))!=0);
            }
            Check(correct&&pieces==6,"Native dissolve matches each original sprite piece in pose"+pose);
        }
        Check(!content.Data.Messages.SelectMany(m=>m.Operations).SelectMany(o=>o.Pages??[]).Any(p=>p.Text.Contains('\uFFFD')),"Field dialogue contains no unsupported replacement glyphs.");
        Check(content.Data.EarthReadinessArtwork?.Images.Count==8,"All source reinforcement facing/idle poses are packaged.");
        var nativeHandlers=new Dictionary<int,string>{{0,"Raditz level"},{5,"Earth readiness/Vegeta rejoin"},{9,"Namek village/Cui/Dodoria"},{10,"Cave boulder"},{11,"Guru departure"},{16,"Ginyu/capsule"},{24,"Final arrival"},{34,"Nail double"},{48,"Guru lift"},{49,"Guru gift"}};
        var dispatch=new List<object>();
        for(var map=0;map<50;map++)
        {
            var address=0x030000|Source(0x03F1AE+map*2)|(Source(0x03F1AF+map*2)<<8);
            var noop=Source(address)==0x6B;
            Check(noop?!nativeHandlers.ContainsKey(map):nativeHandlers.ContainsKey(map),"Every original walking-map callback has an identified native owner: "+map);
            dispatch.Add(new{Map=map,Source=address.ToString("X6"),NoOp=noop,Owner=nativeHandlers.GetValueOrDefault(map,"none")});
        }
        File.WriteAllText(Path.Combine(output,"field-dispatch.json"),Json(dispatch));
        using var host=new PcGameHost(content,"",saveDirectory:Path.Combine(output,"isolated profile"));host.title=false;
        bool Tick()=>host.TickFieldMovementFromInput(0,0,false,false);
        void Saved()
        {
            var before=host.session.Save();host.Save();saves++;
            Check(host.playerSaves.Read(content,out var fallback).Save()==before&&!fallback,"Managed save retains the live campaign owner.");
        }
        void Step(Action<PcSession> action)
        {
            var copy=PcSession.Restore(content,host.session.Save());action(host.session);action(copy);
            Check(host.session.Save()==copy.Save(),"Campaign owner has an exact saved continuation.");
            Check(PcSession.Restore(content,host.session.Save()).Save()==host.session.Save(),"Resulting campaign state restores.");futures++;
        }
        PcSession Earth(int piccolo,int gohan,int mask)
        {
            var g=PcSession.New(content,skipOpening:true);host.session=g;g.State.TestAssisted=true;
            g.State.Map=5;g.State.X=512;g.State.Y=512;g.State.WorldPlayerGroup=2;
            g.State.Party=[PcFighter.Create(content.Data,9,1,gohan)];
            if(piccolo>=0)g.State.Party.Add(PcFighter.Create(content.Data,1,2,piccolo));
            g.State.StoredParty=Enumerable.Range(3,4).Select(c=>PcFighter.Create(content.Data,content.Data.EarthReturn.HumanActors[c-3],c,9)).ToList();
            for(var i=0;i<4;i++){g.State.StoryFlags.Add("quest:"+(25+i));if((mask&(1<<i))!=0)g.State.StoryFlags.Add("quest:"+(16+i));}
            foreach(var flag in new[]{9,10,32,33,34,36,37,38,39,208})g.State.StoryFlags.Add("quest:"+flag);
            return g;
        }
        foreach(var p in new[]{-1,8,9,10})foreach(var h in new[]{9,10,11})foreach(var mask in Enumerable.Range(0,16))
        {
            var g=Earth(p,h,mask);var resources=Json(new{g.State.Party,g.State.StoredParty,g.State.Inventory,g.State.Hand,g.State.Zeni,g.State.AttackRandom,g.State.DefenseRandom});
            Tick();var ready=p>=0?p>=9:h>=10;
            Check(g.QuestFlag(29)==ready,"Original Piccolo-first/Gohan-fallback level boundary.");
            Check(resources==Json(new{g.State.Party,g.State.StoredParty,g.State.Inventory,g.State.Hand,g.State.Zeni,g.State.AttackRandom,g.State.DefenseRandom}),"Readiness changes no fighters, stocks, hand or randomness.");
            if(ready)
            {
                Check(Enumerable.Range(16,4).All(g.QuestFlag)&&g.QuestFlag(35)&&Enumerable.Range(32,8).Where(x=>x!=35).All(x=>!g.QuestFlag(x)),"Readiness writes original flag banks.");
                Check(Enumerable.Range(0,4).All(i=>g.QuestFlag(25+i)==((mask&(1<<i))!=0)),"Only missing recruits appear at the Saiyan site.");
                Check(!g.VisibleNpcs.Any(n=>n.Id is >=50 and <=53)&&g.VisibleNpcs.Count(n=>n.Id is >=104 and <=107)==4-System.Numerics.BitOperations.PopCount((uint)mask),"Public NPC visibility follows source readiness.");
                Check(g.VisibleNpcs.Where(n=>n.Id is >=104 and <=107).All(n=>n.Image==$"field/earth-ready/{n.Type}/{Source(0x03D3B5+n.Type-20)+((g.State.Ticks&8)!=0?1:0)}"),"Source facing and idle pose follows each visible reinforcement.");
            }
            rows++;
        }
        foreach(var guard in new[]{"flight","room","ready","triggered","absent","fallback"})
        {
            var g=Earth(9,10,0);
            switch(guard)
            {
                case "flight":g.State.Flying=true;break;
                case "room":var room=content.Data.Rooms.Single(r=>r.Door==0);g.State.Map=room.Map;g.State.RoomDoor=room.Door;g.State.X=room.SpawnX;g.State.Y=room.SpawnY;break;
                case "ready":g.State.StoryFlags.Add("quest:24");break;
                case "triggered":g.State.StoryFlags.Add("quest:29");break;
                case "absent":g.State.Party[1].Unavailable=true;g.State.Party[0].Level=9;break;
                case "fallback":g.State.Party[1].Hp=0;break;
            }
            Tick();Check(guard is "triggered" or "fallback"?g.QuestFlag(29):!g.QuestFlag(29),"Readiness guard: "+guard);
        }
        var earth=Earth(9,9,0);Tick();Saved();
        var recruit=earth.VisibleNpcs.Single(n=>n.Id==105);earth.State.X=recruit.X;earth.State.Y=recruit.Y+recruit.HalfHeight+7;
        File.WriteAllBytes(Path.Combine(output,"earth-reinforcements.rgba"),PcFieldRenderer.Render(earth,256,239));
        for(var i=0;earth.State.Story is null&&i<12;i++)earth.Move(0,-1);
        Check(earth.State.Story?.Saiyan is{Phase:PcSaiyanPhase.ContactBattle}&&earth.State.Battle?.Encounter==20&&earth.State.Party.Select(p=>p.Curve).SequenceEqual(new int?[]{3,5,4,6}),"Naturally produced readiness flags reach the actual reserve Nappa battle.");Saved();
        PcSession Cave(int y=199)
        {
            var g=PcSession.New(content,skipOpening:true);host.session=g;g.State.TestAssisted=true;
            g.State.Map=34;g.State.X=128;g.State.Y=y;g.State.WorldPlayerGroup=1;
            g.State.Party=[PcFighter.Create(content.Data,9,1,25),new PcFighter{Id=84,Curve=12,RosterIdentity=12,Level=0,Hp=51,MaxHp=51,Ki=6,MaxKi=6}];return g;
        }
        var boundary=Cave(200);Tick();Check(boundary.State.Story is null,"Nail-double trigger excludes Y200.");
        boundary.State.Y=199;Tick();Check(boundary.State.Dialogue?.Script==229&&boundary.VisibleNpcs.Count(n=>n.Id is 77 or 78)==2,"Entering Y199 shows the original two-Nail introduction.");
        Saved();
        var intro=PcSession.Restore(content,host.session.Save());while(intro.DialogueTextRevealing)intro.TickDialogueText(advanceClock:false);
        File.WriteAllBytes(Path.Combine(output,"nail-introduction.rgba"),PcDialogueRenderer.Compose(intro,PcFieldRenderer.Render(intro,256,239)));
        // Exercise elapsed host time, not only the semantic page command.
        var revealing=host.session.Save();var initialClock=host.session.State.Ticks;
        host.debt=0;host.AdvanceWaitingDialogueClock(1.0/60,false);
        Check(host.session.State.Ticks==initialClock,"Waiting clock cannot double-tick revealing text.");
        while(host.session.DialogueTextRevealing)host.session.TickDialogueText();
        var waiting=host.session.Save();var waitPage=host.session.CurrentDialoguePage;
        var firstPose=PcFieldRenderer.Render(host.session,256,239);
        for(var frame=0;frame<32;frame++)
        {
            var original=host.session;var copy=PcSession.Restore(content,original.Save());var before=original.State.Ticks;
            host.debt=0;host.AdvanceWaitingDialogueClock(1.0/60,false);
            host.session=copy;host.debt=0;host.AdvanceWaitingDialogueClock(1.0/60,false);
            Check(copy.Save()==original.Save()&&copy.State.Ticks==before+1,"Host waiting clock survives reload at every pose phase.");
            host.session=original;futures++;
            if(frame==15)Check(!firstPose.SequenceEqual(PcFieldRenderer.Render(original,256,239)),"NPCs keep animating while the completed page waits.");
        }
        Check(host.session.CurrentDialoguePage==waitPage&&host.session.State.Dialogue?.Script==229,"Waiting time neither consumes dialogue nor starts the battle.");
        host.session=PcSession.Restore(content,waiting);host.debt=0;initialClock=host.session.State.Ticks;
        host.AdvanceWaitingDialogueClock(1.0/120,false);
        Check(host.session.State.Ticks==initialClock,"Half-frame waiting time is retained.");
        host.AdvanceWaitingDialogueClock(1.0/120,false);
        Check(host.session.State.Ticks==initialClock+1,"Two half-frames advance exactly once.");
        host.session=PcSession.Restore(content,revealing);host.debt=0;
        while(host.session.State.Dialogue is not null){Step(g=>g.AdvanceDialogue());if(++pages>10)throw new InvalidDataException("Nail introduction stalled.");}
        var cave=host.session;
        Check(cave.State.Story?.NailDouble?.Phase==PcNailDoublePhase.Battle&&cave.State.Battle?.Encounter==109&&cave.CombatBackgroundIndex(0)==18,"Nail-double battle uses source group6D and source combat arena18.");
        Check(cave.QuestFlag(3)&&cave.State.Party.Select(p=>p.Curve).SequenceEqual(new int?[]{1,8,12}),"Constructed Nail precedes the rescued child in the source ready order.");
        Check(cave.State.Party[1].Id==content.Data.Guru.Nail!.Id&&cave.State.Party[1].Level==content.Data.Guru.Nail.Level,"Nail uses the fixed source template, not a guessed level36 curve.");
        _=PcBattleUiRenderer.Render(cave,new(PcBattleUiMode.Commands,0,0,0,0,0,[]));Saved();
        Check(!cave.TryRun(),"Scripted control40 refuses ordinary escape.");
        cave.State.Party[1].Bp=0xFFFFFF;cave.State.Party[1].Hp=cave.State.Party[1].MaxHp=60000;
        cave.State.Battle!.Enemies[0].Hp=1;cave.State.Battle.Enemies[0].Bp=1;
        for(var turn=0;cave.State.Phase==PcPhase.Battle&&turn<4;turn++)
        {
            cave.State.Hand[0]=new(8,8,0);Step(g=>g.CommitRound([new(1,0,0,0)]));rounds++;
            while(cave.State.Battle!.EventCursor<cave.State.Battle.Events.Count)Step(g=>g.AdvanceEvent());
        }
        Check(cave.State.Phase==PcPhase.Victory,"The restored encounter resolves real combat.");
        cave.State.Party[0].Status=2;cave.State.Party[0].ActionCursor=7;
        for(var i=0;cave.State.Battle is not null&&i<30;i++)
        {if(cave.State.Battle.EventCursor<cave.State.Battle.Events.Count)Step(g=>g.AdvanceEvent());else Step(g=>g.CompleteVictory());}
        Check(cave.State.Party.All(p=>p.Status==0&&p.ActionCursor==0),"Original field return clears battle-only status and cursors.");
        Check(cave.State.Dialogue?.Script==230&&cave.State.Story?.NailDouble?.Phase==PcNailDoublePhase.Thanks,"Actual victory/rewards lead to the original thanks dialogue.");Saved();
        while(cave.State.Dialogue is not null){Step(g=>g.AdvanceDialogue());pages++;}
        Check(cave.StoryNeedsTicks&&cave.State.Story!.RemainingTicks==112,"Recorded caption clear, mask holds and post-dialogue waits are retained.");
        Saved();for(var i=0;i<112;i++)
        {
            if(cave.State.Story!.RemainingTicks==31||cave.State.Story.RemainingTicks==24||cave.State.Story.RemainingTicks==17)
            {var before=cave.Save();File.WriteAllBytes(Path.Combine(output,"nail-fade-"+cave.State.Story.RemainingTicks+".rgba"),PcFieldRenderer.Render(cave,256,239));Check(before==cave.Save(),"Rendering the Nail dissolve changes no gameplay.");Saved();}
            Step(g=>g.TickStory());
        }
        Check(cave.State.Story is null&&cave.State.Party.Any(p=>p.Curve==8)&&cave.QuestFlag(3),"Nail remains earned after the cave event.");
        Tick();Check(cave.State.Story is null,"The cave event cannot repeat.");Saved();
        // The recorded Nail-only/KO route reaches Guru but the cartridge
        // then empties its active roster. This remake deliberately ends that
        // lost-party edge through Game Over rather than producing a bad save.
        var lost=PcSession.Restore(content,cave.Save());host.session=lost;
        var defeated=lost.State.Party.Single(p=>p.Curve==1);defeated.Hp=0;defeated.BodyFlags=0x80;
        lost.State.StoredParty.RemoveAll(p=>p.Curve==1);lost.State.StoredParty.Add(defeated);
        lost.State.Party=lost.State.Party.Where(p=>p.Curve==8).ToList();
        lost.State.Map=11;lost.State.X=896;lost.State.Y=544;lost.State.StoryFlags.Add("quest:2");
        lost.State.StoryFlags.Remove("quest:27");lost.Move(0,0);
        Check(lost.State.Dialogue?.Script==354,"The Nail-only survivor still receives the actual departure dialogue.");
        while(lost.State.Dialogue is not null)Step(g=>g.AdvanceDialogue());
        Check(lost.State.Party.Count==0&&lost.State.StoredParty.Single(p=>p.Curve==1).Hp==0&&lost.CanBeginGameOver,"Nail departure never invents a revival; a lost party gets a recoverable defeat.");Saved();
        Step(g=>g.BeginGameOver());
        for(var frame=0;frame<700&&lost.State.GameOver?.Phase!=PcGameOverPhase.Hold;frame++)Step(g=>g.TickGameOver());
        Check(lost.State.GameOver?.Phase==PcGameOverPhase.Hold,"The field defeat reaches the ordinary Game Over acknowledgement.");Saved();
        File.WriteAllBytes(Path.Combine(output,"guru-empty-party-gameover.rgba"),lost.RenderGameOver());
        foreach(var guard in new[]{"flag","flight"})
        {var g=Cave();if(guard=="flag")g.State.StoryFlags.Add("quest:3");else g.State.Flying=true;Tick();Check(g.State.Story is null,"Nail cave guard: "+guard);}
        PcSession Final(int x,int y)
        {
            var g=PcSession.New(content,skipOpening:true);host.session=g;g.State.TestAssisted=true;
            g.State.Map=24;g.State.X=x;g.State.Y=y;g.State.WorldPlayerGroup=0;
            g.State.Party=[PcFighter.Create(content.Data,57,0,48)];
            g.State.StoredParty=[PcFighter.Create(content.Data,9,1,25)];
            g.State.LateFriezaField=new(){Opponent=PcFighter.Create(content.Data,104),Round=4,ReadyOrder=[1]};g.State.StoryFlags.Add("quest:8");return g;
        }
        foreach(var point in new[]{(2047,2560),(2048,2560),(2303,2815),(2304,2815),(2048,2559),(2048,2816)})
        {
            var g=Final(point.Item1,point.Item2);Tick();var expected=point.Item1>=2048&&point.Item1<2304&&point.Item2>=2560&&point.Item2<2816;
            Check((g.FinalFriezaIntroActive||g.NativeFinalApproachActive)==expected,"Original final-arrival block boundary.");
            if(expected){Check(g.State.Battle is null,"Final arrival starts its camera before combat.");Saved();}
        }
        var final=Final(2048,2560);Tick();var stock=Json(new{final.State.Inventory,final.State.Hand,final.State.LateFriezaField});
        if(final.NativeFinalApproachActive)
        {
            for(var i=0;!final.FinalApproachNeedsConfirmation&&i<2000;i++)Step(g=>g.TickStory());
            Check(final.FinalApproachNeedsConfirmation&&stock==Json(new{final.State.Inventory,final.State.Hand,final.State.LateFriezaField}),"Automatic final entrance reaches native dialogue without consuming stocks or the retained opponent.");Saved();
            for(var i=0;final.NativeFinalApproachActive&&i<4096;i++)
            {if(final.FinalApproachNeedsConfirmation){Step(g=>g.ConfirmFinalApproach());pages++;}Step(g=>g.TickStory());}
        }
        else
        {
            for(var i=0;final.State.Dialogue is null&&i<2000;i++)Step(g=>g.TickStory());
            Check(final.State.Dialogue?.Script==282&&stock==Json(new{final.State.Inventory,final.State.Hand,final.State.LateFriezaField}),"Automatic final camera reaches the original dialogue without consuming stocks or the retained opponent.");Saved();
            while(final.State.Dialogue is not null){Step(g=>g.AdvanceDialogue());pages++;}
        }
        Check(final.State.Battle?.Encounter==86&&final.State.Story?.FinalFrieza?.Phase==PcFinalFriezaPhase.Battle,"Automatic final dialogue enters the real retained Frieza battle.");Saved();
        return new{Passed=true,Checks=checks,BoundaryRows=rows,ManagedSaves=saves,ExactSavedFutures=futures,DialoguePages=pages,NativeBattleRounds=rounds,OriginalMapCallbacks=50,NamedCallbacks=10,NoOpCallbacks=40,AssistedFixtures=true,ReferenceSha256=Convert.ToHexString(SHA256.HashData(rom)),PlayerFilesTouched=false,GameWindowOpened=false,NoAudioDevice=true,FullCampaignParity=false};
    }
}
