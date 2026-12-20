using System.Text.Json;
using System.Security.Cryptography;
using DbzLotss.RemakeRuntime;
internal static class PcNamekGuardFilmChecks
{
    internal static object Run(PcContent content,string configPath)
    {
        using var config=JsonDocument.Parse(File.ReadAllBytes(configPath));var input=config.RootElement;var root=input.GetProperty("Root").GetString()!;
        string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes));string Json(object value)=>JsonSerializer.Serialize(value);
        var seed=File.ReadAllBytes(input.GetProperty("Seed").GetString()!);
        if(!Hash(seed).Equals(input.GetProperty("SeedSha256").GetString(),StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Changed guard movie seed.");
        var game=PcSession.LoadSave(content,System.Text.Encoding.UTF8.GetString(seed));var futures=0;var guards=0;var dumped=0;
        var reports=new Dictionary<string,JsonElement>();
        byte[] Original(string directory,int frame,string extension)
        {
            if(!reports.TryGetValue(directory,out var report))
            {
                using var document=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(directory,"report.json")));report=document.RootElement.Clone();
                if(!report.GetProperty("passed").GetBoolean()||report.GetProperty("romSha256").GetString()!="f5226e5174e8eee85ff4700a99be8e35759f41419c97295c73dd33b3cd16010c"||
                    report.GetProperty("nativeCoreSha256").GetString()!="ef64641eff824c8ca772b6e71ad144689d4d146f991da850bfa1eeb465125ab2")throw new InvalidDataException("Unqualified original guard movie.");
                reports[directory]=report;
            }
            var row=report.GetProperty("rows").EnumerateArray().Single(r=>r.GetProperty("frame").GetInt32()==frame);
            var bytes=File.ReadAllBytes(Path.Combine(directory,$"frame{frame:0000}."+extension));
            if(!Hash(bytes).Equals(row.GetProperty(extension=="wram"?"wramSha256":"argbSha256").GetString(),StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Changed original movie picture/record.");
            return bytes;
        }
        void Step(Action<PcSession> action)
        {var saved=game.Save();var copy=PcSession.Restore(content,saved);if(copy.Save()!=saved)throw new InvalidDataException("Noncanonical guard film.");action(game);action(copy);if(game.Save()!=copy.Save()||PcSession.Restore(content,game.Save()).Save()!=game.Save())throw new InvalidDataException("Divergent guard film future.");futures++;}
        void Reject(Action<PcSave> edit)
        {var state=JsonSerializer.Deserialize<PcSave>(game.Save())!;edit(state);try{PcSession.Restore(content,Json(state));}catch(InvalidDataException){guards++;return;}throw new InvalidDataException("Malformed complete guard movie accepted.");}
        string Resources()=>Json(new{Party=game.State.Party.Select(p=>new{p.Id,p.Curve,p.Level,p.Hp,p.Ki,p.Bp,p.Experience,p.MaxHp,p.MaxKi}),game.State.Hand,game.State.StoredParty,game.State.Inventory,game.State.Zeni,game.State.StoredGravityWins});
        int Word(byte[] b,int at)=>b[at]|b[at+1]<<8;
        int Difference(byte[] pixels,byte[] original)
        {var diff=0;for(var at=0;at<original.Length;at+=4)if(at>=pixels.Length||(pixels[at]>>3)!=(original[at+2]>>3)||(pixels[at+1]>>3)!=(original[at+1]>>3)||(pixels[at+2]>>3)!=(original[at]>>3))diff++;return diff;}
        while(game.State.Story?.Guards?.ReturnFrame is not null)Step(g=>g.TickStory());
        if(game.State.Story?.Guards is not{Phase:PcNamekGuardPhase.FriezaThreat}||game.State.Dialogue?.Script!=275)throw new InvalidDataException("Guard film did not begin at actual message275.");
        var resources=Resources();var pages=new List<object>();var film=new List<object>();var index=0;
        void CompareFrame(string part,string directory,int frame)
        {
            var before=game.Save();var pixels=PcEarlyStoryRenderer.Render(game);if(game.Save()!=before)throw new InvalidDataException("Guard movie rendering changed gameplay.");
            var memory=Original(directory,frame,"wram");var diff=Difference(pixels,Original(directory,frame,"argb32"));
            film.Add(new{Part=part,Frame=frame,Different=diff,Rows=pixels.Length/1024,ClockMatch=unchecked((ushort)(game.FieldDrawClock+2))==Word(memory,0x4f),CounterMatch=game.FrameCounter==Word(memory,0x51)});
            if(diff!=0&&dumped++<16){File.WriteAllBytes(Path.Combine(root,$"native-{part}-{frame}.rgba"),pixels);File.WriteAllText(Path.Combine(root,$"native-{part}-{frame}.pcsave.json"),before);}
            if(Resources()!=resources)throw new InvalidDataException("Guard movie changed active/stored resources.");
        }
        foreach(var page in input.GetProperty("Pages").EnumerateArray())
        {
            if(game.State.Story?.Guards?.PreviewEntryFrame is not null)
            {
                var directory=Path.Combine(root,"announcement-entry-film-source");Reject(s=>s.Story!.Guards!.PreviewEntryFrame=-1);Reject(s=>s.Story!.Guards!.PreviewEntryFrame=204);
                for(var f=1;f<=204;f++){CompareFrame("announcement-entry",directory,f);Step(g=>g.TickStory());}
                if(game.State.Dialogue?.Script!=276)throw new InvalidDataException("Original announcement entrance did not open276.");
            }
            var directoryPage=page.GetProperty("Directory").GetString()!;var frame=page.GetProperty("Frame").GetInt32();var memory=Original(directoryPage,frame,"wram");
            game.State.FieldClockOffset=checked(Word(memory,0x4f)-2-(int)game.State.Ticks);game.State.FrameCounterOffset=unchecked((ushort)(Word(memory,0x51)-game.State.Ticks));
            if(game.State.Dialogue?.Reveal is{} reveal){reveal.Cursor=game.CurrentDialoguePage!.Text.Length;reveal.TailTicks=0;reveal.Pace=0;}
            var before=game.Save();var pixels=PcDialogueRenderer.Compose(game,PcEarlyStoryRenderer.Render(game));if(game.Save()!=before)throw new InvalidDataException("Guard dialogue drawing changed gameplay.");
            pages.Add(new{Page=index,Script=game.State.Dialogue!.Script,Different=Difference(pixels,Original(directoryPage,frame,"argb32")),Rows=pixels.Length/1024,Text=game.CurrentDialoguePage!.Text});
            File.WriteAllBytes(Path.Combine(root,$"native-page-{index}.rgba"),pixels);
            if(index==3)File.WriteAllText(Path.Combine(root,"native-last-announcement.pcsave.json"),game.Save());
            Step(g=>g.AdvanceDialogue());index++;
        }
        File.WriteAllText(Path.Combine(root,"native-movie-entry.pcsave.json"),game.Save());
        var movie=PcEarlyStoryRenderer.Render(game);File.WriteAllBytes(Path.Combine(root,"native-movie-first.rgba"),movie);
        object? completedBattle=null;var legacyTicks=0;
        if(game.State.Story?.Guards is{FullMovie:true})
        {
            Reject(s=>s.Story!.Guards!.CinematicFrame=545);Reject(s=>s.Story!.Guards!.CinematicWaitTicks=1);Reject(s=>s.Story!.Guards!.Phase=PcNamekGuardPhase.Runner);
            var parts=new[]{("transformation-opening-film-source",171,354),("transformation-body-film-source",276,500),("transformation-final-page-film-source",24,140),("transformation-exit-film-source",74,74)};
            for(var part=0;part<parts.Length;part++)
            {
                var (name,end,total)=parts[part];var directory=Path.Combine(root,name);
                for(var f=1;f<=end;f++)
                {
                    CompareFrame("movie-"+part,directory,f);
                    if(f<end)Step(g=>g.TickStory());
                }
                if(part==3){Step(g=>g.TickStory());break;}
                if(!game.NamekStoryConfirmation||!game.NamekStoryWaitAnimating)throw new InvalidDataException("The original guard page lost its animated input gate.");
                File.WriteAllText(Path.Combine(root,$"native-movie-pause-{part}.pcsave.json"),game.Save());
                if(part==0)File.WriteAllText(Path.Combine(root,"native-first-movie-pause.pcsave.json"),game.Save());
                for(var f=end+1;f<=total;f++){Step(g=>g.TickNamekStoryWait());CompareFrame("wait-"+part,directory,f);}
                if(part==2)
                {
                    var fork=game.Save();for(var f=1;f<=160;f++){Step(g=>g.TickNamekStoryWait());CompareFrame("extra-wait",Path.Combine(root,"transformation-final-wait-source"),f);}
                    Step(g=>g.ContinueNamekStoryPage());
                    for(var f=1;f<=74;f++){CompareFrame("long-wait-exit",Path.Combine(root,"movie-long-wait-exit-source"),f);if(f<74)Step(g=>g.TickStory());}
                    game=PcSession.Restore(content,fork);
                }
                Step(g=>g.ContinueNamekStoryPage());
            }
            if(game.State.Story?.Guards?.RunnerEntryFrame is not null)
            {
                Reject(s=>s.Story!.Guards!.RunnerEntryFrame=-1);Reject(s=>s.Story!.Guards!.RunnerEntryFrame=287);
                Reject(s=>s.Story!.Guards!.RunnerWaitTicks=1);Reject(s=>{s.Story!.Guards!.RunnerEntryFrame=null;s.Story.Guards.Phase=PcNamekGuardPhase.Runner;s.Story.Guards.RunnerWaitTicks=1;});
                var entrances=new[]{("transformation-exit-film-source",75,304,350),("runner-prepare-film-source",1,35,200),("runner-planning-film-source",1,22,22)};
                for(var part=0;part<entrances.Length;part++)
                {
                    var (name,start,end,total)=entrances[part];var directory=Path.Combine(root,name);
                    for(var f=start;f<=end;f++){CompareFrame("runner-entry-"+part,directory,f);if(f<end)Step(g=>g.TickStory());}
                    if(part==2){Step(g=>g.TickStory());break;}
                    if(!game.NamekStoryConfirmation||!game.NamekStoryWaitAnimating)throw new InvalidDataException("Third-form introduction lost its animated input gate.");
                    File.WriteAllText(Path.Combine(root,$"native-runner-pause-{part}.pcsave.json"),game.Save());
                    for(var f=end+1;f<=total;f++){Step(g=>g.TickNamekStoryWait());CompareFrame("runner-wait-"+part,directory,f);}
                    if(part==0)
                    {
                        var fork=game.Save();for(var f=1;f<=160;f++){Step(g=>g.TickNamekStoryWait());CompareFrame("runner-extra-wait",Path.Combine(root,"runner-enemies-wait-source"),f);}
                        game=PcSession.Restore(content,fork);
                    }
                    Step(g=>g.ContinueNamekStoryPage());
                }
            }
            if(game.State.Story?.Guards is not{Phase:PcNamekGuardPhase.Runner,CinematicFrame:null,FullMovie:false,CinematicWaitTicks:0}||game.State.Battle is not{Encounter:89,Round:1}||
                game.State.Battle.Enemies.Single() is not{Id:100,Hp:1500})throw new InvalidDataException("Complete guard movie did not begin the fresh original third-form battle once.");
            File.WriteAllText(Path.Combine(root,"native-runner-after-movie.pcsave.json"),game.Save());
            var actualHandoff=game.Save();var rootMemory=Original(Path.Combine(root,"runner-planning-film-source"),200,"wram");
            // A declared presentation component: import only the actual hand/clocks,
            // then compare the independently rendered completed command screen.
            game.State.Hand=Enumerable.Range(0,5).Select(i=>new PcCard(rootMemory[0x143+i*6],rootMemory[0x144+i*6],rootMemory[0x145+i*6])).ToList();
            game.State.FieldClockOffset=checked(Word(rootMemory,0x4f)-2-(int)game.State.Ticks);game.State.FrameCounterOffset=unchecked((ushort)(Word(rootMemory,0x51)-game.State.Ticks));
            var rootPixels=PcBattleUiRenderer.Render(game,new(PcBattleUiMode.Commands,0,0,0,0,0,[]));
            completedBattle=new{Different=Difference(rootPixels,Original(Path.Combine(root,"runner-planning-film-source"),200,"argb32")),ActualHandAndClockComponent=true,PartialUiPaintingClaim=false};
            File.WriteAllBytes(Path.Combine(root,"native-completed-runner-ui.rgba"),rootPixels);game=PcSession.Restore(content,actualHandoff);

            if(Resources()!=resources)throw new InvalidDataException("Guard movie battle handoff changed resources.");
            var live=game.Save();var legacy=JsonSerializer.Deserialize<PcSave>(File.ReadAllText(Path.Combine(root,"native-first-movie-pause.pcsave.json")))!;
            legacy.Story!.Guards!.FullMovie=false;legacy.Story.Guards.CinematicFrame=18;legacy.Story.Guards.CinematicWaitTicks=0;game=PcSession.Restore(content,Json(legacy));
            Step(g=>g.ContinueNamekStoryPage());
            while(game.State.Story?.Guards?.Phase==PcNamekGuardPhase.Cinematic)
            {if(++legacyTicks>500)throw new InvalidDataException("Legacy guard movie restarted.");if(game.NamekStoryConfirmation)Step(g=>g.ContinueNamekStoryPage());else Step(g=>g.TickStory());}
            if(Resources()!=resources)throw new InvalidDataException("Legacy movie replayed growth or consumed stock.");game=PcSession.Restore(content,live);
        }
        using var result=JsonDocument.Parse(Json(new{Pages=pages,Film=film}));var good=result.RootElement.GetProperty("Pages").EnumerateArray().All(p=>p.GetProperty("Different").GetInt32()==0)&&
            result.RootElement.GetProperty("Film").EnumerateArray().All(p=>p.GetProperty("Different").GetInt32()==0&&p.GetProperty("Rows").GetInt32()==239&&p.GetProperty("ClockMatch").GetBoolean()&&p.GetProperty("CounterMatch").GetBoolean());
        return new{Passed=good&&movie.Length==256*239*4,Pages=pages,Film=film,MovieRows=movie.Length/1024,CompletedBattle=completedBattle,SavedFutures=futures,MalformedGuards=guards,LegacyRemainingTicks=legacyTicks,AssistedRewardSeed=true,SourceClockComponents=true,EarnedCampaignClaim=false,PlayerFilesChanged=false};
    }
}
