using System.Text.Json;
using DbzLotss.RemakeRuntime;

internal static class PcFieldEncounterCountChecks
{
    internal static object Run(PcContent content)
    {
        var checks=0;var futures=0;var rounds=0;var ticks=0;var pages=0;
        void Check(bool ok,string why){checks++;if(!ok)throw new InvalidOperationException(why);}
        string Json(object value)=>JsonSerializer.Serialize(value);
        void Step(PcSession g,Action<PcSession> action)
        {
            var save=g.Save();var copy=PcSession.Restore(content,save);Check(copy.Save()==save,"Canonical semantic field-count save");
            action(g);action(copy);Check(g.Save()==copy.Save(),"Exact saved semantic field-count continuation");
            Check(PcSession.Restore(content,g.Save()).Save()==g.Save(),"Counter continuation has one canonical native owner");futures++;
        }
        PcSession Field(int map=22,byte? count=3)
        {
            var g=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;g.State.Map=map;g.State.X=1136;g.State.Y=2480;
            g.State.Party=[PcFighter.Create(content.Data,66,1,44)];g.State.StoredParty=[PcFighter.Create(content.Data,61,2,37)];
            g.State.WorldPlayerGroup=1;g.State.FieldEncounterCount=count;g.State.Inventory=[new(15,147){Porunga=new(100,128)}];
            g.State.Zeni=4;g.State.TrainingAllowance=new(){Map=map,Remaining=map==22?12:15};
            return g;
        }
        void Arm(PcSession g)
        {
            g.State.FieldEncounterInitialized=true;g.State.Flying=true;g.State.Ticks=0;g.State.FrameCounterOffset=1;g.State.EncounterDelay=0;g.State.EncounterRate=15;
            g.State.Region=content.Data.Map(g.State.Map).Regions.First(r=>r.Rate>0).Region;g.State.EncounterAvoidance=0;
        }
        foreach(var count in new byte[]{3,255})
        {
            var g=Field(count:count);Arm(g);Step(g,x=>Check(x.Move(0,1),"Actual public field movement requests an ordinary encounter"));
            Check(g.State.Phase==PcPhase.Battle&&g.State.Story is null&&g.State.FieldEncounterCount==unchecked((byte)(count+1))&&g.State.ChaseField is null,"Ordinary map22 encounter increments the known source byte once, including wrap");
        }
        var delayed=Field();Arm(delayed);delayed.State.EncounterDelay=4;Step(delayed,x=>x.Move(0,1));
        Check(delayed.State.Battle is null&&delayed.State.FieldEncounterCount==3,"Waiting encounter delay does not count a battle");
        var suppressed=Field();Arm(suppressed);suppressed.State.EncounterAvoidance=128;Step(suppressed,x=>x.Move(0,1));
        Check(suppressed.State.Battle is null&&suppressed.State.FieldEncounterCount==3,"Prevented requests do not increment source encounter history");
        var scripted=Field();Step(scripted,x=>x.BeginBattle(83));
        Check(scripted.State.FieldEncounterCount==3&&scripted.State.ChaseField is null,"Scripted/manual battle setup neither counts an ordinary encounter nor invents a chase owner");
        // Declared scene-six boundary isolates the actual existing map24 entry.
        // No first/second-Frieza fight or earlier campaign is replayed for it.
        var entry=Field(count:7);entry.State.Story=new(){Stage=PcStoryStage.NamekMap24,Map24=new(){OriginX=entry.State.X,OriginY=entry.State.Y},Scene=new(){Kind=PcEarlySceneKind.NamekMap24}};
        for(var i=0;entry.State.Dialogue is null;i++)
        {Check(i<70,"Native map24 entry reaches its introduction");Step(entry,x=>x.TickStory());ticks++;Check(entry.State.FieldEncounterCount==7&&entry.State.ChaseField is null,"Scene-six roster/flag/map changes retain the actual field count");}
        while(entry.State.Dialogue is not null){Step(entry,x=>x.AdvanceDialogue());pages++;Check(pages<100,"Map24 introduction completes");}
        Check(entry.State.Map==24&&entry.State.Story is null&&entry.State.FieldEncounterCount==7,"Map24 field entry has not reset or bound the preserved history prematurely");
        Step(entry,x=>x.Move(0,0));Check(entry.State.FieldEncounterCount is null&&entry.State.ChaseField is{Encounters:7,Repeats:0},"First map24 field tick atomically transfers the count to the existing chase owner");
        var doubleOwner=JsonSerializer.Deserialize<PcSave>(entry.Save())!;doubleOwner.FieldEncounterCount=7;
        try{PcSession.Restore(content,Json(doubleOwner));throw new InvalidOperationException("Dual live encounter owner accepted");}
        catch(InvalidDataException){Check(true,"Conflicting optional/chase owners reject instead of silently losing one value");}
        var older=Field(map:24,count:null);older.State.ChaseField=new(){Encounters=5,Repeats=2};var old=older.Save();
        Check(!old.Contains("FieldEncounterCount",StringComparison.Ordinal)&&PcSession.Restore(content,old).Save()==old,"Older native saves retain their existing chase history and canonical field shape");
        Step(older,x=>x.Move(0,0));Check(older.State.ChaseField is{Encounters:5,Repeats:2}&&older.State.FieldEncounterCount is null,"Absent optional history cannot overwrite an older live native counter");
        PcSession Runner(bool early)
        {
            var g=Field(map:24,count:7);g.State.X=1632;g.State.Y=1420;
            g.State.StoryFlags.UnionWith(new[]{"quest:0","quest:18","quest:19","quest:20","quest:21"});
            var p=g.State.Party[0];p.Hp=p.MaxHp=60000;p.Bp=early?0x700000:10000;p.Status=0;
            g.BeginBattle(89);var e=g.State.Battle!.Enemies[0];e.Hp=early?1:60000;e.MaxHp=60000;e.Bp=10000;e.Ki=0;e.Status=255;e.Attack=1;e.Defense=1;e.Style=0;
            g.State.Hand[0]=new(8,8,0);
            g.State.Story=new(){Stage=PcStoryStage.NamekGuards,Guards=new(){Phase=PcNamekGuardPhase.Runner,Wave=3,OriginX=g.State.X,OriginY=g.State.Y}};
            // This assisted runner component starts with the imported semantic
            // count still unbound, so each exit must retire it without loss.
            return PcSession.Restore(content,g.Save());
        }
        void Round(PcSession g)
        {
            Step(g,x=>x.CommitRound([new(0,0,0,0)]));rounds++;
            while(g.State.Battle is{} b&&b.EventCursor<b.Events.Count)Step(g,x=>x.AdvanceEvent());
        }
        string Rewards(PcSession g)=>Json(new{Party=g.State.Party.Select(p=>new{p.Level,p.Experience,p.MaxHp,p.MaxKi}),g.State.Inventory,g.State.Zeni,g.State.TrainingAllowance});
        void FinishGuard(PcSession g)
        {
            for(var i=0;g.State.Story is not null;i++)
            {
                Check(i<400,"Runner outcome returns to native free field");
                if(g.State.Dialogue is not null){Step(g,x=>x.AdvanceDialogue());pages++;}
                else{Step(g,x=>x.TickStory());ticks++;}
            }
        }
        var early=Runner(true);var reward=Rewards(early);Check(content.Data.Actor(100).Experience==0,"Actual runner actor100 has zero source XP");
        Round(early);Check(early.State.Phase==PcPhase.Victory&&early.State.Battle!.Enemies[0].Hp==0,"Assisted one-HP runner genuinely loses to a public physical order");
        Step(early,x=>x.CompleteVictory());
        Check(early.State.Story?.Guards?.Phase==PcNamekGuardPhase.AfterEscape&&early.State.Dialogue is null&&early.State.ChaseField is{Encounters:7,Repeats:0}&&early.State.FieldEncounterCount is null,"Early KO skips withdrawal277 and preserves seven actual field encounters");
        FinishGuard(early);Check(early.State.NamekField?.GuardsComplete==true&&Rewards(early)==reward&&early.State.ChaseField is{Encounters:7,Repeats:0},"Early-KO field continuation invents no XP,level scan,stock,training or money reward and retains chase eligibility");
        // Seven prior encounters make the very next eligible field opportunity
        // a chase, rather than forcing three invented additional encounters.
        Arm(early);early.State.Ticks=1;early.State.FrameCounterOffset=0;Step(early,x=>x.Move(0,1));
        Check(early.State.Story?.Chase is{Sequence:1}&&early.State.ChaseField is{Repeats:1,Encounters:0},"Preserved early-KO history triggers the next native chase immediately: "+Json(new{early.State.Phase,early.State.Region,early.State.EncounterRate,early.State.EncounterDelay,early.State.FieldEncounterInitialized,early.State.ChaseField,early.State.PendingFieldScript,early.State.Story,early.State.Ticks,early.State.FrameCounterOffset,early.State.FieldClockOffset}));
        var timed=Runner(false);reward=Rewards(timed);Round(timed);
        Check(timed.State.Phase==PcPhase.Battle&&timed.State.Battle is{Round:2}&&timed.State.FieldEncounterCount==7,"One surviving runner round keeps the unbound history intact");
        timed.State.Hand[0]=new(1,8,0);timed.State.Battle!.Enemies[0].Status=255;Round(timed);
        while(timed.State.Story?.Guards?.EscapeEntryFrame is not null){Step(timed,x=>x.TickStory());ticks++;}
        Check(timed.State.Story?.Guards?.Phase==PcNamekGuardPhase.RunnerEscape&&timed.State.Dialogue?.Script==277&&timed.State.ChaseField is{Encounters:0,Repeats:0}&&timed.State.FieldEncounterCount is null,"Timed83:DA16 reset is already visible on saved withdrawal277");
        FinishGuard(timed);Check(Rewards(timed)==reward&&timed.State.ChaseField is{Encounters:0,Repeats:0},"Normal living withdrawal keeps its reset count and grants no false reward");
        return new{Passed=true,Checks=checks,ExactSavedFutures=futures,ActualCombatRounds=rounds,StoryTicks=ticks,DialogueSteps=pages,OrdinaryIncrement=true,WordByteWrap=true,
            AtomicMap24Transfer=true,EarlyKoRetainsHistory=true,TimedResetBefore277=true,ZeroXpRunnerContinuation=true,OlderNativeCompatible=true,AssistedFixtures=true,RomRead=false,
            OriginalCpuExecuted=false,PlayerFilesTouched=false,GameWindowOpened=false,AudioDeviceOpened=false,EarnedCampaignClaim=false,FullCampaignComplete=false};
    }
}
