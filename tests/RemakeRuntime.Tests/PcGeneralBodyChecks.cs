using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeDataCompiler;

internal static class PcGeneralBodyChecks
{
    internal static void Run(PcContent content,string inputsPath,string output,byte[]? reference=null)
    {
        var inputs=JsonDocument.Parse(File.ReadAllText(inputsPath)).RootElement;
        var checks=0;var futures=0;var rounds=0;var guards=0;var bossCases=0;var aiCases=0;
        void Check(bool value,string why){checks++;if(!value)throw new InvalidOperationException(why);}
        void Step(PcSession s,Action<PcSession> action)
        {var saved=s.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"General Body Change canonical save");action(s);action(copy);Check(s.Save()==copy.Save(),"General Body Change exact saved future");Check(PcSession.Restore(content,s.Save()).Save()==s.Save(),"General Body Change result validates");futures++;}
        void Drain(PcSession s)
        {for(var i=0;s.State.Battle is{} b&&b.EventCursor<b.Events.Count;i++){Check(i<10000,"General Body Change presentation completes");if(b.Presentation is not null){if(s.SuperSaiyanNeedsConfirmation)Step(s,g=>g.ConfirmSuperSaiyanCaption());else s.TickBattlePresentation();}else Step(s,g=>g.AdvanceEvent());}}
        void Prepare(PcSession s,int captain)
        {
            s.State.TestAssisted=true;s.State.Inventory.RemoveAll(i=>i.Id==24);
            foreach(var p in s.State.Party){p.Hp=p.MaxHp=60000;p.Ki=p.MaxKi=250;p.Bp=1;p.Status=0x81;p.Unavailable=false;if(p.BodyFlags is{} flags)p.BodyFlags=(byte)(flags|0xC0);}
            s.State.Party[captain].Id=49;s.State.Party[captain].Bp=0x700000;s.State.Party[captain].Status=0;
            s.State.Battle!.EscapedSlots.Clear();
            foreach(var e in s.State.Battle.Enemies){e.Hp=e.MaxHp=60000;e.Bp=1;e.Ki=0;e.Style=0;e.Attack=e.Defense=1;e.Status=0x81;e.Unavailable=false;if(e.BodyFlags is{} flags)e.BodyFlags=(byte)(flags|0x40);}
            s.State.Hand[0]=new(8,8,5);
        }
        void ResumeBattle(PcSession boss,string name)
        {
            for(var budget=0;boss.State.Phase==PcPhase.Field;budget++)
            {
                Check(budget<512,"Later body boss fixture reaches battle: "+name);
                if(boss.State.Dialogue is not null)Step(boss,s=>s.AdvanceDialogue());
                else if(boss.NamekStoryConfirmation)Step(boss,s=>s.ContinueNamekStoryPage());
                else {Check(boss.StoryNeedsTicks,"Later boss entry has a native continuation: "+name);Step(boss,s=>s.TickStory());}
            }
        }
        if(reference is not null)
        foreach(var id in new[]{59,84,97})foreach(byte attack in new byte[]{1,5,8})foreach(var ki in new[]{0,200})foreach(byte cursor in new byte[]{0,2})foreach(byte mode in new byte[]{0,5})foreach(byte latch in new byte[]{0,1,2,3})foreach(byte scratch in new byte[]{0,0xB8,0xB9,0xBA,0xBB,0xBC,0xBD,0xBE,255})
        {
            var actor=new BattleRecord{CardId=(byte)id,CardAttack=attack,Mode=mode,CurrentHp=197,MaxHp=396,CurrentKi=ki,ActionCursor=cursor};var body=new PcPartyBodyState{RescanKey=scratch};
            var expected=PcReferenceCombat.EnemyAction(reference,id,attack,mode,197,ki,cursor,latch,maxHp:396,rescanKey:scratch);
            var found=PcGinyuPartyAi.Resolve(content.Data,actor,[],latch,0,body);
            Check((found.ActionId,found.Metadata,found.Scale,actor.ActionCursor,actor.Control,body.RescanKey)==(expected.Action,expected.Metadata,expected.Scale,expected.Cursor,expected.Control,expected.RescanKey),
                $"Original later-body enemy AI {id}/{attack}/{ki}/{cursor}/{mode}/{latch}/{scratch}: {found.ActionId},{found.Metadata},{found.Scale},{actor.ActionCursor},{actor.Control},{body.RescanKey} vs {expected}");aiCases++;
        }
        var ordinary=PcSession.New(content,skipOpening:true);ordinary.State.TestAssisted=true;
        ordinary.State.Party=[PcFighter.Create(content.Data,49,7,36),PcFighter.Create(content.Data,9,1,36)];
        ordinary.BeginBattle(74);Prepare(ordinary,0);
        Check(ordinary.AvailableSkills(0,0).Contains(4),"Retained Ginyu must be able to select Body Change outside his story chapter");
        Step(ordinary,s=>s.CommitRound([new(0,0,4,0)]));rounds++;Drain(ordinary);
        Check(ordinary.State.Battle!.Events.Any(e=>e.Kind==PcBattleEventKind.BodySwitch&&!e.Missed)&&ordinary.State.Battle.Enemies[0].Id==49,"Real ordinary Body Change swaps an enemy identity");
        var switched=ordinary.Save();File.WriteAllText(output+".switched.pcsave.json",switched);
        void Refuse(Action<PcSave> edit)
        {
            var malformed=JsonSerializer.Deserialize<PcSave>(switched)!;edit(malformed);
            try{PcSession.Restore(content,JsonSerializer.Serialize(malformed));}catch(InvalidDataException){guards++;return;}
            throw new InvalidOperationException("Malformed general Body Change state accepted");
        }
        Refuse(s=>s.Battle!.BodyChange=null);Refuse(s=>s.Battle!.BodyChange!.Player=99);Refuse(s=>s.Battle!.BodyChange!.Enemy=99);
        Refuse(s=>s.Battle!.BodyChange!.State=1);Refuse(s=>s.Battle!.Enemies[0].BodyChangeOrigin=0);
        Refuse(s=>s.Battle!.Enemies[0].BodyChangeOrigin=null);Refuse(s=>s.Battle!.Enemies[0].BattleRage=null);
        // The physical-slot retention behavior must also apply to later casts.
        Step(ordinary,s=>s.ReorderParty([1,0]));
        ordinary.State.Party[1].Hp=ordinary.State.Party[1].MaxHp;ordinary.State.Party[1].Bp=0x700000;ordinary.State.Party[1].Status=0;
        ordinary.State.Battle!.Enemies[0].Hp=1;ordinary.State.Battle.Enemies[0].Bp=1;ordinary.State.Battle.Enemies[0].Style=0;
        foreach(var other in ordinary.State.Battle.Enemies.Skip(1))other.Hp=0;ordinary.State.Hand[0]=new(8,8,0);
        Step(ordinary,s=>s.CommitRound([new(1,0,0,0)]));rounds++;Drain(ordinary);
        File.WriteAllText(output+".post-ko.pcsave.json",ordinary.Save());
        Check(ordinary.State.Phase==PcPhase.Victory&&ordinary.State.Party[1].Id==49&&ordinary.State.Party[0].Hp==6,
            "Later physical-slot KO restoration retains moved Ginyu: "+JsonSerializer.Serialize(new{ordinary.State.Phase,Party=ordinary.State.Party.Select(p=>new{p.Id,p.Hp,p.BodyFlags}),ordinary.State.Battle!.Events}));
        Step(ordinary,s=>PcBattleDropChecks.FinishVictory(s));Check(ordinary.State.Phase==PcPhase.Field&&ordinary.State.Party.Any(p=>p.Id==49),"Ordinary rewards and field cleanup retain Ginyu");

