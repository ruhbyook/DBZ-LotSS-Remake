using System.Text.Json;
using System.Security.Cryptography;
using DbzLotss.RemakeRuntime;
internal static class PcNamekGuardEscapeChecks
{
    internal static object Run(PcContent content,string configPath)
    {
        using var config=JsonDocument.Parse(File.ReadAllBytes(configPath));var root=config.RootElement.GetProperty("Root").GetString()!;var output=config.RootElement.TryGetProperty("Output",out var outputPath)?outputPath.GetString()!:root;Directory.CreateDirectory(output);
        var source=Path.Combine(root,"runner-withdrawal-film-source");using var document=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(source,"report.json")));var report=document.RootElement;
        if(!report.GetProperty("passed").GetBoolean()||report.GetProperty("romSha256").GetString()!="f5226e5174e8eee85ff4700a99be8e35759f41419c97295c73dd33b3cd16010c"||report.GetProperty("nativeCoreSha256").GetString()!="ef64641eff824c8ca772b6e71ad144689d4d146f991da850bfa1eeb465125ab2")throw new InvalidDataException("Changed original withdrawal identity.");
        var sourceReports=new Dictionary<string,JsonElement>{{source,report.Clone()}};
        byte[] Original(int f,string ext,string? directory=null)
        {
            directory??=source;
            if(!sourceReports.TryGetValue(directory,out var info))
            {
                using var captured=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(directory,"report.json")));info=captured.RootElement.Clone();
                if(!info.GetProperty("passed").GetBoolean()||info.GetProperty("romSha256").GetString()!=report.GetProperty("romSha256").GetString()||info.GetProperty("nativeCoreSha256").GetString()!=report.GetProperty("nativeCoreSha256").GetString())throw new InvalidDataException("Changed alternate withdrawal source.");
                sourceReports[directory]=info;
            }
            var bytes=File.ReadAllBytes(Path.Combine(directory,$"frame{f:0000}."+ext));var row=info.GetProperty("rows").EnumerateArray().Single(r=>r.GetProperty("frame").GetInt32()==f);
            if(!Convert.ToHexString(SHA256.HashData(bytes)).Equals(row.GetProperty(ext=="wram"?"wramSha256":"argbSha256").GetString(),StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Changed withdrawal source picture/record.");return bytes;
        }
        string Json(object value)=>JsonSerializer.Serialize(value);int Word(byte[] b,int at)=>b[at]|b[at+1]<<8;
        var state=JsonSerializer.Deserialize<PcSave>(File.ReadAllText(config.RootElement.GetProperty("Seed").GetString()!))!;
        state.Story!.Guards!.Runner=JsonSerializer.Deserialize<PcFighter>(Json(state.Battle!.Enemies.Single()));state.Story.Guards.Runner!.Hp=1448;state.Story.Guards.RunnerRounds=2;
        state.Story.Guards.Phase=PcNamekGuardPhase.EscapeEntry;state.Story.Guards.EscapeEntryFrame=0;state.Story.Scene=new(){Kind=PcEarlySceneKind.NamekGuards};
        state.ChaseField??=new();state.ChaseField.Encounters=0;state.ChaseField.Repeats=0;state.ChaseField.FollowingRequested=false;state.FieldEncounterCount=null;
        state.Phase=PcPhase.Field;state.Battle=null;state.Party.Single(p=>p.Curve==2).Hp=702;
        var game=PcSession.LoadSave(content,Json(state));var futures=0;var guards=0;var parityCases=0;var musicChecks=0;var normalizedBlackHolds=0;var frames=new List<object>();var pages=new List<object>();
        void Align(int f){var m=Original(f,"wram");game.State.FieldClockOffset=checked(Word(m,0x4f)-2-(int)game.State.Ticks);game.State.FrameCounterOffset=unchecked((ushort)(Word(m,0x51)-game.State.Ticks));}
        string Resources()=>Json(new{Party=game.State.Party.Select(p=>new{p.Id,p.Curve,p.Level,p.Hp,p.Ki,p.Bp,p.Experience,p.MaxHp,p.MaxKi}),Stored=game.State.StoredParty.Where(p=>game.State.Party.All(a=>a.Curve!=p.Curve)),game.State.Hand,Items=game.State.Inventory.Select(i=>i.Id),game.State.Zeni});
        var resources=Resources();
        void Step(Action<PcSession> action){var saved=game.Save();var copy=PcSession.Restore(content,saved);if(copy.Save()!=saved)throw new InvalidDataException("Noncanonical escape cursor.");action(copy);action(game);if(copy.Save()!=game.Save()||PcSession.Restore(content,game.Save()).Save()!=game.Save())throw new InvalidDataException("Divergent escape future.");futures++;}
        void Reject(Action<PcSave> edit){var s=JsonSerializer.Deserialize<PcSave>(game.Save())!;edit(s);try{PcSession.Restore(content,Json(s));}catch(InvalidDataException){guards++;return;}throw new InvalidDataException("Malformed escape accepted.");}
        int Difference(byte[] pixels,byte[] original){var diff=0;for(var at=0;at<original.Length;at+=4)if(at>=pixels.Length||(pixels[at]>>3)!=(original[at+2]>>3)||(pixels[at+1]>>3)!=(original[at+1]>>3)||(pixels[at+2]>>3)!=(original[at]>>3))diff++;return diff;}
        void Music()
        {
            if(game.State.Story?.Guards is{EscapeEntryFrame:not null} or{Phase:PcNamekGuardPhase.RunnerEscape} or{EscapeReturnFrame:<43})
            {if(PcAudioCues.ForSession(game)!="music-2-01")throw new InvalidDataException("Freeza withdrawal lost its retained battle score.");musicChecks++;}
        }
        void Compare(string part,int f,bool page=false,string? directory=null,bool dialogue=false)
        {
            Music();var saved=game.Save();var pixels=PcEarlyStoryRenderer.Render(game);if(page||dialogue)pixels=PcDialogueRenderer.Compose(game,pixels);if(game.Save()!=saved)throw new InvalidDataException("Escape rendering changed state.");
            var m=Original(f,"wram",directory);var different=Difference(pixels,Original(f,"argb32",directory));var row=new{Part=part,SourceFrame=f,Different=different,Rows=pixels.Length/1024,ClockMatch=unchecked((ushort)(game.FieldDrawClock+2))==Word(m,0x4f),CounterMatch=game.FrameCounter==Word(m,0x51)};
            if(page)pages.Add(row);else frames.Add(row);
            if(different!=0){File.WriteAllBytes(Path.Combine(output,$"native-{part}-{f}.rgba"),pixels);File.WriteAllText(Path.Combine(output,$"native-{part}-{f}.pcsave.json"),saved);}
            if(Resources()!=resources)throw new InvalidDataException("Withdrawal changed HP,Ki,BP,XP,hand,stock or money.");
        }
        Align(908);File.WriteAllText(Path.Combine(output,"native-escape-entry.pcsave.json"),game.Save());
        Reject(s=>s.Story!.Guards!.EscapeEntryFrame=-1);Reject(s=>s.Story!.Guards!.EscapeEntryFrame=34);Reject(s=>s.Story!.Guards!.EscapeReturnFrame=0);
        for(var f=908;f<942;f++){Compare("entry",f);Step(g=>g.TickStory());}
        if(game.State.Dialogue?.Script!=277)throw new InvalidDataException("Withdrawal did not open its actual battle caption.");
        void Reveal(){if(game.State.Dialogue?.Reveal is{} reveal){reveal.Cursor=game.CurrentDialoguePage!.Text.Length;reveal.Pace=0;reveal.TailTicks=0;}}
        Align(977);Reveal();Compare("first-page",977,true);File.WriteAllText(Path.Combine(output,"native-escape-first-page.pcsave.json"),game.Save());Step(g=>g.AdvanceDialogue());
        Align(1024);Reveal();Compare("second-page",1024,true);File.WriteAllText(Path.Combine(output,"native-escape-last-page.pcsave.json"),game.Save());
        var mainFork=game.Save();
        for(var f=1;f<=160;f++){Step(g=>g.TickWaitingDialogueClock());Compare("long-wait",f,directory:Path.Combine(root,"escape-long-wait-source"),dialogue:true);}
        Step(g=>g.AdvanceDialogue());
        for(var f=1;f<=254;f++)
        {
            if(f==193)
            {
                var black=PcEarlyStoryRenderer.Render(game);if(Enumerable.Range(0,black.Length/4).Any(i=>black[i*4]!=0||black[i*4+1]!=0||black[i*4+2]!=0))throw new InvalidDataException("The original-loading normalization may omit only an entirely black native hold.");
                normalizedBlackHolds++;
            }
            else Compare("long-return",f>193?f-1:f,directory:Path.Combine(root,"escape-long-return-source"));
            Step(g=>g.TickStory());
        }
        var longMemory=Original(299,"wram",Path.Combine(root,"escape-long-return-source"));game.State.FieldClockOffset=checked(Word(longMemory,0x4f)-2-(int)game.State.Ticks);game.State.FrameCounterOffset=unchecked((ushort)(Word(longMemory,0x51)-game.State.Ticks));Reveal();Compare("long-gohan",299,true,Path.Combine(root,"escape-long-return-source"));
        game=PcSession.Restore(content,mainFork);Step(g=>g.AdvanceDialogue());
        if(game.State.Story?.Guards?.EscapeReturnFrame!=0)throw new InvalidDataException("Withdrawal skipped its field reconstruction.");
        Reject(s=>s.Story!.Guards!.EscapeReturnFrame=-1);Reject(s=>s.Story!.Guards!.EscapeReturnFrame=254);
        File.WriteAllText(Path.Combine(output,"native-escape-return.pcsave.json"),game.Save());
        for(var f=1025;f<1279;f++){Compare("return",f);if(f==1224)File.WriteAllText(Path.Combine(output,"native-escape-middle-return.pcsave.json"),game.Save());Step(g=>g.TickStory());}
        if(game.State.Dialogue?.Script!=278)throw new InvalidDataException("Withdrawal did not open Gohan's original response.");
        Align(1323);Reveal();Compare("gohan",1323,true);File.WriteAllText(Path.Combine(output,"native-escape-gohan.pcsave.json"),game.Save());Step(g=>g.AdvanceDialogue());
        File.WriteAllText(Path.Combine(output,"native-escape-result.pcsave.json"),game.Save());
        if(game.State.Story is not null||game.State.NamekField?.GuardsComplete!=true||game.State.ChaseField is not{Encounters:0,Repeats:0})throw new InvalidDataException("Withdrawal did not return ordinary chase-ready field control.");
        File.WriteAllText(Path.Combine(output,"native-after-escape.pcsave.json"),game.Save());
        var field=game.Save();
        for(var offset=0;offset<4;offset++)
        {
            game=PcSession.Restore(content,field);game.State.Flying=true;game.State.FieldEncounterInitialized=true;game.State.EncounterDelay=0;game.State.EncounterRate=15;
            game.State.Region=content.Data.Map(24).Regions.First(r=>r.Rate>0).Region;game.State.EncounterAvoidance=0;game.State.ChaseField!.Encounters=3;
            game.State.FieldClockOffset=offset;game.State.FrameCounterOffset=unchecked((ushort)(2-game.State.Ticks-1));
            var requested=((game.State.Ticks+1+offset+2)&1)!=0;Step(g=>g.Move(0,1));
            if(requested?game.State.Story?.Chase is not{Sequence:1}:game.State.Story?.Chase is not null||game.State.ChaseField.Encounters!=4)throw new InvalidDataException("Public pursuit movement used total ticks instead of the original field clock.");parityCases++;
        }
        game=PcSession.Restore(content,field);
        using var result=JsonDocument.Parse(Json(new{Frames=frames,Pages=pages}));var passed=result.RootElement.EnumerateObject().SelectMany(p=>p.Value.EnumerateArray()).All(p=>p.GetProperty("Different").GetInt32()==0&&p.GetProperty("Rows").GetInt32()==239&&p.GetProperty("ClockMatch").GetBoolean()&&p.GetProperty("CounterMatch").GetBoolean());
        return new{Passed=passed,Frames=frames,Pages=pages,ExactSavedFutures=futures,MalformedGuards=guards,PublicPursuitClockCases=parityCases,MusicRoutingChecks=musicChecks,NormalizedBlackLoadingHolds=normalizedBlackHolds,AlternateExactLoadingTimingClaim=false,FieldTypewriterTimingClaim=false,DeclaredBoundaryPartyResourceAndClockComponents=true,OriginalSuffixControllerOnly=true,NoEarnedCampaignClaim=true,NoPlayerWrites=true};
    }
}
