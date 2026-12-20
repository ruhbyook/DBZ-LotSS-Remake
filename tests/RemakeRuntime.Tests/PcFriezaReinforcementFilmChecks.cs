using System.Text.Json;
using System.Security.Cryptography;
using DbzLotss.RemakeRuntime;

internal static class PcFriezaReinforcementFilmChecks
{
    internal static object Run(PcContent content,string inputPath)
    {
        using var config=JsonDocument.Parse(File.ReadAllBytes(inputPath));var input=config.RootElement;var root=input.GetProperty("Root").GetString()!;
        string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes));
        var reports=new Dictionary<string,JsonElement>();
        foreach(var item in input.GetProperty("OriginalReports").EnumerateArray())
        {
            var path=item.GetProperty("Path").GetString()!;var bytes=File.ReadAllBytes(path);
            if(!Hash(bytes).Equals(item.GetProperty("Sha256").GetString(),StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Changed original arrival report.");
            using var report=JsonDocument.Parse(bytes);var v=report.RootElement;
            if(!v.GetProperty("passed").GetBoolean()||v.GetProperty("romSha256").GetString()!="f5226e5174e8eee85ff4700a99be8e35759f41419c97295c73dd33b3cd16010c"||v.GetProperty("nativeCoreSha256").GetString()!="ef64641eff824c8ca772b6e71ad144689d4d146f991da850bfa1eeb465125ab2")throw new InvalidDataException("Unqualified original arrival.");
            reports.Add(Path.GetFileName(Path.GetDirectoryName(path))!,v.Clone());
        }
        byte[] Original(string directory,int frame,string ext)
        {
            var b=File.ReadAllBytes(Path.Combine(root,directory,$"frame{frame:0000}."+ext));var row=reports[directory].GetProperty("rows").EnumerateArray().Single(x=>x.GetProperty("frame").GetInt32()==frame);
            if(!Hash(b).Equals(row.GetProperty(ext=="wram"?"wramSha256":"argbSha256").GetString(),StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Changed original arrival picture.");return b;
        }
        var seed=File.ReadAllBytes(input.GetProperty("Seed").GetString()!);
        if(!Hash(seed).Equals(input.GetProperty("SeedSha256").GetString(),StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Changed native command fixture.");
        var g=PcSession.LoadSave(content,System.Text.Encoding.UTF8.GetString(seed));g.State.TestAssisted=true;
        // Explicit survival components exercise the real public round/arrival owner.
        foreach(var p in g.State.Party){p.Hp=p.MaxHp=60000;p.Bp=10000;p.BattlePowerBackup=p.Bp;p.Status=0;}
        var enemy=g.State.Battle!.Enemies[0];enemy.Hp=enemy.MaxHp=60000;enemy.Bp=10000;enemy.Status=255;enemy.Ki=0;enemy.Attack=enemy.Defense=1;
        g.State.Hand[0]=new(1,8,0);g.CommitRound([new(g.PlanningPlayers.First(),0,0,0)]);
        while(g.State.Battle is{} b&&b.EventCursor<b.Events.Count)g.AdvanceEvent();
        if(g.State.Story!.Frieza!.Combat!.Phase!=PcFriezaCombatPhase.CallPiccolo)throw new InvalidDataException("Actual surviving round did not call Piccolo.");
        var futures=0;var guards=0;var rows=new List<object>();var film=new List<object>();
        void Step(Action<PcSession> action)
        {var s=g.Save();var copy=PcSession.Restore(content,s);if(copy.Save()!=s)throw new InvalidDataException("Noncanonical arrival predecessor.");action(g);action(copy);if(g.Save()!=copy.Save()||PcSession.Restore(content,g.Save()).Save()!=g.Save())throw new InvalidDataException("Divergent saved arrival future.");futures++;}
        int Difference(byte[] a,byte[] b)
        {if(a.Length!=256*239*4)return 256*239;var wrong=0;for(var at=0;at<a.Length;at+=4)if(a[at]>>3!=b[at+2]>>3||a[at+1]>>3!=b[at+1]>>3||a[at+2]>>3!=b[at]>>3)wrong++;return wrong;}
        int Word(byte[] b,int at)=>b[at]|b[at+1]<<8;
        void Ready(){while(g.DialogueTextRevealing)g.TickDialogueText(false);}
        void Compare(string name,string directory,int frame)
        {
            Ready();var ram=Original(directory,frame,"wram");g.State.Ticks=Word(ram,0x4f)-2-g.State.Story!.Frieza!.Combat!.DrawingClockOffset;
            g.State.FrameCounterOffset=unchecked((ushort)(Word(ram,0x51)-g.State.Ticks));
            var saved=g.Save();var pixels=PcDialogueRenderer.Compose(g,PcEarlyStoryRenderer.Render(g));if(g.Save()!=saved)throw new InvalidDataException("Drawing changed arrival state.");
            File.WriteAllBytes(Path.Combine(root,"native-"+name+".rgba"),pixels);rows.Add(new{Name=name,Directory=directory,Frame=frame,Different=Difference(pixels,Original(directory,frame,"argb32")),g.CurrentDialoguePage!.Text});
        }
        Compare("call-first","surviving-second-form-auto-source",2944);Step(x=>x.AdvanceDialogue());Compare("call-piccolo","surviving-second-form-auto-source",3648);
        Step(x=>x.AdvanceDialogue());Compare("call-empty","piccolo-arrives-source",704);
        if(g.CurrentDialoguePage!.Text!="")throw new InvalidDataException("Original empty confirmation omitted.");
        File.WriteAllText(Path.Combine(root,"native-empty-confirmation.pcsave.json"),g.Save());
        var beforeJoin=g.State.Party.Count;var retained=JsonSerializer.Serialize(g.State.Story!.Frieza!.Combat!.SuspendedBattle);
        Step(x=>x.AdvanceDialogue());
        if(g.State.Story!.Frieza!.Combat!.ReinforcementFrame!=0)throw new InvalidDataException("Complete arrival did not start.");
        var order=new[]{2}.Concat(g.State.FirstFriezaField!.ReviveOrder).ToArray();
        if(!g.State.Party.Skip(beforeJoin).Select(p=>p.RosterIdentity??p.Curve!.Value).SequenceEqual(order))throw new InvalidDataException("Wrong reinforcement roster/order.");
        foreach(var p in g.State.Party.Skip(beforeJoin))
        {var original=g.State.StoredParty.Single(x=>(x.RosterIdentity??x.Curve)==(p.RosterIdentity??p.Curve));if(p.Hp!=original.Hp||p.Ki!=original.Ki||p.Bp!=original.Bp)throw new InvalidDataException("Reinforcement resources changed.");}
        var resources=JsonSerializer.Serialize(new{g.State.Party,g.State.StoredParty,g.State.Inventory,g.State.Hand,g.State.AttackRandom,g.State.DefenseRandom,g.State.Zeni});
        var start=g.Save();File.WriteAllText(Path.Combine(root,"native-arrival-entry.pcsave.json"),start);
        void Reject(Action<PcSave> edit)
        {var state=JsonSerializer.Deserialize<PcSave>(g.Save())!;edit(state);try{PcSession.Restore(content,JsonSerializer.Serialize(state));}catch(InvalidDataException){guards++;return;}throw new InvalidDataException("Malformed arrival accepted.");}
        Reject(s=>s.Story!.Frieza!.Combat!.ReinforcementFrame=-1);Reject(s=>s.Story!.Frieza!.Combat!.ReinforcementFrame=224);
        Reject(s=>s.Story!.Frieza!.Combat!.Timer=5);Reject(s=>s.Story!.Frieza!.Combat!.Phase=PcFriezaCombatPhase.ReinforcementReturn);
        Reject(s=>s.Story!.Scene=null);Reject(s=>s.Story!.Frieza!.Combat!.InterventionComplete=true);
        for(var f=1;f<=224;f++)
        {
            var saved=g.Save();var pixels=PcEarlyStoryRenderer.Render(g);var ram=Original("complete-arrival-source",f,"wram");var different=Difference(pixels,Original("complete-arrival-source",f,"argb32"));
            if(g.Save()!=saved)throw new InvalidDataException("Arrival render mutated gameplay.");
            film.Add(new{Frame=f,Different=different,ClockMatch=unchecked((ushort)(g.State.Ticks+g.State.Story!.Frieza!.Combat!.DrawingClockOffset+2))==Word(ram,0x4f),CounterMatch=g.FrameCounter==Word(ram,0x51)});
            if(f==100)File.WriteAllText(Path.Combine(root,"native-arrival-middle.pcsave.json"),saved);
            Step(x=>x.TickStory());
            if(JsonSerializer.Serialize(new{g.State.Party,g.State.StoredParty,g.State.Inventory,g.State.Hand,g.State.AttackRandom,g.State.DefenseRandom,g.State.Zeni})!=resources||JsonSerializer.Serialize(g.State.Story!.Frieza!.Combat!.SuspendedBattle)!=retained)throw new InvalidDataException("Arrival replayed or changed battle resources.");
        }
        if(g.State.Story!.Frieza!.Combat!.Phase!=PcFriezaCombatPhase.ArrivalDialogue||g.DialogueTextRevealing)throw new InvalidDataException("Painted first arrival page was restarted.");
        Compare("arrival-hey","arrival-after-empty-page-source",704);Step(x=>x.AdvanceDialogue());Compare("arrival-piccolo","arrival-dialogue-pages-source",704);
        Step(x=>x.AdvanceDialogue());
        if(g.State.Battle is not{Encounter:84,Round:2}||!g.State.Story!.Frieza!.Combat!.InterventionComplete||JsonSerializer.Serialize(g.State.Battle)!=retained)throw new InvalidDataException("Arrival did not resume the same fight once.");
        File.WriteAllText(Path.Combine(root,"native-resumed-commands.pcsave.json"),g.Save());
        var legacy=JsonSerializer.Deserialize<PcSave>(start)!;legacy.Story!.Frieza!.Combat!.ReinforcementFrame=null;legacy.Story.Frieza.Combat.Timer=77;
        var old=PcSession.Restore(content,JsonSerializer.Serialize(legacy));var legacyTicks=0;
        while(old.FriezaReinforcementActive){var copy=PcSession.Restore(content,old.Save());old.TickStory();copy.TickStory();if(old.Save()!=copy.Save())throw new InvalidDataException("Legacy arrival diverges.");if(++legacyTicks>130)throw new InvalidDataException("Legacy arrival restarted.");}
        if(legacyTicks!=53||old.State.Dialogue?.Script!=272)throw new InvalidDataException("Legacy arrival has wrong remaining length.");
        var json=JsonSerializer.Serialize(new{Rows=rows,Film=film});using var result=JsonDocument.Parse(json);
        var passed=result.RootElement.GetProperty("Rows").EnumerateArray().All(v=>v.GetProperty("Different").GetInt32()==0)&&result.RootElement.GetProperty("Film").EnumerateArray().All(v=>v.GetProperty("Different").GetInt32()==0&&v.GetProperty("ClockMatch").GetBoolean()&&v.GetProperty("CounterMatch").GetBoolean());
        return new{Passed=passed,ConsecutivePictures=224,DialoguePictures=rows.Count,ComparedPixels=(224+rows.Count)*256*239,SavedFutures=futures,MalformedGuards=guards,LegacyRemainingTicks=legacyTicks,ActualNativeSurvivalRounds=1,ResourcesUnchanged=true,Rows=rows,Film=film,AssistedFixtures=true,EarnedCampaignClaim=false,NoGameWindow=true,NoAudioDevice=true};
    }
}
