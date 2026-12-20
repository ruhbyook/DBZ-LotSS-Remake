using System.Text.Json;
using System.Security.Cryptography;
using DbzLotss.RemakeRuntime;
internal static class PcNamekIslandChecks
{
    private sealed record Row(string Variant,string Part,int SourceFrame,int Different,bool ClockMatch,bool CounterMatch,bool PositionMatch);
    internal static object Geometry(PcContent content,string directory)
    {
        var futures=0;var ticks=0;var cases=new List<object>();
        foreach(var value in new[]{(X:1644,Y:2688,Flying:false,Facing:3),(X:2176,Y:1422,Flying:false,Facing:0),(X:2176,Y:2688,Flying:true,Facing:2),(X:2402,Y:2850,Flying:true,Facing:1)})
        {
            var game=PcSession.LoadSave(content,File.ReadAllText(Path.Combine(directory,"native-island-ground-lead-last.pcsave.json")));
            var n=game.State.Story!.Chase!;var c=n.Island!;var map=content.Data.Map(24);
            game.State.X=n.OriginX=value.X;game.State.Y=n.OriginY=value.Y;game.State.Flying=n.WasFlying=value.Flying;game.State.Facing=c.OriginFacing=value.Facing;
            game.State.FlightMotion=null;c.OriginTurbo=false;c.OriginSpeed=value.Flying?2:1;
            c.CameraX=c.RamCameraX=c.SpriteCameraX=Math.Clamp(value.X-128,0,map.Width-256);
            c.CameraY=c.RamCameraY=c.SpriteCameraY=Math.Clamp(value.Y-120,0,map.Height-256);
            c.TopRow=c.RamTopRow=(c.CameraY&~7)-8;c.BottomRow=c.RamBottomRow=c.TopRow+248;
            int Final(int position,int target)=>position+Math.Sign(target-position)*(Math.Abs(target-position)/4)*4;
            var ox=value.X+(value.Flying?(value.Facing==3?2:value.Facing==2?-2:0):0);
            var oy=value.Y+(value.Flying?(value.Facing==0?2:value.Facing==1?-2:0):0);
            void Step(Action<PcSession> action)
            {
                var save=game.Save();var copy=PcSession.Restore(content,save);
                if(copy.Save()!=save)throw new InvalidDataException("Noncanonical island axis component.");
                action(copy);action(game);if(copy.Save()!=game.Save()||PcSession.Restore(content,game.Save()).Save()!=game.Save())throw new InvalidDataException("Divergent island axis component.");futures++;
            }
            Step(g=>g.AdvanceDialogue());var count=0;
            while(game.State.Story?.Chase is not null){if(++count>2000)throw new InvalidDataException("Island axis component stalled.");Step(g=>g.TickStory());ticks++;}
            if(game.State.X!=Final(ox,2176)||game.State.Y!=Final(oy,2688)||game.State.Flying||game.State.PendingFieldScript!=63||game.State.ChaseField?.IslandArrival is null)throw new InvalidDataException("Island axis component lost floor-four movement or handoff.");
            Step(g=>g.ContinuePendingStory());while(game.StoryNeedsTicks)Step(g=>g.TickStory());
            if(game.State.Dialogue?.Script!=280)throw new InvalidDataException("Island axis component failed to reach the next caption.");
            cases.Add(new{Origin=value,Endpoint=new{game.State.X,game.State.Y},TimedFlightTicks=count});
        }
        return new{Passed=true,Cases=cases,NativeTicks=ticks,ExactSavedFutures=futures,DeclaredPositionComponents=true,OriginalPictureClaim=false};
    }
    internal static object Run(PcContent content,string root)
    {
        root=Path.GetFullPath(root);var output=Path.Combine(root,"native-"+content.Identity[..8]);Directory.CreateDirectory(output);var rows=new List<Row>();var futures=0;var guards=0;var pages=0;var music=0;var written=new HashSet<string>();
        string Json(object o)=>JsonSerializer.Serialize(o);
        int Word(byte[] b,int at)=>b[at]|b[at+1]<<8;int Long(byte[] b,int at)=>Word(b,at)|b[at+2]<<16;
        foreach(var flying in new[]{false,true})
        {
            var name=flying?"flying":"ground";var dir=Path.Combine(root,flying?"fourth-lead-film-source":"fourth-ground-film-source");
            using var report=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(dir,"report.json")));var source=report.RootElement;
            if(!source.GetProperty("passed").GetBoolean()||source.GetProperty("romSha256").GetString()!="f5226e5174e8eee85ff4700a99be8e35759f41419c97295c73dd33b3cd16010c"||
                source.GetProperty("nativeCoreSha256").GetString()!="ef64641eff824c8ca772b6e71ad144689d4d146f991da850bfa1eeb465125ab2")throw new InvalidDataException("Unqualified island original.");
            var hashes=source.GetProperty("rows").EnumerateArray().ToDictionary(r=>r.GetProperty("frame").GetInt32(),r=>r.Clone());var cache=new Dictionary<string,byte[]>();
            byte[] Original(int f,string ext)
            {
                var key=f+"."+ext;if(cache.TryGetValue(key,out var b))return b;
                b=File.ReadAllBytes(Path.Combine(dir,$"frame{f:0000}."+ext));
                if(!Convert.ToHexString(SHA256.HashData(b)).Equals(hashes[f].GetProperty(ext=="wram"?"wramSha256":"argbSha256").GetString(),StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Changed island original frame.");
                cache[key]=b;return b;
            }
            var entry=flying?602:362;var blank=flying?802:561;var returned=flying?897:673;var land=flying?1579:1353;
            var following=flying?1683:1457;var nextBlank=flying?1872:1647;var close=flying?1953:1729;
            var m=Original(entry,"wram");
            var seed=Path.Combine(Path.GetDirectoryName(root)!,"qa-namek-repeated-pursuit-20261202","native-repeat-"+name+"-after.pcsave.json");
            var game=PcSession.LoadSave(content,File.ReadAllText(seed));
            game.State.Story=null;game.State.Dialogue=null;game.State.PendingFieldScript=63;game.State.Battle=null;game.State.Phase=PcPhase.Field;
            game.State.X=Word(m,0x1a2);game.State.Y=Word(m,0x1a4);game.State.Facing=m[0xd59];game.State.Flying=flying;game.State.WorldPlayerGroup=1;
            game.State.ChaseField=new(){Counter=(ushort)Word(m,0x51),FollowingRequested=false};game.State.FieldEncounterCount=null;game.State.FieldEncounterInitialized=false;
            game.State.LastMovedTick=game.State.Ticks;game.State.FlightMotion=flying?new(){Direction=game.State.Facing,Stopped=false,Turbo=false}:null;
            for(var i=0;i<game.State.Party.Count;i++)
            {
                var p=game.State.Party[i];var at=0xb00+i*32;if((p.RosterIdentity??p.Curve)!=m[at+28])throw new InvalidDataException("Source island party order changed.");
                p.Id=m[at+1];p.Level=m[at+2];p.Hp=Word(m,at+3);p.Ki=Word(m,at+5);p.Bp=Long(m,at+7);p.MaxHp=Word(m,at+10);p.MaxKi=Word(m,at+12);p.Experience=Long(m,at+15);
            }
            game.State.Hand=Enumerable.Range(0,5).Select(i=>new PcCard(m[0x143+i*6],m[0x144+i*6],m[0x145+i*6])).ToList();
            void Align(int f){var b=Original(f,"wram");game.State.FieldClockOffset=checked(Word(b,0x4f)-2-(int)game.State.Ticks);game.State.FrameCounterOffset=unchecked((ushort)(Word(b,0x51)-game.State.Ticks));}
            Align(entry);if(!game.ContinuePendingStory()||game.State.Story?.Chase?.Island is null)throw new InvalidDataException("Fourth source request skipped its native entrance.");
            game=PcSession.Restore(content,game.Save());
            string Resources()=>Json(new{Party=game.State.Party.Select(p=>new{p.Id,p.Curve,p.Level,p.Hp,p.Ki,p.Bp,p.Experience,p.MaxHp,p.MaxKi}),Stored=game.State.StoredParty.Where(p=>game.State.Party.All(a=>a.Curve!=p.Curve)),game.State.Inventory,game.State.Hand,game.State.Zeni});
            var resources=Resources();
            void Save(string part)=>File.WriteAllText(Path.Combine(output,$"native-island-{name}-{part}.pcsave.json"),game.Save());
            void Step(Action<PcSession> action)
            {
                var saved=game.Save();var copy=PcSession.Restore(content,saved);if(copy.Save()!=saved)throw new InvalidDataException("Noncanonical island save.");
                action(copy);action(game);
                if(copy.Save()!=game.Save()||PcSession.Restore(content,game.Save()).Save()!=game.Save())throw new InvalidDataException("Divergent island saved future.");
                if(Resources()!=resources)throw new InvalidDataException("Noncombat island transition changed resources.");futures++;
            }
            void Reject(Action<PcSave> change)
            {
                var s=JsonSerializer.Deserialize<PcSave>(game.Save())!;change(s);
                try{PcSession.Restore(content,Json(s));}catch(InvalidDataException){guards++;return;}throw new InvalidDataException("Malformed island future accepted.");
            }
            void Compare(string part,int f,bool page=false)
            {
                var saved=game.Save();var rgba=game.State.Story?.Scene is null?PcFieldRenderer.Render(game,256,239):PcEarlyStoryRenderer.Render(game);
                if(page)rgba=PcDialogueRenderer.Compose(game,rgba);
                if(game.Save()!=saved||Resources()!=resources)throw new InvalidDataException("Island rendering mutated state.");
                var actual=Original(f,"argb32");var b=Original(f,"wram");var different=0;
                for(var at=0;at<actual.Length;at+=4)if(at>=rgba.Length||(actual[at]>>3)!=(rgba[at+2]>>3)||(actual[at+1]>>3)!=(rgba[at+1]>>3)||(actual[at+2]>>3)!=(rgba[at]>>3))different++;
                rows.Add(new(name,part,f,different,unchecked((ushort)(game.FieldDrawClock+2))==Word(b,0x4f),game.FrameCounter==Word(b,0x51),game.State.X==Word(b,0x1a2)&&game.State.Y==Word(b,0x1a4)&&game.State.Facing==b[0xd59]&&game.State.Flying==((b[0x1bc]&1)!=0)));
                if(different>0&&written.Add(name+part)){File.WriteAllBytes(Path.Combine(output,$"mismatch-{name}-{part}-{f}.rgba"),rgba);Save("mismatch-"+part+"-"+f);}
                var program=b[0x1303];var expected=program>=128?null:program==2?"music-2-01":"music-0-0C";
                if(PcAudioCues.ForSession(game)!=expected)throw new InvalidDataException($"Island music handoff mismatch {name}/{part}/{f}: {PcAudioCues.ForSession(game)} vs {expected}.");music++;
                if(page)pages++;
            }
            void CompletePage(int f,string part)
            {
                Align(f);if(game.State.Dialogue?.Reveal is{} reveal){reveal.Cursor=game.CurrentDialoguePage!.Text.Length;reveal.Pace=0;reveal.TailTicks=0;}
                if(!game.DialogueWaitingForConfirmation)throw new InvalidDataException("Island caption failed to wait.");
                Compare(part,f,true);Save(part);
                if(PcAudioCues.ForSession(game)!="music-2-01")throw new InvalidDataException("Island caption lost score.");music++;
            }
            Save("entry");Reject(s=>s.Story!.Chase!.Island!.Frame=-1);Reject(s=>s.Story!.Chase!.Island!.Frame=999);Reject(s=>s.Story!.Chase!.Island!.OriginFacing=4);Reject(s=>s.Story!.Chase!.Phase=PcNamekChasePhase.Wait);Reject(s=>s.Story!.Chase!.Island!.BottomRow+=8);
            for(var f=entry;f<blank;f++){Compare("entry",f);Step(g=>g.TickStory());}
            if(game.State.Dialogue?.Script!=279)throw new InvalidDataException("Missing fourth lead caption279.");
            CompletePage(flying?864:640,"lead-first");if(game.IslandCancelCanConfirm)throw new InvalidDataException("Middle page accepted B.");Step(g=>g.AdvanceDialogue());
            CompletePage(flying?896:672,"lead-last");if(!game.IslandCancelCanConfirm)throw new InvalidDataException("Final page rejected B.");Step(g=>g.AdvanceDialogue());
            Save("return");Reject(s=>s.Story!.Chase!.Island!.Frame=229);
            for(var f=returned;f<returned+229;f++){Compare("return",f);Step(g=>g.TickStory());}
            Save("move");Reject(s=>s.Story!.Chase!.Remaining++);Reject(s=>s.Story!.Chase!.Island!.MotionOriginX++);
            for(var f=returned+229;f<land;f++){Compare("flight",f);Step(g=>g.TickStory());}
            Save("landing");Reject(s=>s.Story!.Chase!.Island!.Frame=103);
            for(var f=land;f<land+103;f++){Compare("landing",f);Step(g=>g.TickStory());}
            if(game.State.ChaseField?.IslandArrival is null||game.State.PendingFieldScript!=63||game.State.Story is not null||game.State.X!=2176||game.State.Y!=(flying?2688:2686))throw new InvalidDataException("Island movement/landing did not retain the source endpoint.");
            Compare("request",following-1);Save("arrival");Reject(s=>s.ChaseField!.IslandArrival!.CameraY+=100);Step(g=>g.ContinuePendingStory());
            Save("following");Reject(s=>s.Story!.ThirdFrieza!.Island!.Frame=999);Reject(s=>s.Story!.ThirdFrieza!.Island!.Layers=null);
            for(var f=following;f<nextBlank;f++){Compare("following",f);Step(g=>g.TickStory());}
            CompletePage(flying?1920:1696,"next-first");Step(g=>g.AdvanceDialogue());
            CompletePage(flying?1952:1728,"next-last");Step(g=>g.AdvanceDialogue());
            Save("closing");for(var f=close;f<close+10;f++){Compare("closing",f);Step(g=>g.TickStory());}
            if(game.State.Battle is not{Encounter:85,Round:1,EventCursor:0}||game.State.Story?.ThirdFrieza is not{Phase:PcThirdFriezaPhase.ThirdBattle,Island:null})throw new InvalidDataException("Island did not enter the following real battle.");
            Save("after");
        }
        return new{CaptureDirectory=output,Passed=rows.All(r=>r.Different==0&&r.ClockMatch&&r.CounterMatch&&r.PositionMatch),Rows=rows,CompletedPages=pages,ExactSavedFutures=futures,MalformedGuards=guards,MusicCaptionChecks=music,DeclaredPartyHandClockEntryComponents=true,OriginalCounterAssistanceOnlyOnSuffix=true,MusicWaveformOrFullAudioTimingClaim=false,FullInputOrRngClaim=false,NoExcludedPixels=true,NoNormalizedBlackHolds=true,NoPlayerWrites=true};
    }
}
