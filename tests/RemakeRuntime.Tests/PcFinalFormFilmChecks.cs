using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

internal static class PcFinalFormFilmChecks
{
    internal static object Run(PcContent content,string directory)
    {
        directory=Path.GetFullPath(directory);var prefix=Path.Combine(directory,"native-"+content.Identity[..8]);var output=prefix;
        for(var attempt=2;Directory.Exists(output);attempt++)output=prefix+"-"+attempt;
        Directory.CreateDirectory(output);
        var source=Path.Combine(directory,"third-withdrawal-film-source");
        using var report=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(source,"report.json")));var root=report.RootElement;
        if(!root.GetProperty("passed").GetBoolean()||root.GetProperty("romSha256").GetString()!="f5226e5174e8eee85ff4700a99be8e35759f41419c97295c73dd33b3cd16010c"||
            root.GetProperty("nativeCoreSha256").GetString()!="ef64641eff824c8ca772b6e71ad144689d4d146f991da850bfa1eeb465125ab2")throw new InvalidDataException("Unqualified final-form original.");
        var hashes=root.GetProperty("rows").EnumerateArray().ToDictionary(r=>r.GetProperty("frame").GetInt32(),r=>r.Clone());
        byte[] Read(int f,string ext)
        {
            var b=File.ReadAllBytes(Path.Combine(source,$"frame{f:0000}."+ext));
            if(!Convert.ToHexString(SHA256.HashData(b)).Equals(hashes[f].GetProperty(ext=="wram"?"wramSha256":"argbSha256").GetString(),StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Changed final-form reference frame.");
            return b;
        }
        int Word(byte[] b,int at)=>b[at]|b[at+1]<<8;int Long(byte[] b,int at)=>Word(b,at)|b[at+2]<<16;
        var seed=Path.Combine(Path.GetDirectoryName(directory)!,"qa-namek-island-lead-away-20261202","native-5498EFBD","native-island-flying-after.pcsave.json");
        var game=PcSession.LoadSave(content,File.ReadAllText(seed));var before=Read(1,"wram");
        for(var i=0;i<game.State.Party.Count;i++)
        {
            var p=game.State.Party[i];var at=0xb00+i*32;
            if((p.RosterIdentity??p.Curve)!=before[at+28])throw new InvalidDataException("Changed finishing party order.");
            p.Id=before[at+1];p.Level=before[at+2];p.Hp=Word(before,at+3);p.Ki=Word(before,at+5);p.Bp=Long(before,at+7);
            p.MaxHp=Word(before,at+10);p.MaxKi=Word(before,at+12);p.Experience=Long(before,at+15);
        }
        game.State.Battle!.Enemies[0].Hp=72;
        game.State.Hand=Enumerable.Range(0,5).Select(i=>new PcCard(before[0x143+i*6],before[0x144+i*6],before[0x145+i*6])).ToList();
        var futures=0;var guards=0;var rounds=0;var rows=new List<object>();var failed=false;
        string Json(object o)=>JsonSerializer.Serialize(o);
        void Step(Action<PcSession> action)
        {
            var save=game.Save();var copy=PcSession.Restore(content,save);
            if(copy.Save()!=save)throw new InvalidDataException("Noncanonical final-form save.");
            action(game);action(copy);
            if(copy.Save()!=game.Save()||PcSession.Restore(content,game.Save()).Save()!=game.Save())throw new InvalidDataException("Divergent final-form saved future.");
            futures++;
        }
        void Reject(Action<PcSave> edit)
        {
            var s=JsonSerializer.Deserialize<PcSave>(game.Save())!;edit(s);
            try{PcSession.Restore(content,Json(s));}catch(InvalidDataException){guards++;return;}
            throw new InvalidDataException("Malformed final-form owner accepted.");
        }
        // Observed source party/hand and HP component; ordinary native battle,
        // reward and story code perform the withdrawal. RNG is not aligned.
        while(game.State.Phase==PcPhase.Battle)
        {
            if(++rounds>8)throw new InvalidDataException("Native final-form prerequisite battle stalled.");
            var player=game.PlanningPlayers.Single(i=>game.State.Party[i].Curve==2);
            var card=Enumerable.Range(0,5).MaxBy(i=>game.State.Hand[i].Attack);
            Step(g=>g.CommitRound([new(player,card,0,0)]));
            while(game.State.Battle is{} b&&b.EventCursor<b.Events.Count)Step(g=>g.AdvanceEvent());
        }
        if(game.State.Phase!=PcPhase.Victory)throw new InvalidDataException("Final-form prerequisite did not withdraw.");
        game.State.AttackRandom=(ushort)(game.State.AttackRandom&0xFFF0);
        Step(g=>PcBattleDropChecks.FinishVictory(g));
        while(game.State.Story?.ThirdFrieza?.Phase==PcThirdFriezaPhase.DropReceipt)Step(g=>g.AdvanceDialogue());
        if(game.State.Dialogue?.Script!=65536+257)throw new InvalidDataException("Missing original final-form threat.");
        void Align(int f)
        {
            var b=Read(f,"wram");game.State.FieldClockOffset=checked(Word(b,0x4f)-2-(int)game.State.Ticks);
            game.State.FrameCounterOffset=unchecked((ushort)(Word(b,0x51)-game.State.Ticks));game.State.ChaseField!.Counter=game.FrameCounter;
        }
        void Save(string name)=>File.WriteAllText(Path.Combine(output,"native-final-form-"+name+".pcsave.json"),game.Save());
        void Compare(string part,int f,bool caption=false)
        {
            var saved=game.Save();var rgba=PcEarlyStoryRenderer.Render(game);if(caption)rgba=PcDialogueRenderer.Compose(game,rgba);
            if(game.Save()!=saved)throw new InvalidDataException("Rendering final-form scene changed saved resources.");
            var expected=Read(f,"argb32");var b=Read(f,"wram");var count=0;
            for(var at=0;at<expected.Length;at+=4)if(at>=rgba.Length||(expected[at]>>3)!=(rgba[at+2]>>3)||(expected[at+1]>>3)!=(rgba[at+1]>>3)||(expected[at+2]>>3)!=(rgba[at]>>3))count++;
            var clock=unchecked((ushort)(game.FieldDrawClock+2))==Word(b,0x4f);var counter=game.FrameCounter==Word(b,0x51);
            rows.Add(new{Part=part,SourceFrame=f,DifferentPixels=count,ClockMatch=clock,CounterMatch=counter});
            if(count>0||!clock||!counter)
            {
                if(!failed){File.WriteAllBytes(Path.Combine(output,$"mismatch-{f}.rgba"),rgba);Save("mismatch-"+f);}failed=true;
            }
            if(PcAudioCues.ForSession(game)!="music-2-01")throw new InvalidDataException("Transformation relinquished original battle music.");
        }
        while(game.DialogueTextRevealing)Step(g=>g.TickDialogueText(false));
        Align(1024);Save("threat-first");Compare("threat-first",1024,true);
        Step(g=>g.AdvanceDialogue());while(game.DialogueTextRevealing)Step(g=>g.TickDialogueText(false));Align(1088);Save("threat-last");Compare("threat-last",1088,true);
        var resources=Json(new{Party=game.State.Party.Select(p=>new{p.Id,p.Curve,p.Level,p.Hp,p.Ki,p.Bp,p.MaxHp,p.MaxKi,p.Experience,p.BodyFlags,p.Unavailable}),game.State.Inventory,game.State.Hand,game.State.Zeni,game.State.StoredParty});
        Step(g=>g.AdvanceDialogue());
        if(game.State.Story?.ThirdFrieza?.Phase!=PcThirdFriezaPhase.TransformPlayback||game.State.Dialogue is not null||game.ActiveTransformation?.FullFrame!=0)throw new InvalidDataException("Final threat inserted an extra confirmation instead of automatic61.");
        Save("movie-first");
        var legacyCases=0;
        foreach(var player in new[]{0,16,83})foreach(var frame in new[]{123,572})
        {
            var legacy=JsonSerializer.Deserialize<PcSave>(game.Save())!;var owner=legacy.Story!.ThirdFrieza!.Transformation!;
            var track=content.Data.Transformations!.Tracks.Single(t=>t.From==55&&t.Player==player);
            owner.Player=player;owner.Clip=track.Clip;owner.FullFrame=null;owner.Frame=frame;
            var old=PcSession.Restore(content,Json(legacy));for(var age=0;age<frame;age++)old.TickMotionAudioRelease();var saved=old.Save();
            File.WriteAllText(Path.Combine(output,$"native-final-form-legacy-{player}-{frame}.pcsave.json"),saved);
            if(PcEarlyStoryRenderer.Render(old).Length!=256*224*4)throw new InvalidDataException("Older isolated transformation save changed its picture owner.");
            var restored=PcSession.Restore(content,saved);old.TickStory();restored.TickStory();
            if(old.Save()!=restored.Save()||(frame==572?old.State.Battle?.Encounter!=110:old.ActiveTransformation?.Frame!=124||old.ActiveTransformation.FullFrame is not null))
                throw new InvalidDataException("Older transformation saved future failed.");
            legacyCases++;futures++;
        }
        Reject(s=>s.Story!.ThirdFrieza!.Transformation!.FullFrame=-1);
        Reject(s=>s.Story!.ThirdFrieza!.Transformation!.FullFrame=857);
        Reject(s=>s.Story!.ThirdFrieza!.Transformation!.Frame=573);
        Reject(s=>s.Story!.ThirdFrieza!.Transformation!.From=53);
        Reject(s=>s.Story!.ThirdFrieza!.Transformation!.Player=97);
        Reject(s=>s.Story!.ThirdFrieza=null);
        for(var f=1089;f<=1945;f++)
        {
            if(game.ActiveTransformation?.FullFrame!=f-1089)throw new InvalidDataException("Wrong complete final-form cursor.");
            Compare("movie",f);if(f is 1136 or 1164 or 1664 or 1904 or 1945)Save("movie-"+f);
            Step(g=>{g.TickMotionAudioRelease();g.TickStory();});
            if(resources!=Json(new{Party=game.State.Party.Select(p=>new{p.Id,p.Curve,p.Level,p.Hp,p.Ki,p.Bp,p.MaxHp,p.MaxKi,p.Experience,p.BodyFlags,p.Unavailable}),game.State.Inventory,game.State.Hand,game.State.Zeni,game.State.StoredParty}))
            {
                File.WriteAllText(Path.Combine(output,"changed-resources.json"),Json(new{Frame=f,Before=JsonSerializer.Deserialize<JsonElement>(resources),After=new{Party=game.State.Party.Select(p=>new{p.Id,p.Curve,p.Level,p.Hp,p.Ki,p.Bp,p.MaxHp,p.MaxKi,p.Experience,p.BodyFlags,p.Unavailable}),game.State.Inventory,game.State.Hand,game.State.Zeni,game.State.StoredParty}}));Save("changed-resources");
                throw new InvalidDataException("Transformation changed party resources at source frame "+f);
            }
        }
        Save("after");
        if(game.State.Story?.ThirdFrieza?.Phase!=PcThirdFriezaPhase.SurrogateBattle||game.State.Battle is not{Encounter:110,Round:2} battle||
            battle.Enemies is not[{Id:104,Hp:2000}])throw new InvalidDataException("Final transformation failed to start fresh surrogate104.");
        var result=new{Passed=!failed,ComparedFrames=rows.Count,ExactSavedFutures=futures,MalformedGuards=guards,NativePrerequisiteRounds=rounds,
            LegacySavedComponents=legacyCases,FinishingContextVariants=3,FinishingActors=92,OriginalFrameRange=new[]{1089,1945},FullRgb555=true,ExcludedPixels=0,
            PartyResourcesUnchanged=true,ExtraTransformationConfirmation=false,MusicRouteChecked=true,NewPcmTimingQualified=false,
            SourcePartyAndHandComponent=true,ExactBattleRngClaim=false,FollowingCommandPaintingQualified=false,ThreatRevealTimingQualified=false,FirstWaitTransferNotCompared=1014,Rows=rows};
        File.WriteAllText(Path.Combine(output,"final-form-picture-check.json"),Json(result));Console.WriteLine("Final-form diagnostics: "+output);
        if(failed)throw new InvalidDataException("Final-form source picture/clock comparison failed; inspect report.");
        return result;
    }
}