        var repeat=PcSession.Restore(content,switched);repeat.State.Party[0].Hp=repeat.State.Party[0].MaxHp;repeat.State.Party[0].Bp=0x700000;repeat.State.Party[0].Status=0;
        foreach(var e in repeat.State.Battle!.Enemies){e.Bp=1;e.Style=0;e.Status=0x81;}
        repeat.State.Hand[0]=new(8,8,5);Step(repeat,s=>s.CommitRound([new(0,0,4,1)]));rounds++;Drain(repeat);
        Check(repeat.State.Battle!.Events.Any(e=>e.Kind==PcBattleEventKind.BodySwitch),"Repeated later cast uses its previous physical prepass without a chapter refusal");

        var frog=PcSession.New(content,skipOpening:true);frog.State.Party=[PcFighter.Create(content.Data,49,7,36),PcFighter.Create(content.Data,9,1,36)];frog.BeginBattle(74);Prepare(frog,0);frog.State.Inventory.Add(new(24,0x84));
        Step(frog,s=>s.CommitRound([new(0,0,4,0)]));rounds++;Drain(frog);
        Check(frog.State.Battle!.Events.Any(e=>e.Kind==PcBattleEventKind.Frog)&&frog.State.Party[0].Hp==0&&!frog.State.Inventory.Any(i=>i.Id==24),"Later N.Frog consumes one card and KOs the caster");

        var charges=PcSession.New(content,skipOpening:true);charges.State.Party=[PcFighter.Create(content.Data,58,0,20),PcFighter.Create(content.Data,49,7,36),PcFighter.Create(content.Data,9,1,36)];charges.BeginBattle(74);Prepare(charges,1);
        charges.State.Party[0].Kaioken=new(){Active=true,PreviousActive=true,BasePower=10000,Factor=2};charges.State.Party[0].Bp=20000;
        charges.State.Battle!.SpiritBomb=new(){Owner=0,Charge=128};Step(charges,s=>s.CommitRound([new(1,0,4,0)]));rounds++;Drain(charges);
        Check(charges.State.Battle!.Events.Any(e=>e.Kind==PcBattleEventKind.BodySwitch&&!e.Missed)&&charges.State.Battle.SpiritBomb is null&&charges.State.Party[0].Kaioken is null&&charges.State.Party[0].Id==58&&charges.State.Party[0].Bp==20000,
            "Successful Body Change clears shared Spirit Bomb and Kaio-Ken state without changing another fighter's body or BP");

