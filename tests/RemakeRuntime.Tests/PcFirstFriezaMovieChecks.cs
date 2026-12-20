using System.Text.Json;
using System.Security.Cryptography;
using DbzLotss.RemakeRuntime;

internal static class PcFirstFriezaMovieChecks
{
    internal static object Run(PcContent content,string inputPath)
    {
        using var config=JsonDocument.Parse(File.ReadAllBytes(inputPath));var input=config.RootElement;
        var root=input.GetProperty("Root").GetString()!;var reports=new Dictionary<string,JsonElement>();
        string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes));
        foreach(var item in input.GetProperty("OriginalReports").EnumerateArray())
        {
            var directory=item.GetProperty("Directory").GetString()!;var bytes=File.ReadAllBytes(Path.Combine(directory,"report.json"));
            if(!Hash(bytes).Equals(item.GetProperty("Sha256").GetString(),StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Changed original transformation report.");
            using var report=JsonDocument.Parse(bytes);var v=report.RootElement;
            if(!v.GetProperty("passed").GetBoolean()||v.GetProperty("romSha256").GetString()!="f5226e5174e8eee85ff4700a99be8e35759f41419c97295c73dd33b3cd16010c"||v.GetProperty("nativeCoreSha256").GetString()!="ef64641eff824c8ca772b6e71ad144689d4d146f991da850bfa1eeb465125ab2")throw new InvalidDataException("Unqualified original transformation capture.");
            reports.Add(Path.GetFileName(directory),v.Clone());
        }
        byte[] Original(string directory,int frame,string extension)
        {
            var bytes=File.ReadAllBytes(Path.Combine(root,directory,$"frame{frame:0000}."+extension));var row=reports[directory].GetProperty("rows").EnumerateArray().Single(x=>x.GetProperty("frame").GetInt32()==frame);
            if(!Hash(bytes).Equals(row.GetProperty(extension=="wram"?"wramSha256":"argbSha256").GetString(),StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Changed original picture/clock.");return bytes;
        }
        var seedBytes=File.ReadAllBytes(input.GetProperty("Seed").GetString()!);
        if(!Hash(seedBytes).Equals(input.GetProperty("SeedSha256").GetString(),StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Changed native story seed.");
        var seed=System.Text.Encoding.UTF8.GetString(seedBytes);PcSession? g=null;var futures=0;var guards=0;
        var sourceBefore=Original("threshold-auto-round-source",88,"wram");
        int Word(byte[] b,int at)=>b[at]|b[at+1]<<8;int Long(byte[] b,int at)=>Word(b,at)|b[at+2]<<16;
        // Observed source active/stored resources plus explicit card/random components exercise a real surviving
        // threshold attack. This is not a source-damage or earned campaign claim.
        for(var random=0;random<32;random++)
        {
            var candidate=PcSession.LoadSave(content,seed);candidate.State.TestAssisted=true;candidate.TickStory();candidate.State.AttackRandom=(ushort)random;
            for(var index=0;index<candidate.State.Party.Count;index++)
            {
                var p=candidate.State.Party[index];var at=0xB00+index*32;
                p.Level=sourceBefore[at+2];p.Hp=Word(sourceBefore,at+3);p.Ki=Word(sourceBefore,at+5);p.Bp=Long(sourceBefore,at+7);
                p.MaxHp=Word(sourceBefore,at+10);p.MaxKi=Word(sourceBefore,at+12);p.Experience=Long(sourceBefore,at+15);
                p.BattlePowerBackup=Long(sourceBefore,0x2800+(p.RosterIdentity??p.Curve!.Value)*32+7);
            }
            candidate.State.Hand[0]=new(5,5,0);candidate.State.Battle!.Enemies[0].Hp=301;
            candidate.CommitRound([new(0,0,0,0)]);while(candidate.State.Battle is{} b&&b.EventCursor<b.Events.Count)candidate.AdvanceEvent();
            if(candidate.State.Phase!=PcPhase.Victory)continue;
            if(candidate.State.Battle!.Enemies[0].Hp!=300)throw new InvalidDataException("Expected living first-form threshold withdrawal.");
            candidate.CompleteVictory();while(candidate.State.Battle?.RewardReceipt is not null)candidate.AdvanceEvent();g=candidate;break;
        }
        if(g is null)throw new InvalidDataException("Native threshold victory did not reach its actual outcome.");
        var sourceAfter=Original("threshold-auto-round-source",3608,"wram");var rewardDifferences=new List<object>();
        for(var i=0;i<g.State.Party.Count;i++)
        {
            var p=g.State.Party[i];var at=0xB00+i*32;
            var actual=new{p.Level,p.Hp,p.Ki,p.Bp,p.MaxHp,p.MaxKi,p.Experience};
            var expected=new{Level=(int)sourceAfter[at+2],Hp=Word(sourceAfter,at+3),Ki=Word(sourceAfter,at+5),Bp=(long)Long(sourceAfter,at+7),MaxHp=Word(sourceAfter,at+10),MaxKi=Word(sourceAfter,at+12),Experience=Long(sourceAfter,at+15)};
            if(JsonSerializer.Serialize(actual)!=JsonSerializer.Serialize(expected))rewardDifferences.Add(new{p.Id,Actual=actual,Expected=expected});
        }
        void Step(Action<PcSession> action)
        {
            var copy=PcSession.Restore(content,g.Save());action(g);action(copy);
            if(g.Save()!=copy.Save()||PcSession.Restore(content,g.Save()).Save()!=g.Save())throw new InvalidDataException("Saved first-Frieza movie future diverges.");futures++;
        }
        var rows=new List<object>();var film=new List<object>();
        int Difference(byte[] actual,byte[] expected)
        {
            if(actual.Length!=256*239*4)return 256*239;var wrong=0;
            for(var at=0;at<actual.Length;at+=4)if(actual[at]>>3!=expected[at+2]>>3||actual[at+1]>>3!=expected[at+1]>>3||actual[at+2]>>3!=expected[at]>>3)wrong++;
            return wrong;
        }
        void Compare(string name,string directory,int frame)
        {
            while(g.DialogueTextRevealing)g.TickDialogueText(false);
            var ram=Original(directory,frame,"wram");g.State.Ticks=(ram[0x4F]|ram[0x50]<<8)-2-g.State.Story!.Frieza!.Combat!.DrawingClockOffset;
            var before=g.Save();var actual=PcDialogueRenderer.Compose(g,PcEarlyStoryRenderer.Render(g));if(g.Save()!=before)throw new InvalidDataException("Drawing changes the story.");
            File.WriteAllBytes(Path.Combine(root,"native-"+name+".rgba"),actual);
            rows.Add(new{Name=name,Original=directory,Frame=frame,Different=Difference(actual,Original(directory,frame,"argb32")),g.CurrentDialoguePage!.Text,g.CurrentDialoguePage.Portrait});
        }
        Compare("first-form-speech-0","threshold-auto-round-source",3608);Step(x=>x.AdvanceDialogue());Compare("first-form-speech-1","transformation-pages-source",704);
        Step(x=>x.AdvanceDialogue());
        if(!g.TransformationActive||g.ActiveTransformation!.FullFrame!=0||g.State.Dialogue is not null)throw new InvalidDataException("Transformation must start automatically after the last speech, with no announcement input gate.");
        var start=g.Save();
        foreach(var track in content.Data.Transformations!.Tracks.Where(t=>t.From==53))
        {
            var variant=PcSession.Restore(content,start);variant.ActiveTransformation!.Player=track.Player;variant.ActiveTransformation.Clip=track.Clip;variant=PcSession.Restore(content,variant.Save());
            if(!PcEarlyStoryRenderer.Render(variant).SequenceEqual(PcEarlyStoryRenderer.Render(g)))throw new InvalidDataException("Finishing actor changes the complete scene.");
        }
        void Reject(Action<PcSave> edit)
        {
            var save=JsonSerializer.Deserialize<PcSave>(g.Save())!;edit(save);
            try{PcSession.Restore(content,JsonSerializer.Serialize(save));}catch(InvalidDataException){guards++;return;}throw new InvalidDataException("Malformed first-Frieza movie continuation accepted.");
        }
        Reject(s=>s.Story!.Frieza!.Transformation!.FullFrame=-1);Reject(s=>s.Story!.Frieza!.Transformation!.FullFrame=928);
        Reject(s=>s.Story!.Frieza!.Transformation!.Clip=999999);Reject(s=>s.Story!.Frieza!.Transformation!.From=55);
        Reject(s=>s.Story!.Frieza!.Combat!.DrawingClockOffset=1);Reject(s=>s.Story!.Frieza!.Transformation!.Frame=1);
        var resources=JsonSerializer.Serialize(g.State.Party.Select(p=>new{p.Id,p.Hp,p.Ki,p.Bp,p.Experience,p.Level,p.MaxHp,p.MaxKi}));var inventory=JsonSerializer.Serialize(g.State.Inventory);
        for(var frame=1;g.TransformationActive;frame++)
        {
            if(frame>928||g.ActiveTransformation!.FullFrame!=frame-1||g.State.Dialogue is not null)throw new InvalidDataException("Wrong automatic movie clock or input gate.");
            var directory=frame<=704?"full-transform-film-source":"full-transform-return-source";var sourceFrame=frame<=704?frame:frame-704;
            var actual=PcDialogueRenderer.Compose(g,PcEarlyStoryRenderer.Render(g));film.Add(new{Frame=frame,Different=Difference(actual,Original(directory,sourceFrame,"argb32")),g.State.Ticks,g.State.Story!.Frieza!.Combat!.DrawingClockOffset});
            Step(x=>x.TickStory());
        }
        if(resources!=JsonSerializer.Serialize(g.State.Party.Select(p=>new{p.Id,p.Hp,p.Ki,p.Bp,p.Experience,p.Level,p.MaxHp,p.MaxKi}))||inventory!=JsonSerializer.Serialize(g.State.Inventory))throw new InvalidDataException("Transformation replayed rewards or changed fighter resources.");
        if(g.State.Story!.Frieza!.Combat is not{Phase:PcFriezaCombatPhase.SecondIntroduction,Victories:1,SuspendedBattle.Encounter:84}||g.State.Dialogue?.Script!=271||g.DialogueTextRevealing)throw new InvalidDataException("Wrong automatic form2 battle/page handoff.");
        File.WriteAllText(Path.Combine(root,"native-second-form-introduction.pcsave.json"),g.Save());
        Compare("second-form-speech-0","transform-without-confirm-source",500);Step(x=>x.AdvanceDialogue());Compare("second-form-speech-1","second-form-intro-pages-source",704);
        Step(x=>x.AdvanceDialogue());Compare("second-form-speech-2","second-form-intro-pages-source",1408);Step(x=>x.AdvanceDialogue());
        if(g.State.Phase!=PcPhase.Battle||g.State.Battle is not{Encounter:84,Round:1}||g.State.Battle.Enemies[0].Id!=54)throw new InvalidDataException("Form2 does not return to its original command boundary.");
        File.WriteAllText(Path.Combine(root,"native-second-form-commands.pcsave.json"),g.Save());
        var legacy=PcSession.LoadSave(content,File.ReadAllText(input.GetProperty("LegacyAnnouncement").GetString()!));legacy.AdvanceDialogue();var old=0;
        while(legacy.TransformationActive){var copy=PcSession.Restore(content,legacy.Save());legacy.TickStory();copy.TickStory();if(legacy.Save()!=copy.Save())throw new InvalidDataException("Legacy saved movie diverges.");old++;if(old>620)throw new InvalidDataException("Legacy movie was extended.");}
        if(old!=620||legacy.State.Story!.Frieza!.Combat!.Victories!=1)throw new InvalidDataException("Legacy movie/reward continuation changed.");
        bool Exact(IEnumerable<object> values)=>values.All(v=>(int)v.GetType().GetProperty("Different")!.GetValue(v)! ==0);
        return new{Passed=Exact(rows)&&Exact(film)&&rewardDifferences.Count==0,RewardRecordDifferences=rewardDifferences,Rows=rows,Film=film,ConsecutivePictures=film.Count,CompleteDialoguePictures=rows.Count,ComparedRgb555Pixels=(long)(film.Count+rows.Count)*256*239,SavedFutures=futures,MalformedContinuationsRejected=guards,FinishingActors=content.Data.Transformations.Tracks.Count(t=>t.From==53),LegacyMovieFrames=old,AutomaticAnnouncement=true,NoDuplicateRewards=true,NativeFixtureAssistanceDeclared=true,EarnedCampaign=false,PlayerFilesTouched=false};
    }
}
