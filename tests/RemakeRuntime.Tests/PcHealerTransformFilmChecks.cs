using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

internal static class PcHealerTransformFilmChecks
{
    internal static object Run(PcContent content,string directory)
    {
        directory=Path.GetFullPath(directory);var prefix=Path.Combine(directory,"native-"+content.Identity[..8]);var output=prefix;for(var attempt=2;Directory.Exists(output);attempt++)output=prefix+"-"+attempt;
        Directory.CreateDirectory(output);
        var source=Path.Combine(Path.GetDirectoryName(directory)!,"qa-namek-final-transition-20261202","kept-dende-physical-final-tail-source");
        using var report=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(source,"report.json")));var root=report.RootElement;
        if(!root.GetProperty("passed").GetBoolean()||root.GetProperty("romSha256").GetString()!="f5226e5174e8eee85ff4700a99be8e35759f41419c97295c73dd33b3cd16010c"||
            root.GetProperty("nativeCoreSha256").GetString()!="ef64641eff824c8ca772b6e71ad144689d4d146f991da850bfa1eeb465125ab2")throw new InvalidDataException("Unqualified healer scene reference.");
        var hashes=root.GetProperty("rows").EnumerateArray().ToDictionary(r=>r.GetProperty("frame").GetInt32(),r=>r.Clone());
        byte[] Read(int f,string ext)
        {
            var bytes=File.ReadAllBytes(Path.Combine(source,$"frame{f:0000}."+ext));
            if(!Convert.ToHexString(SHA256.HashData(bytes)).Equals(hashes[f].GetProperty(ext=="wram"?"wramSha256":"argbSha256").GetString(),StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Changed physical healer frame.");
            return bytes;
        }
        int W(byte[] b,int at)=>b[at]|b[at+1]<<8;int L(byte[] b,int at)=>W(b,at)|b[at+2]<<16;
        var seed=Path.Combine(Path.GetDirectoryName(directory)!,"qa-namek-final-transition-20261202","native-477DB76F-5","native-final-form-threat-first.pcsave.json");
        var game=PcSession.LoadSave(content,File.ReadAllText(seed));game.State.TestAssisted=true;var before=Read(1934,"wram");
        game.State.TextSpeed=before[0x1d0];
        game.State.Party=Enumerable.Range(0,before[0x1bb]).Select(i=>
        {
            var at=0xb00+32*i;var p=PcFighter.Create(content.Data,before[at+1],before[at+28],before[at+2]);
            p.Hp=W(before,at+3);p.Ki=W(before,at+5);p.Bp=L(before,at+7);p.MaxHp=W(before,at+10);p.MaxKi=W(before,at+12);p.Experience=L(before,at+15);
            p.BodyFlags=before[at];p.BattlePowerBackup=p.Bp;return p;
        }).ToList();
        var owner=game.State.Story!.ThirdFrieza!;owner.DendeThreat=true;
        var track=content.Data.Transformations!.Tracks.Single(t=>t.From==55&&t.Player==1);owner.Transformation=new(){From=55,Player=1,Clip=track.Clip};
        owner.OriginX=game.State.X=W(before,0x1a2);owner.OriginY=game.State.Y=W(before,0x1a4);
        game.State.Hand=Enumerable.Range(0,5).Select(i=>new PcCard(before[0x143+i*6],before[0x144+i*6],before[0x145+i*6])).ToList();
        game=PcSession.Restore(content,game.Save());var futures=0;var guards=0;var failed=false;var rows=new List<object>();
        string Json(object o)=>JsonSerializer.Serialize(o);
        void Step(Action<PcSession> action)
        {
            var saved=game.Save();var copy=PcSession.Restore(content,saved);if(copy.Save()!=saved)throw new InvalidDataException("Noncanonical healer state.");
            action(game);action(copy);if(game.Save()!=copy.Save()||PcSession.Restore(content,game.Save()).Save()!=game.Save())throw new InvalidDataException("Divergent healer future.");futures++;
        }
        void Align(int f)
        {
            var b=Read(f,"wram");game.State.FieldClockOffset=checked(W(b,0x4f)-2-(int)game.State.Ticks);
            game.State.FrameCounterOffset=unchecked((ushort)(W(b,0x51)-game.State.Ticks));game.State.ChaseField!.Counter=game.FrameCounter;
        }
        void Save(string name)=>File.WriteAllText(Path.Combine(output,"native-healer-"+name+".pcsave.json"),game.Save());
        int Differences(int f,byte[] native)
        {
            var expected=Read(f,"argb32");var count=0;for(var at=0;at<expected.Length;at+=4)
                if(at>=native.Length||(expected[at]>>3)!=(native[at+2]>>3)||(expected[at+1]>>3)!=(native[at+1]>>3)||(expected[at+2]>>3)!=(native[at]>>3))count++;
            return count;
        }
        void Compare(int f,bool caption=false)
        {
            var saved=game.Save();var picture=PcEarlyStoryRenderer.Render(game);if(caption)picture=PcDialogueRenderer.Compose(game,picture);
            if(game.Save()!=saved)throw new InvalidDataException("Healer drawing mutated gameplay.");
            var b=Read(f,"wram");var count=Differences(f,picture);var clock=unchecked((ushort)(game.FieldDrawClock+2))==W(b,0x4f);var counter=game.FrameCounter==W(b,0x51);
            rows.Add(new{SourceFrame=f,DifferentPixels=count,ClockMatch=clock,CounterMatch=counter});
            if(count!=0||!clock||!counter){if(!failed){File.WriteAllBytes(Path.Combine(output,"mismatch.rgba"),picture);Save("mismatch");}failed=true;}
            if(PcAudioCues.ForSession(game)!="music-2-01")throw new InvalidDataException("Healer scene lost battle music.");
        }
        while(game.DialogueTextRevealing)Step(g=>g.TickDialogueText(false));
        Align(1984);Save("threat-first");Compare(1984,true);
        Step(g=>g.AdvanceDialogue());while(game.DialogueTextRevealing)Step(g=>g.TickDialogueText(false));Align(2048);Save("threat-last");Compare(2048,true);
        var resources=Json(new{game.State.Party,game.State.StoredParty,game.State.Inventory,game.State.Hand,game.State.Zeni});
        Step(g=>g.AdvanceDialogue());
        if(game.ActiveTransformation is not{Healer:true,FullFrame:0}||game.State.Dialogue is not null)throw new InvalidDataException("Healer route retained the extra61 input gate.");
        Save("movie-first");
        void Reject(Action<PcSave> edit)
        {
            var bad=JsonSerializer.Deserialize<PcSave>(game.Save())!;edit(bad);
            try{PcSession.Restore(content,Json(bad));}catch(InvalidDataException){guards++;return;}throw new InvalidDataException("Malformed healer owner accepted.");
        }
        Reject(s=>s.Story!.ThirdFrieza!.Transformation!.FullFrame=838);
        Reject(s=>s.Story!.ThirdFrieza!.Transformation!.From=53);
        Reject(s=>s.Story!.ThirdFrieza!.DendeThreat=false);
        Reject(s=>s.Party.Single(p=>p.Id==97).Hp=0);
        Reject(s=>s.Story!.ThirdFrieza!.Transformation!.FullFrame=null);
        for(var f=2049;f<=2886;f++)
        {
            if(game.ActiveTransformation?.FullFrame!=f-2049)throw new InvalidDataException("Healer film skipped or repeated a picture.");
            Compare(f);if(f is 2349 or 2774 or 2886)Save("movie-"+f);
            Step(g=>{g.TickMotionAudioRelease();g.TickStory();});
            if(resources!=Json(new{game.State.Party,game.State.StoredParty,game.State.Inventory,game.State.Hand,game.State.Zeni}))throw new InvalidDataException("Transformation changed gameplay resources.");
        }
        Save("dende-entry");if(!game.DendeDeathActive||game.ActiveTransformation is not null)throw new InvalidDataException("Healer transformation lost the actual Dende event.");
        var entry=Read(2887,"wram");var savedEntry=game.State.Story!.ThirdFrieza!.DendeDeath!;
        if(savedEntry.Current.Memory[0x1d0]!=game.TextSpeed)throw new InvalidDataException("Dende scene lost the selected caption speed.");
        var privateClock=savedEntry.Current.Memory[0x4f]|savedEntry.Current.Memory[0x50]<<8;
        var privateCounter=savedEntry.Current.Memory[0x51]|savedEntry.Current.Memory[0x52]<<8;
        if(privateClock!=W(entry,0x4f)||privateCounter!=W(entry,0x51))throw new InvalidDataException("Dende private clock did not inherit the actual transformation clock.");
        var entryDifferent=Differences(2887,PcTransformationRenderer.Render(game));Compare(2887);
        File.WriteAllBytes(Path.Combine(output,"dende-entry-diagnostic.rgba"),PcTransformationRenderer.Render(game));
        var deathTicks=0;
        while(game.DendeDeathActive)
        {
            if(++deathTicks>2400)throw new InvalidDataException("Dende continuation exceeded its bound.");
            if(game.DendeDeathNeedsConfirmation&&deathTicks%2==0)Save("dende-wait-"+deathTicks);
            Step(g=>{if(g.DendeDeathNeedsConfirmation)g.ConfirmDendeDeath();g.TickMotionAudioRelease();g.TickStory();});
        }
        Save("after");
        if(game.State.Battle is not{Encounter:110,Round:2}||game.State.Party.Any(p=>(p.RosterIdentity??p.Curve)==11)||game.State.StoredParty.Single(p=>(p.RosterIdentity??p.Curve)==11).Hp!=0)throw new InvalidDataException("Healer suffix lost original KO storage/fresh encounter110.");
        var result=new{Passed=!failed,ComparedFrames=rows.Count,ExactSavedFutures=futures,MalformedGuards=guards,FullRgb555=true,ExcludedPixels=0,SourceRange=new[]{2049,2886},
            PartyResourcesUnchanged=true,ExtraTransformationConfirmation=false,PrivateClockHandoff=true,DendeContinuationTicks=deathTicks,DendeEntryDifferentPixels=entryDifferent,
            DendeFullPictureQualified=false,ThreatRevealTimingQualified=false,SourcePartyAndHandComponent=true,ExactBattleRngClaim=false,NewPcmTimingQualified=false,Output=output,Rows=rows};
        File.WriteAllText(Path.Combine(output,"healer-picture-check.json"),Json(result));
        if(failed)throw new InvalidDataException("Healer transformation picture/clock mismatch; inspect "+output);
        return result;
    }
}