        var final=PcSession.Restore(content,File.ReadAllText(inputs.GetProperty("Final").GetString()!));
        var captain=final.State.Party.FindIndex(p=>(p.RosterIdentity??p.Curve)!=0&&p.Id!=74);Check(captain>=0,"Retained final fight has a waiting fighter for the assisted captured-Ginyu component");Prepare(final,captain);
        Step(final,s=>s.CommitRound([new(captain,0,4,0)]));rounds++;Drain(final);
        Check(final.State.Story?.FinalFrieza is not null&&final.State.Battle!.Enemies[0].Id==49,"Final Frieza accepts a source-swapped enemy body through save/load");
        final.State.Party[captain].Hp=final.State.Party[captain].MaxHp;final.State.Party[captain].Bp=0x700000;final.State.Party[captain].Status=0;
        final.State.Battle!.Enemies[0].Hp=1;final.State.Battle.Enemies[0].Bp=1;final.State.Battle.Enemies[0].Style=0;final.State.Hand[0]=new(8,8,0);
        Step(final,s=>s.CommitRound([new(captain,0,0,0)]));rounds++;Drain(final);
        Check(final.State.Phase==PcPhase.Victory,"Actual final KO accepts original body restoration instead of requiring zero HP on an absent slot");
        Step(final,s=>s.CompleteVictory());while(final.State.Dialogue is not null)Step(final,s=>s.AdvanceDialogue());
        Step(final,s=>s.TickStory());Check(final.ActiveEnding is not null,"Final rewards and ending accept the original encounter after its body swap");
        if(inputs.TryGetProperty("BossFixtures",out var fixtures))foreach(var fixture in fixtures.EnumerateArray())
        {
            var path=fixture.GetProperty("Path").GetString()!;var name=fixture.GetProperty("Name").GetString()!;
            var boss=PcSession.Restore(content,File.ReadAllText(path));
            ResumeBattle(boss,name);
            Check(boss.State.Phase==PcPhase.Battle,"Later body fixture is a battle: "+name);Drain(boss);
            var bi=boss.State.Party.FindIndex(p=>p.Curve==7&&p.Id!=74);
            if(bi<0)bi=boss.State.Party.FindIndex(p=>(p.RosterIdentity??p.Curve)!=0&&p.Id!=74);
            Check(bi>=0,"Later boss has a private component fighter: "+name);Prepare(boss,bi);
            Check(boss.PlanningPlayers.Contains(bi),"Later private component fighter is ready: "+name);
            File.WriteAllText(output+".current-boss.json",JsonSerializer.Serialize(new{Name=name,Stage="before-cast"}));
            Step(boss,s=>s.CommitRound([new(bi,0,4,0)]));rounds++;Drain(boss);ResumeBattle(boss,name);
            Check(boss.State.Battle?.Enemies[0].Id==49,"Later boss keeps its swapped identity: "+name);
            boss.State.Party[bi].Hp=boss.State.Party[bi].MaxHp;boss.State.Party[bi].Bp=0x700000;boss.State.Party[bi].Status=0;
            foreach(var e in boss.State.Battle!.Enemies){e.Bp=1;e.Style=0;e.Attack=e.Defense=1;e.Status=0x81;}
            boss.State.Battle.Enemies[0].Hp=1;foreach(var other in boss.State.Battle.Enemies.Skip(1))other.Hp=0;boss.State.Hand[0]=new(8,8,0);
            File.WriteAllText(output+".current-boss.json",JsonSerializer.Serialize(new{Name=name,Stage="before-ko"}));
            Step(boss,s=>s.CommitRound([new(bi,0,0,0)]));rounds++;Drain(boss);
            Check(boss.State.Phase==PcPhase.Victory,"Later body KO reaches victory: "+name);Step(boss,s=>PcBattleDropChecks.FinishVictory(s));
            Check(boss.State.Phase==PcPhase.Field,"Later body victory callbacks resume their native field/scene: "+name);
            Check(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))).Equals(fixture.GetProperty("Sha256").GetString(),StringComparison.OrdinalIgnoreCase),"Later boss checkpoint is read-only");bossCases++;
        }
        foreach(var pair in inputs.GetProperty("InputSha256").EnumerateObject())Check(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(inputs.GetProperty(pair.Name).GetString()!))).Equals(pair.Value.GetString(),StringComparison.OrdinalIgnoreCase),"Retained source save unchanged");
        var report=new{Passed=true,Checks=checks,NativeRounds=rounds,SavedFutures=futures,MalformedStatesRejected=guards,BossContinuations=bossCases,SourceAiCases=aiCases,OrdinaryBodyChange=true,RepeatedBodyChange=true,Frog=true,FinalFriezaEnding=true,CampaignComplete=false,OriginalCpuExecuted=false,RomRequiredAtRuntime=false,PlayerFilesTouched=false,GameWindowOpened=false,AudioDeviceOpened=false,HumanKiSessionsUsed=0};
        File.WriteAllText(output,JsonSerializer.Serialize(report));Console.WriteLine(JsonSerializer.Serialize(report));
    }
}
