using System.Text.Json;
using DbzLotss.RemakeCore.Random;
using DbzLotss.RemakeRuntime;

internal static class PcTimedFriezaChecks
{
    internal static object Run(PcContent content,string nailReturnPath,string? visualConfigPath=null)
    {
        var comparedPixels=0;var checks=0;var futures=0;var ticks=0;var pages=0;var requests=0;var renders=0;var guards=0;
        void Check(bool ok,string why){checks++;if(!ok)throw new InvalidOperationException(why);}
        string Json(object value)=>JsonSerializer.Serialize(value);
        void Step(PcSession g,Action<PcSession> action)
        {
            var save=g.Save();var copy=PcSession.Restore(content,save);Check(copy.Save()==save,"Canonical timed Frieza save");
            action(g);action(copy);Check(g.Save()==copy.Save(),"Exact saved timed Frieza continuation");
            Check(PcSession.Restore(content,g.Save()).Save()==g.Save(),"Timed Frieza result remains canonical");futures++;
        }
        void Reject(PcSession g,Action<PcSave> edit)
        {
            var state=JsonSerializer.Deserialize<PcSave>(g.Save())!;edit(state);
            try{PcSession.Restore(content,Json(state));}catch(InvalidDataException){guards++;return;}
            throw new InvalidOperationException("Malformed timed Frieza intro accepted");
        }
        JsonElement[] pictures=[];
        if(visualConfigPath is not null)
        {
            using var config=JsonDocument.Parse(File.ReadAllBytes(visualConfigPath));var root=config.RootElement;
            var bytes=File.ReadAllBytes(root.GetProperty("Report").GetString()!);
            Check(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)).Equals(root.GetProperty("ReportSha256").GetString(),StringComparison.OrdinalIgnoreCase),"Authenticated original timed-entry report");
            using var report=JsonDocument.Parse(bytes);
            Check(report.RootElement.GetProperty("passed").GetBoolean()&&report.RootElement.GetProperty("romSha256").GetString()=="f5226e5174e8eee85ff4700a99be8e35759f41419c97295c73dd33b3cd16010c"&&report.RootElement.GetProperty("nativeCoreSha256").GetString()=="ef64641eff824c8ca772b6e71ad144689d4d146f991da850bfa1eeb465125ab2","Original cartridge/core identity");
            pictures=root.GetProperty("Cases").EnumerateArray().Select(p=>p.Clone()).ToArray();Check(pictures.Length==86,"Complete entrance picture count");
        }
        var fresh=PcSession.New(content,skipOpening:true);
        Check(fresh.State.FieldEncounterCount==0,"New Game starts at the source boot-cleared encounter byte");
        PcSession Field(byte? count=5,bool timed=true)
        {
            var g=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;g.State.Map=22;g.State.X=1136;g.State.Y=2480;
            g.State.Party=[PcFighter.Create(content.Data,9,1,44),PcFighter.Create(content.Data,content.Data.NamekVillage.Ally,11,3)];
            g.State.Party[0].Hp-=13;g.State.Party[0].Ki-=2;g.State.Party[0].Status=3;
            g.State.StoredParty=g.State.Party.Select(p=>JsonSerializer.Deserialize<PcFighter>(Json(p))!).Append(PcFighter.Create(content.Data,61,2,37)).ToList();
            g.State.WorldPlayerGroup=1;g.State.FieldEncounterCount=count;g.State.Zeni=321;
            g.State.StoryFlags.UnionWith(new[]{"quest:25","quest:26","quest:27","quest:29"});if(timed)g.State.StoryFlags.Add("quest:152");
            g.State.Inventory=[new(15,147){Porunga=new(100,128)},new(19,128)];g.State.TrainingAllowance=new(){Map=22,Remaining=12};return g;
        }
        void Arm(PcSession g,byte prevention=0)
        {
            g.State.Flying=true;g.State.FieldEncounterInitialized=true;g.State.Ticks=0;g.State.FrameCounterOffset=1;g.State.EncounterDelay=0;g.State.EncounterRate=15;
            g.State.Region=content.Data.Map(22).Regions.First(r=>r.Rate>0).Region;g.State.EncounterAvoidance=prevention;
        }
        void Request(PcSession g,byte prevention=0)
        {Arm(g,prevention);Step(g,x=>Check(x.Move(0,1),"Public movement reaches an eligible field encounter opportunity"));requests++;}
        void LeaveOrdinary(PcSession g)
        {
            // Current content owns the ordinary caption/pre-battle decision.
            // Finish it publicly before changing the isolated Run roll; changing
            // the RNG during its saved decision would invalidate that fixture.
            for(var i=0;g.EncounterIntroductionActive;i++)
            {
                Check(i<2000,"Ordinary encounter introduction is finite");
                if(g.EncounterIntroductionReady)Step(g,x=>x.ConfirmEncounterIntroduction());
                else Step(g,x=>x.TickEncounterIntroduction());
            }
            if(g.State.Battle is null){Check(g.State.Phase==PcPhase.Field,"Actual enemy retreat returns field control");return;}
            // Assisted deterministic Run setup, independent of the counter
            // feature. Use the actual public Run API and award no false XP.
            var seed=Enumerable.Range(0,65536).First(s=>PcPlayerRunRules.Roll(new OriginalRandomState((ushort)s,0))<25);
            g.State.AttackRandom=(ushort)seed;Step(g,x=>Check(x.TryRun(),"Ordinary encounter exits through public Run"));
        }
        var delayed=Field(null);delayed.State.Flying=true;delayed.State.EncounterDelay=59;Step(delayed,x=>x.Move(0,1));
        Check(delayed.State.FieldEncounterCount is null&&delayed.QuestFlag(152),"Older unknown history stays absent before an eligible encounter opportunity");
        var suppressed=Field(null);Request(suppressed,128);
        Check(suppressed.State.FieldEncounterCount is null&&suppressed.State.Story is null&&suppressed.State.Battle is null,"Prevented opportunity neither migrates history nor starts the special event");
        var expiry=Field(5);Request(expiry,133);
        Check(expiry.State.Battle is not null&&expiry.State.Story is null&&expiry.State.FieldEncounterCount==6&&expiry.QuestFlag(152),"Avoidance expiry skips the special gate and counts its real ordinary encounter");
        var absent=Field(5,false);Request(absent);
        Check(absent.State.Battle is not null&&absent.State.Story is null&&absent.State.FieldEncounterCount==6,"No timed-copy flag means an ordinary encounter even at the threshold");
        var below=Field(4);Request(below);
        Check(below.State.Battle is not null&&below.State.Story is null&&below.State.FieldEncounterCount==5&&below.QuestFlag(152),"Fourth-count opportunity increments to five without firing the special event early");
        LeaveOrdinary(below);Request(below);
        Check(below.TimedFriezaIntroActive&&below.State.FieldEncounterCount==5&&!below.QuestFlag(152)&&below.QuestFlag(29),"Following opportunity consumes152 and preserves29 without counting an ordinary fight");
        var migrated=Field(null);var beforeXp=Json(migrated.State.Party.Select(p=>new{p.Level,p.Experience,p.Hp,p.Ki}));
        for(var i=1;i<=5;i++)
        {
            Request(migrated);Check(migrated.State.Battle is not null&&migrated.State.Story is null&&migrated.State.FieldEncounterCount==i,"Unknown old history counts only newly observed ordinary requests");LeaveOrdinary(migrated);
        }
        Check(Json(migrated.State.Party.Select(p=>new{p.Level,p.Experience,p.Hp,p.Ki}))==beforeXp,"Observed-count recovery requires no invented rewards,damage or healing");
        Request(migrated);Check(migrated.TimedFriezaIntroActive&&migrated.State.FieldEncounterCount==5,"Older timed save recovers after five newly observed encounters");
        string Resources(PcSession x)
        {
            var party=JsonSerializer.Deserialize<List<PcFighter>>(Json(x.State.Party))!;
            foreach(var p in party){p.BattlePowerBackup=null;p.BattleDefense=null;}
            return Json(new{Party=party,x.State.Inventory,x.State.Zeni,x.State.StoredParty,x.State.TrainingAllowance});
        }
        var g=Field();var resources=Resources(g);Request(g);
        Check(g.State.FirstFriezaField is{TimedEncounter:true,Arrived:false,Opponent:null}&&g.State.Story?.Frieza is{Timer:0,Frame:0}&&g.State.Phase==PcPhase.Field&&g.State.Battle is null&&g.State.Flying,"Exact auxiliary request owns field control before battle setup");
        Check(!g.QuestFlag(26)&&!g.QuestFlag(27)&&g.QuestFlag(29)&&!g.QuestFlag(152),"Script66 literal flag mutations retain the timed branch");
        Check(resources==Resources(g),"Opening request preserves all actual party,stock and earned resources");
        Reject(g,s=>s.Story!.Frieza!.Timer=9999);Reject(g,s=>s.FirstFriezaField!.TimedEncounter=false);Reject(g,s=>s.FieldEncounterCount=4);Reject(g,s=>s.StoryFlags.Add("quest:152"));
        var frameCount=content.Data.TimedFriezaCinematic?.Frames.Length??PcTimedFriezaCinematic.FrameCount;
        for(var frame=0;frame<frameCount;frame++)
        {
            Check(g.State.Story!.Frieza!.Timer==frame&&g.TimedFriezaIntroActive,"Finite source intro advances once per named tick");
            if(content.Data.TimedFriezaCinematic is{} media)
            {Check(PcEarlyStoryRenderer.Render(g).SequenceEqual(media.CompleteFrames?[frame]??content.Pixels(media.Frames[frame])),"Exact converted auxiliary29 frame is displayed");renders++;}
            if(pictures.Length>0)
            {
                var row=pictures[frame];var expected=File.ReadAllBytes(row.GetProperty("Argb").GetString()!);
                Check(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(expected)).Equals(row.GetProperty("ArgbSha256").GetString(),StringComparison.OrdinalIgnoreCase),"Authenticated original entrance pixels");
                var actual=PcEarlyStoryRenderer.Render(g);Check(actual.Length==256*239*4&&actual.Length==expected.Length,"Full239-row timed entrance");
                for(var p=0;p<256*239;p++)
                {
                    var a=p*4;Check((actual[a]>>3)==(expected[a+2]>>3)&&(actual[a+1]>>3)==(expected[a+1]>>3)&&(actual[a+2]>>3)==(expected[a]>>3),"Original timed-entry pixel at"+frame+"/"+p);comparedPixels++;
                }
                Check(PcEarlyStoryRenderer.Render(PcSession.Restore(content,g.Save())).SequenceEqual(actual),"Saved entrance picture remains exact");
            }
            Step(g,x=>x.TickStory());ticks++;
        }
        Check(g.State.Story?.Frieza?.Phase==PcFirstFriezaPhase.Battle&&g.State.Battle is{Encounter:83,Round:1}&&g.State.FirstFriezaField?.Opponent is null&&!g.StoryNeedsTicks,"Actual C40=0 opens battle commands before Piccolo");
        Check(resources==Resources(g),"Entrance applies no premature damage,XP,healing or roster change");
        void Export(PcSession x,string name)
        {
            if(visualConfigPath is null)return;
            var path=Path.Combine(Path.GetDirectoryName(Path.GetFullPath(visualConfigPath))!,name+".pcsave.json");var bytes=System.Text.Encoding.UTF8.GetBytes(x.Save());
            if(File.Exists(path)&&!File.ReadAllBytes(path).SequenceEqual(bytes))throw new IOException("Preserve previous timed encounter checkpoint.");
            File.WriteAllBytes(path,bytes);
        }
        Export(g,"native-timed-battle");
        void Capture(string name)
        {
            if(visualConfigPath is null)return;
            var path=Path.Combine(Path.GetDirectoryName(Path.GetFullPath(visualConfigPath))!,name+".pcsave.json");var save=g.Save();
            if(File.Exists(path)&&File.ReadAllText(path)!=save)throw new IOException("Preserve previous timed checkpoint.");
            File.WriteAllText(path,save);
        }
        Capture("native-timed-battle");
        var battleSave=g.Save();
        var defeated=PcSession.Restore(content,battleSave);defeated.State.TestAssisted=true;defeated.State.Party[0].Hp=0;
        Step(defeated,x=>x.CommitRound([new(1,0,0,0)]));
        Check(defeated.State.Phase==PcPhase.Defeat&&defeated.State.FirstFriezaField?.Opponent is null&&defeated.State.Story?.Frieza?.Phase==PcFirstFriezaPhase.Battle,"Required Gohan defeat cannot be bypassed by Piccolo arrival");
        // Both actual command paths must play an ordered native round. This
        // is an assisted combat component, not earned campaign evidence.
        for(var mode=0;mode<2;mode++)
        {
            var played=PcSession.Restore(content,battleSave);
            if(mode==0)
            {
                var card=Enumerable.Range(0,played.State.Hand.Count).OrderByDescending(i=>played.State.Hand[i].Defense).First();
                Step(played,x=>x.CommitRound([new(0,card,0,0)]));
            }
            else Step(played,x=>x.CommitAutomaticRound());
            for(var i=0;played.State.Battle is{} b&&b.EventCursor<b.Events.Count;i++){Check(i<100,"First real Freeza round is finite");Step(played,x=>x.AdvanceEvent());}
            Check(played.State.Story?.Frieza?.Phase==PcFirstFriezaPhase.CaptionFadeOut&&played.State.FirstFriezaField?.Opponent is{Id:53,Hp:>0}&&played.State.Battle is null,"Piccolo handoff follows the completed Pick/Auto round");
            Check(played.State.Party.Select(p=>p.Experience).SequenceEqual(g.State.Party.Select(p=>p.Experience)),"No victory XP invented by the story switch");
            if(mode==0)g=played;
        }
        Check(g.State.Story?.Frieza?.Phase==PcFirstFriezaPhase.CaptionFadeOut&&g.State.FirstFriezaField?.Opponent is{Id:53,Hp:>0}&&g.State.Battle is null,"DA55 advances the counter after the actual ordered round");

        for(var i=0;g.State.Story is not null;i++)
        {
            Check(i<300,"Shared caption and actual Piccolo arrival complete");
            if(g.State.Story!.Frieza!.Phase is PcFirstFriezaPhase.ArrivalFade or PcFirstFriezaPhase.ArrivalDialogue)
                Check(!g.State.Flying&&g.State.FlightMotion is null&&g.State.FastFlightTick is null,"Original Piccolo field reconstructs on foot before his arrival dialogue");
            if(g.State.Dialogue is not null){Step(g,x=>x.AdvanceDialogue());pages++;}else{Step(g,x=>x.TickStory());ticks++;}
        }
        Check((g.State.Map,g.State.X,g.State.Y,g.State.WorldPlayerGroup)==(22,2240,1256,2)&&g.State.FirstFriezaField is{TimedEncounter:true,Arrived:true}&&g.State.Party[0].Curve==2,"Timed encounter reaches the existing native Piccolo free field");
        Export(g,"native-timed-piccolo-field");
        Capture("native-timed-piccolo-field");
        Check(!g.State.Flying&&g.State.FlightMotion is null&&g.State.FastFlightTick is null,"Actual Piccolo field reconstruction clears the former leader's airborne state");
        Check(g.State.Inventory[0].Porunga==new PcPorungaStock(100,128)&&g.State.Zeni==321,"Partial Porunga stock and Zeni survive the real shared arrival");
        Step(g,x=>Check(x.ToggleFlight(),"Returned Piccolo can take off through ordinary field control"));
        Check(g.State.Flying,"Piccolo's own flight is available");
        Step(g,x=>Check(x.ToggleFlight(),"Returned Piccolo can land through ordinary field control"));
        Check(!g.State.Flying,"Ordinary landing enables the existing Nail conversation controls");
        // Read-only retained Nail boundary plus declared152/count components:
        // verify the real Dende return erases earlier encounter ancestry at EEB2.
        var d=PcSession.Restore(content,File.ReadAllText(nailReturnPath));d.State.TestAssisted=true;
        d.State.StoryFlags.UnionWith(new[]{"quest:25","quest:152"});d.State.FieldEncounterCount=201;var sawReset=false;
        for(var i=0;d.State.Story is not null;i++)
        {
            Check(i<4000,"Actual Dende return completes from retained Nail boundary");var reset=d.State.Story.Dende is{Phase:>=PcDendePhase.ReturnFadeIn};
            Check(d.State.FieldEncounterCount==(reset?0:201),"Source count changes only on the actual Dende return reconstruction");
            if(reset)sawReset=true;
            if(d.State.Dialogue?.PendingGift is not null)Step(d,x=>x.ReplaceForGift(0));
            else if(d.State.Dialogue is not null){Step(d,x=>x.AdvanceDialogue());pages++;}
            else if(d.NamekStoryConfirmation){Step(d,x=>x.ContinueNamekStoryPage());pages++;}
            else{Step(d,x=>x.TickStory());ticks++;}
        }
        Check(sawReset&&d.State.Map==22&&d.State.FieldEncounterCount==0&&d.QuestFlag(152)&&d.QuestFlag(29),"Dende returns the literal timed-copy field flags with an exact source-cleared counter");
        return new{Passed=true,Checks=checks,ExactSavedFutures=futures,StoryTicks=ticks,DialogueSteps=pages,ObservedRequests=requests,ExactMediaFrames=renders,MalformedStatesRejected=guards,
            ImmediateCaptionWithoutPlayerRound=false,ActualOrderedRounds=2,ComparedRgb555Pixels=comparedPixels,DendeSourceReset=true,NullHistoryObservedMigration=true,UnknownPriorHistoryReconstructed=false,PartialPorungaPreserved=true,
            AssistedFixtures=true,OriginalCpuExecuted=false,PlayerFilesTouched=false,GameWindowOpened=false,AudioDeviceOpened=false,KiSessionsUsed=0,EarnedCampaignClaim=false,FullCampaignComplete=false};
    }
}
