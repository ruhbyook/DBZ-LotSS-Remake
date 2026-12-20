using System.Text.Json;
using System.Security.Cryptography;
using DbzLotss.RemakeRuntime;

internal static class PcNamekFusionFilmChecks
{
    internal static object Run(PcContent content,string inputPath)
    {
        using var config=JsonDocument.Parse(File.ReadAllBytes(inputPath));var input=config.RootElement;var root=input.GetProperty("Root").GetString()!;
        string Json(object x)=>JsonSerializer.Serialize(x);string Hash(byte[] b)=>Convert.ToHexString(SHA256.HashData(b));
        var reports=new Dictionary<string,JsonElement>();
        foreach(var item in input.GetProperty("OriginalReports").EnumerateArray())
        {
            var path=item.GetProperty("Path").GetString()!;var bytes=File.ReadAllBytes(path);
            if(!Hash(bytes).Equals(item.GetProperty("Sha256").GetString(),StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Changed original fusion report.");
            using var report=JsonDocument.Parse(bytes);var v=report.RootElement;
            if(!v.GetProperty("passed").GetBoolean()||v.GetProperty("romSha256").GetString()!="f5226e5174e8eee85ff4700a99be8e35759f41419c97295c73dd33b3cd16010c"||v.GetProperty("nativeCoreSha256").GetString()!="ef64641eff824c8ca772b6e71ad144689d4d146f991da850bfa1eeb465125ab2")throw new InvalidDataException("Unqualified original fusion.");
            reports.Add(Path.GetFileName(Path.GetDirectoryName(path))!,v.Clone());
        }
        byte[] Original(string directory,int frame,string ext)
        {
            var bytes=File.ReadAllBytes(Path.Combine(root,directory,$"frame{frame:0000}."+ext));
            var row=reports[directory].GetProperty("rows").EnumerateArray().Single(x=>x.GetProperty("frame").GetInt32()==frame);
            if(!Hash(bytes).Equals(row.GetProperty(ext=="wram"?"wramSha256":"argbSha256").GetString(),StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Changed source fusion picture/record.");
            return bytes;
        }
        int Word(byte[] b,int at)=>b[at]|b[at+1]<<8;int Long(byte[] b,int at)=>Word(b,at)|b[at+2]<<16;
        var seed=File.ReadAllBytes(input.GetProperty("Seed").GetString()!);
        if(!Hash(seed).Equals(input.GetProperty("SeedSha256").GetString(),StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Changed fusion seed.");
        var g=PcSession.LoadSave(content,System.Text.Encoding.UTF8.GetString(seed));g.State.TestAssisted=true;g.State.X=1660;g.State.Y=1168;g.State.Facing=1;g.State.LastMovedTick=8;
        var before=Original("fusion-owned-pages-source",4224,"wram");
        for(var i=0;i<g.State.Party.Count;i++)
        {
            var p=g.State.Party[i];var at=0xB00+i*32;p.Id=before[at+1];p.Level=before[at+2];p.Hp=Word(before,at+3);p.Ki=Word(before,at+5);p.Bp=Long(before,at+7);p.MaxHp=Word(before,at+10);p.MaxKi=Word(before,at+12);p.Experience=Long(before,at+15);p.BodyFlags=192;p.Unavailable=false;
            p.BattlePowerBackup=Long(before,0x2800+(p.RosterIdentity??p.Curve!.Value)*32+7);
        }
        var futures=0;var guards=0;
        void Step(Action<PcSession> action)
        {var saved=g.Save();var copy=PcSession.Restore(content,saved);if(copy.Save()!=saved)throw new InvalidDataException("Noncanonical fusion predecessor.");action(g);action(copy);if(copy.Save()!=g.Save()||PcSession.Restore(content,g.Save()).Save()!=g.Save())throw new InvalidDataException("Divergent fusion future.");futures++;}
        void Reject(Action<PcSave> edit)
        {var s=JsonSerializer.Deserialize<PcSave>(g.Save())!;edit(s);try{PcSession.Restore(content,Json(s));}catch(InvalidDataException){guards++;return;}throw new InvalidDataException("Malformed fusion continuation accepted.");}
        void Reveal(){if(g.State.Dialogue?.Reveal is{} r){r.Cursor=g.CurrentDialoguePage!.Text.Length;r.TailTicks=0;r.Pace=0;}}
        void Align(byte[] b){g.State.FieldClockOffset=checked(Word(b,0x4f)-2-(int)g.State.Ticks);g.State.FrameCounterOffset=unchecked((ushort)(Word(b,0x51)-g.State.Ticks));}
        int Difference(byte[] pixels,byte[] original)
        {if(pixels.Length!=256*239*4)throw new InvalidDataException("Cropped fusion picture.");var count=0;for(var at=0;at<pixels.Length;at+=4)if((pixels[at]>>3)!=(original[at+2]>>3)||(pixels[at+1]>>3)!=(original[at+1]>>3)||(pixels[at+2]>>3)!=(original[at]>>3))count++;return count;}
        var pages=new List<object>();var film=new List<object>();var resources=new List<object>();
        void Compare(string name,string directory,int frame,int choice=0)
        {
            Reveal();Align(Original(directory,frame,"wram"));var pixels=PcDialogueRenderer.Compose(g,PcEarlyStoryRenderer.Render(g),choice);
            var difference=Difference(pixels,Original(directory,frame,"argb32"));pages.Add(new{Name=name,Different=difference});File.WriteAllBytes(Path.Combine(root,"native-"+name+".rgba"),pixels);
        }
        void Records(string name,string directory,int frame)
        {
            var b=Original(directory,frame,"wram");var expected=new List<object>();var actual=new List<object>();
            for(var i=0;i<8;i++){var at=0xb00+i*32;if(b[at]<128)continue;expected.Add(new{Id=(int)b[at+1],Level=(int)b[at+2],Hp=Word(b,at+3),Ki=Word(b,at+5),Bp=(long)Long(b,at+7),MaxHp=Word(b,at+10),MaxKi=Word(b,at+12),Experience=Long(b,at+15)});}
            foreach(var p in g.State.Party)actual.Add(new{p.Id,p.Level,p.Hp,p.Ki,p.Bp,p.MaxHp,p.MaxKi,p.Experience});
            resources.Add(new{Name=name,Match=Json(actual)==Json(expected),Actual=actual,Expected=expected});
        }
        Step(x=>x.Talk());while(g.State.Story?.NamekFusion is null){if(g.State.Dialogue is null)throw new InvalidDataException("Public Namekian Talk stalled.");Step(x=>x.AdvanceDialogue());}
        for(var i=0;i<6;i++){Compare("greeting-"+i,"fusion-owned-pages-source",(i+1)*704);if(i<5)Step(x=>x.AdvanceDialogue());}
        Records("before","fusion-owned-pages-source",4224);File.WriteAllText(Path.Combine(root,"native-last-fusion-page.pcsave.json"),g.Save());
        Step(x=>x.AdvanceDialogue());Align(Original("namekian-flash-source",1,"wram"));Reject(s=>s.Story!.NamekFusion!.Timer=190);Reject(s=>s.Story!.NamekFusion!.Cadence=0);
        for(var f=1;f<=190;f++)
        {
            var ram=Original("namekian-flash-source",f,"wram");var pixels=PcEarlyStoryRenderer.Render(g);var diff=Difference(pixels,Original("namekian-flash-source",f,"argb32"));
            film.Add(new{Part="Namekians",Frame=f,Different=diff,ClockMatch=unchecked((ushort)(g.FieldDrawClock+2))==Word(ram,0x4f),CounterMatch=g.FrameCounter==Word(ram,0x51)});
            if(diff!=0&&f is 1 or 24 or 28 or 141 or 181)File.WriteAllBytes(Path.Combine(root,$"native-first-{f}.rgba"),pixels);Step(x=>x.TickStory());
        }
        Records("after-namekians","namekian-flash-source",704);Compare("dende-offer","namekian-flash-source",704);
        if(g.InlineDialogueChoice is not{Kind:31,Pending:true})throw new InvalidDataException("Dende decision lost its inline page.");
        Step(x=>x.AdvanceDialogue());Compare("dende-cursor","namekian-flash-source",704);File.WriteAllText(Path.Combine(root,"native-dende-choice.pcsave.json"),g.Save());
        var choiceSave=g.Save();Step(x=>x.ChooseDialogue(1));while(g.StoryNeedsTicks)Step(x=>x.TickStory());Compare("keep-dende","keep-dende-correct-source",736);Records("keep-dende","keep-dende-correct-source",736);
        Step(x=>x.AdvanceDialogue());Reveal();Step(x=>x.AdvanceDialogue());if(g.State.Story is not null||g.State.Party.All(p=>p.Curve!=11))throw new InvalidDataException("Keep Dende did not return intact.");
        File.WriteAllText(Path.Combine(root,"native-keep-dende-field.pcsave.json"),g.Save());
        g=PcSession.Restore(content,choiceSave);g.State.StoryFlags.Remove("quest:7");Step(x=>x.ChooseDialogue(0));Align(Original("regular-fusion-source",1,"wram"));Reject(s=>s.Story!.NamekFusion!.Timer=192);
        for(var f=1;f<=192;f++)
        {
            var ram=Original("regular-fusion-source",f,"wram");var diff=Difference(PcEarlyStoryRenderer.Render(g),Original("regular-fusion-source",f,"argb32"));
            film.Add(new{Part="RegularDende",Frame=f,Different=diff,ClockMatch=unchecked((ushort)(g.FieldDrawClock+2))==Word(ram,0x4f),CounterMatch=g.FrameCounter==Word(ram,0x51)});Step(x=>x.TickStory());
        }
        Compare("regular-result","regular-fusion-source",704);Records("regular-result","regular-fusion-source",704);File.WriteAllText(Path.Combine(root,"native-regular-result.pcsave.json"),g.Save());Reveal();Step(x=>x.AdvanceDialogue());if(g.State.Story is not null)throw new InvalidDataException("Regular fusion did not return control.");
        g=PcSession.Restore(content,choiceSave);Align(Original("special-fusion-film-source",1,"wram"));Step(x=>x.ChooseDialogue(0));Align(Original("special-fusion-film-source",1,"wram"));
        Reject(s=>s.Story!.NamekFusion!.Timer=591);Reject(s=>s.Story!.NamekFusion!.Cadence=0);Reject(s=>s.StoryFlags.Add("quest:3"));
        for(var f=1;f<=591;f++)
        {
            var ram=Original("special-fusion-film-source",f,"wram");var pixels=PcEarlyStoryRenderer.Render(g);var diff=Difference(pixels,Original("special-fusion-film-source",f,"argb32"));
            film.Add(new{Part="Dende",Frame=f,Different=diff,ClockMatch=unchecked((ushort)(g.FieldDrawClock+2))==Word(ram,0x4f),CounterMatch=g.FrameCounter==Word(ram,0x51)});
            if(diff!=0&&f is 1 or 12 or 32 or 544 or 558 or 582)File.WriteAllBytes(Path.Combine(root,$"native-special-{f}.rgba"),pixels);
            if(f==250)File.WriteAllText(Path.Combine(root,"native-special-middle.pcsave.json"),g.Save());Step(x=>x.TickStory());
        }
        Compare("special-result","special-fusion-film-source",704);Records("special-result","special-fusion-film-source",704);
        File.WriteAllText(Path.Combine(root,"native-special-result.pcsave.json"),g.Save());
        for(var i=0;i<3;i++){Reveal();Step(x=>x.AdvanceDialogue());}if(g.State.Story is not null||g.State.Party.Any(p=>p.Curve==11))throw new InvalidDataException("Fusion did not return without Dende.");
        File.WriteAllText(Path.Combine(root,"native-fused-field.pcsave.json"),g.Save());
        var legacy=JsonSerializer.Deserialize<PcSave>(File.ReadAllText(Path.Combine(root,"native-last-fusion-page.pcsave.json")))!;legacy.Story!.NamekFusion!.Cadence=0;g=PcSession.Restore(content,Json(legacy));Step(x=>x.AdvanceDialogue());while(g.StoryNeedsTicks)Step(x=>x.TickStory());Step(x=>x.AdvanceDialogue());Step(x=>x.ChooseDialogue(0));while(g.State.Story!.NamekFusion!.Phase!=PcNamekFusionPhase.Flash)Step(x=>x.TickStory());for(var i=0;i<77;i++)Step(x=>x.TickStory());
        var legacyBefore=Json(g.State.Party);var legacyRemaining=0;while(g.StoryNeedsTicks){Step(x=>x.TickStory());legacyRemaining++;}if(legacyRemaining!=37||Json(g.State.Party)!=legacyBefore)throw new InvalidDataException("Legacy fusion replayed its award or restarted.");
        var json=Json(new{Pages=pages,Film=film,Resources=resources});using var result=JsonDocument.Parse(json);
        var passed=result.RootElement.GetProperty("Pages").EnumerateArray().All(v=>v.GetProperty("Different").GetInt32()==0)&&result.RootElement.GetProperty("Film").EnumerateArray().All(v=>v.GetProperty("Different").GetInt32()==0&&v.GetProperty("ClockMatch").GetBoolean()&&v.GetProperty("CounterMatch").GetBoolean())&&result.RootElement.GetProperty("Resources").EnumerateArray().All(v=>v.GetProperty("Match").GetBoolean());
        return new{Passed=passed,Pages=pages,Film=film,Resources=resources,SavedFutures=futures,MalformedGuards=guards,LegacyRemainingTicks=legacyRemaining,AssistedFixtures=true,EarnedCampaignClaim=false,PlayerFilesChanged=false};
    }
}
