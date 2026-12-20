using System.Text.Json;
using System.Security.Cryptography;
using DbzLotss.RemakeRuntime;

internal static class PcNamekRepeatEscapeChecks
{
    internal static object Run(PcContent content,string configPath)
    {
        using var config=JsonDocument.Parse(File.ReadAllBytes(configPath));var root=config.RootElement.GetProperty("Root").GetString()!;var output=config.RootElement.TryGetProperty("Output",out var outputPath)?outputPath.GetString()!:root;Directory.CreateDirectory(output);
        string Json(object value)=>JsonSerializer.Serialize(value);
        int Word(byte[] b,int at)=>b[at]|b[at+1]<<8;
        int Long(byte[] b,int at)=>Word(b,at)|b[at+2]<<16;
        var frames=new List<object>();var pages=new List<object>();var futures=0;var guards=0;var music=0;var legacyChecks=0;
        var sources=new Dictionary<string,JsonElement>();
        byte[] Original(string directory,int f,string ext)
        {
            if(!sources.TryGetValue(directory,out var info))
            {
                using var report=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(directory,"report.json")));info=report.RootElement.Clone();
                if(!info.GetProperty("passed").GetBoolean()||info.GetProperty("romSha256").GetString()!="f5226e5174e8eee85ff4700a99be8e35759f41419c97295c73dd33b3cd16010c"||
                    info.GetProperty("nativeCoreSha256").GetString()!="ef64641eff824c8ca772b6e71ad144689d4d146f991da850bfa1eeb465125ab2")throw new InvalidDataException("Changed repeat source identity.");
                sources[directory]=info;
            }
            var b=File.ReadAllBytes(Path.Combine(directory,$"frame{f:0000}."+ext));var row=info.GetProperty("rows").EnumerateArray().Single(r=>r.GetProperty("frame").GetInt32()==f);
            if(!Convert.ToHexString(SHA256.HashData(b)).Equals(row.GetProperty(ext=="wram"?"wramSha256":"argbSha256").GetString(),StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Changed source repeat frame.");
            return b;
        }
        foreach(var flying in new[]{false,true})
        {
            var name=flying?"flying":"ground";var source=Path.Combine(root,flying?"first-pursuit-escape-film-source":"repeat-ground-presentation-component-source");
            var memory=Original(source,389,"wram");
            var game=PcSession.LoadSave(content,File.ReadAllText(config.RootElement.GetProperty("Seed").GetString()!));
            game.BeginBattle(89);var opponent=JsonSerializer.Deserialize<PcFighter>(Json(game.State.Battle!.Enemies.Single()))!;
            opponent.Hp=Word(memory,0xE03);opponent.Ki=Word(memory,0xE05);opponent.Bp=Long(memory,0xE07);
            game.State.Battle=null;game.State.Phase=PcPhase.Field;
            game.State.X=Word(memory,0x1A2);game.State.Y=Word(memory,0x1A4);game.State.Facing=memory[0xD59];game.State.Flying=flying;
            game.State.LastMovedTick=-1;game.State.FieldEncounterCount=null;game.State.ChaseField=new(){Encounters=0,Repeats=1};
            game.State.Story=new(){Stage=PcStoryStage.NamekChase,Scene=new(){Kind=PcEarlySceneKind.NamekChase},
                Chase=new(){Phase=PcNamekChasePhase.EscapeEntry,Sequence=1,OriginX=game.State.X,OriginY=game.State.Y,WasFlying=flying,Rounds=1,Opponent=opponent,RepeatMovie=true,EscapeFrame=0}};
            for(var i=0;i<game.State.Party.Count;i++)
            {
                var p=game.State.Party[i];var at=0xB00+i*32;
                if(memory[at+28]!=(p.RosterIdentity??p.Curve))throw new InvalidDataException("Changed source party order.");
                p.Id=memory[at+1];p.Level=memory[at+2];p.Hp=Word(memory,at+3);p.Ki=Word(memory,at+5);p.Bp=Long(memory,at+7);
                p.MaxHp=Word(memory,at+10);p.MaxKi=Word(memory,at+12);p.Experience=Long(memory,at+15);
            }
            game.State.Hand=Enumerable.Range(0,5).Select(i=>new PcCard(memory[0x143+i*6],memory[0x144+i*6],memory[0x145+i*6])).ToList();
            void Align(int f){var m=Original(source,f,"wram");game.State.FieldClockOffset=checked(Word(m,0x4f)-2-(int)game.State.Ticks);game.State.FrameCounterOffset=unchecked((ushort)(Word(m,0x51)-game.State.Ticks));}
            Align(389);game=PcSession.Restore(content,game.Save());
            string Resources()=>Json(new{Party=game.State.Party.Select(p=>new{p.Id,p.Curve,p.Level,p.Hp,p.Ki,p.Bp,p.Experience,p.MaxHp,p.MaxKi}),Stored=game.State.StoredParty.Where(p=>game.State.Party.All(a=>a.Curve!=p.Curve)),game.State.Inventory,game.State.Hand,game.State.Zeni});
            var resources=Resources();
            void Step(Action<PcSession> action)
            {
                var saved=game.Save();var copy=PcSession.Restore(content,saved);if(copy.Save()!=saved)throw new InvalidDataException("Noncanonical repeat save.");
                action(copy);action(game);if(copy.Save()!=game.Save()||PcSession.Restore(content,game.Save()).Save()!=game.Save())throw new InvalidDataException("Divergent repeat saved future.");futures++;
            }
            void Reject(Action<PcSave> edit)
            {
                var state=JsonSerializer.Deserialize<PcSave>(game.Save())!;edit(state);
                try{PcSession.Restore(content,Json(state));}catch(InvalidDataException){guards++;return;}throw new InvalidDataException("Malformed repeat cursor accepted.");
            }
            void Compare(string part,int f,bool page=false,bool dialogue=false)
            {
                var saved=game.Save();var pixels=PcEarlyStoryRenderer.Render(game);if(page||dialogue)pixels=PcDialogueRenderer.Compose(game,pixels);
                if(game.Save()!=saved||Resources()!=resources)throw new InvalidDataException("Repeat rendering/transition changed party,XP,hand,items or money.");
                var original=Original(source,f,"argb32");var m=Original(source,f,"wram");var different=0;
                for(var at=0;at<original.Length;at+=4)if(at>=pixels.Length||(pixels[at]>>3)!=(original[at+2]>>3)||(pixels[at+1]>>3)!=(original[at+1]>>3)||(pixels[at+2]>>3)!=(original[at]>>3))different++;
                var row=new{Variant=name,Part=part,SourceFrame=f,Different=different,Rows=pixels.Length/1024,ClockMatch=unchecked((ushort)(game.FieldDrawClock+2))==Word(m,0x4f),CounterMatch=game.FrameCounter==Word(m,0x51)};
                if(page)pages.Add(row);else frames.Add(row);
                if(different!=0){File.WriteAllBytes(Path.Combine(output,$"native-repeat-{name}-{part}-{f}.rgba"),pixels);File.WriteAllText(Path.Combine(output,$"native-repeat-{name}-{part}-{f}.pcsave.json"),saved);}
                if(game.State.Story?.Chase is{Phase:PcNamekChasePhase.EscapeEntry or PcNamekChasePhase.Escape} or{Phase:PcNamekChasePhase.EscapeReturn,EscapeFrame:<43})
                {if(PcAudioCues.ForSession(game)!="music-2-01")throw new InvalidDataException("Repeat escape lost the battle score.");music++;}
            }
            File.WriteAllText(Path.Combine(output,$"native-repeat-{name}-entry.pcsave.json"),game.Save());
            Reject(s=>s.Story!.Chase!.EscapeFrame=-1);Reject(s=>s.Story!.Chase!.EscapeFrame=flying?33:34);Reject(s=>s.Story!.Chase!.RepeatMovie=false);
            for(var f=389;f<(flying?422:423);f++){Compare("entry",f);Step(g=>g.TickStory());}
            if(game.State.Dialogue?.Script!=274)throw new InvalidDataException("Repeat did not open its actual caption.");
            Align(464);
            if(game.State.Dialogue.Reveal is{} reveal){reveal.Cursor=game.CurrentDialoguePage!.Text.Length;reveal.Pace=0;reveal.TailTicks=0;}
            Reject(s=>s.Story!.Chase!.EscapeFrame=0);
            for(var f=464;f<480;f++){Compare("waiting",f,dialogue:true);Step(g=>g.TickWaitingDialogueClock());}
            Compare("caption",480,true);File.WriteAllText(Path.Combine(output,$"native-repeat-{name}-caption.pcsave.json"),game.Save());
            if(!game.RepeatEscapeCancelCanConfirm)throw new InvalidDataException("Phase3 repeat caption rejected B.");
            Step(g=>g.AdvanceDialogue());if(game.State.Story?.Chase?.Phase!=PcNamekChasePhase.EscapeReturn)throw new InvalidDataException("Repeat skipped field reconstruction.");
            Reject(s=>s.Story!.Chase!.EscapeFrame=235);
            for(var f=481;f<716;f++){Compare("return",f);if(f==674)File.WriteAllText(Path.Combine(output,$"native-repeat-{name}-return.pcsave.json"),game.Save());Step(g=>g.TickStory());}
            var after=Original(source,716,"wram");
            if(game.State.Story is not null||game.State.Phase!=PcPhase.Field||game.State.ChaseField is not{Encounters:0,Repeats:1}||
                game.FrameCounter!=Word(after,0x51)||game.State.ChaseField.Counter!=game.FrameCounter||unchecked((ushort)(game.FieldDrawClock+2))!=Word(after,0x4f)||Resources()!=resources)
                throw new InvalidDataException($"Repeat lost source field control,resources or preserved51: {Json(new{game.State.Phase,game.State.Story,game.State.ChaseField,game.FrameCounter,ExpectedCounter=Word(after,0x51),Clock=unchecked((ushort)(game.FieldDrawClock+2)),ExpectedClock=Word(after,0x4f),ResourcesMatch=Resources()==resources})}");
            File.WriteAllText(Path.Combine(output,$"native-repeat-{name}-after.pcsave.json"),game.Save());
        }
        var old=PcSession.LoadSave(content,File.ReadAllText(config.RootElement.GetProperty("Legacy").GetString()!));
        if(old.State.Story?.Chase is not{Phase:PcNamekChasePhase.Escape,RepeatMovie:false,EscapeFrame:null})throw new InvalidDataException("Legacy repeat gate changed shape.");
        var copyOld=PcSession.Restore(content,old.Save());old.AdvanceDialogue();copyOld.AdvanceDialogue();
        if(old.Save()!=copyOld.Save()||old.State.Story is not null)throw new InvalidDataException("Legacy repeat continuation diverged.");legacyChecks++;
        var failed=frames.Concat(pages).Any(row=>(int)row.GetType().GetProperty("Different")!.GetValue(row)!!=0||
            !(bool)row.GetType().GetProperty("ClockMatch")!.GetValue(row)!||!(bool)row.GetType().GetProperty("CounterMatch")!.GetValue(row)!);
        return new{Passed=!failed,Frames=frames,Pages=pages,ExactSavedFutures=futures,MalformedGuards=guards,MusicRoutingChecks=music,LegacyContinuations=legacyChecks,
            DeclaredPartyHandClockBoundaryComponents=true,GroundFlightBitComponent=true,FullInputOrRngClaim=false,NormalizedBlackFrames=0,NoPlayerWrites=true};
    }
}
