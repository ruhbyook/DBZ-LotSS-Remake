using System.Text.Json;
using System.Security.Cryptography;
using DbzLotss.RemakeRuntime;

internal static class PcFriezaWithdrawalChecks
{
    internal static object Run(PcContent content,string inputPath)
    {
        using var config=JsonDocument.Parse(File.ReadAllBytes(inputPath));var input=config.RootElement;var root=input.GetProperty("Root").GetString()!;
        string Json(object x)=>JsonSerializer.Serialize(x);string Hash(byte[] b)=>Convert.ToHexString(SHA256.HashData(b));
        var reports=new Dictionary<string,JsonElement>();
        foreach(var item in input.GetProperty("OriginalReports").EnumerateArray())
        {var path=item.GetProperty("Path").GetString()!;var bytes=File.ReadAllBytes(path);if(!Hash(bytes).Equals(item.GetProperty("Sha256").GetString(),StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Changed source withdrawal report.");using var report=JsonDocument.Parse(bytes);var v=report.RootElement;if(!v.GetProperty("passed").GetBoolean()||v.GetProperty("romSha256").GetString()!="f5226e5174e8eee85ff4700a99be8e35759f41419c97295c73dd33b3cd16010c"||v.GetProperty("nativeCoreSha256").GetString()!="ef64641eff824c8ca772b6e71ad144689d4d146f991da850bfa1eeb465125ab2")throw new InvalidDataException("Unqualified original withdrawal.");reports.Add(Path.GetFileName(Path.GetDirectoryName(path))!,v.Clone());}
        byte[] Original(string directory,int frame,string ext)
        {var bytes=File.ReadAllBytes(Path.Combine(root,directory,$"frame{frame:0000}."+ext));var row=reports[directory].GetProperty("rows").EnumerateArray().Single(x=>x.GetProperty("frame").GetInt32()==frame);if(!Hash(bytes).Equals(row.GetProperty(ext=="wram"?"wramSha256":"argbSha256").GetString(),StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Changed source picture/record.");return bytes;}
        int Word(byte[] b,int at)=>b[at]|b[at+1]<<8;int Long(byte[] b,int at)=>Word(b,at)|b[at+2]<<16;
        var seed=File.ReadAllBytes(input.GetProperty("Seed").GetString()!);if(!Hash(seed).Equals(input.GetProperty("SeedSha256").GetString(),StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Changed native withdrawal seed.");
        var sourceBefore=Original("withdrawal-threshold-source",64,"wram");PcSession? chosen=null;
        for(var random=0;random<32;random++)
        {
            var candidate=PcSession.LoadSave(content,System.Text.Encoding.UTF8.GetString(seed));candidate.State.TestAssisted=true;candidate.State.AttackRandom=(ushort)random;
            candidate.State.Inventory=Enumerable.Range(0,sourceBefore[0x1B2]).Select(i=>new PcInventoryItem(sourceBefore[0x100+i*2],sourceBefore[0x101+i*2])).ToList();
            if(candidate.State.EnemyCardIdentities[0]!=53)throw new InvalidDataException("Unpaid second-form save did not retain original reward identity53.");
            for(var i=0;i<candidate.State.Party.Count;i++)
            {
                var p=candidate.State.Party[i];var at=i<4?0xB00+i*32:0x2800+(p.RosterIdentity??p.Curve!.Value)*32;
                p.Level=sourceBefore[at+2];p.Hp=i<4?Word(sourceBefore,at+3):0;p.Ki=Word(sourceBefore,at+5);p.Bp=Long(sourceBefore,at+7);p.MaxHp=Word(sourceBefore,at+10);p.MaxKi=Word(sourceBefore,at+12);p.Experience=Long(sourceBefore,at+15);p.BodyFlags=(byte)(i<4?192:128);p.Unavailable=false;p.Status=0;
                p.BattlePowerBackup=Long(sourceBefore,0x2800+(p.RosterIdentity??p.Curve!.Value)*32+7);
            }
            candidate.State.Hand[0]=new(1,8,0);candidate.State.Battle!.Enemies[0].Bp=Long(sourceBefore,0xE07);candidate.State.Battle.Enemies[0].MaxHp=Word(sourceBefore,0xE0A);candidate.State.Battle.Enemies[0].Attack=sourceBefore[0xE14];candidate.State.Battle.Enemies[0].Defense=sourceBefore[0xE15];candidate.State.Battle.Enemies[0].Style=sourceBefore[0xE16];candidate.State.Battle.Enemies[0].Hp=21;candidate.State.Battle.Enemies[0].Status=255;candidate.State.Battle.Enemies[0].Ki=0;
            candidate.CommitRound([new(0,0,0,0)]);while(candidate.State.Battle is{} b&&b.EventCursor<b.Events.Count)candidate.AdvanceEvent();
            if(candidate.State.Phase==PcPhase.Victory&&candidate.State.Battle!.Enemies[0].Hp==20){chosen=candidate;break;}
        }
        var g=chosen??throw new InvalidDataException("Native attack did not reach the surviving20HP threshold.");var futures=0;var guards=0;
        void Step(Action<PcSession> action)
        {var saved=g.Save();var copy=PcSession.Restore(content,saved);if(copy.Save()!=saved)throw new InvalidDataException("Noncanonical withdrawal predecessor.");action(g);action(copy);if(g.Save()!=copy.Save()||PcSession.Restore(content,g.Save()).Save()!=g.Save())throw new InvalidDataException("Divergent withdrawal future.");futures++;}
        void Reject(Action<PcSave> edit)
        {var s=JsonSerializer.Deserialize<PcSave>(g.Save())!;edit(s);try{PcSession.Restore(content,Json(s));}catch(InvalidDataException){guards++;return;}throw new InvalidDataException("Malformed withdrawal accepted.");}
        var xp=g.State.Party.Select(p=>p.Experience).ToArray();var stock=g.State.Inventory.Count;Step(x=>x.CompleteVictory());
        if(g.State.Story!.Frieza!.Combat is not{Phase:PcFriezaCombatPhase.DropReceipt,RewardExperience:8000,PendingDrop:14}||!g.State.Party.Select(p=>p.Experience).SequenceEqual(xp)||g.State.Inventory.Count!=stock+1)throw new InvalidDataException("Shenron receipt/8000XP order differs.");
        File.WriteAllText(Path.Combine(root,"native-new-reward-receipt.pcsave.json"),g.Save());Reject(s=>s.Story!.Frieza!.Combat!.RewardExperience=10000);
        var legacy=JsonSerializer.Deserialize<PcSave>(g.Save())!;legacy.Story!.Frieza!.Combat!.RewardExperience=null;legacy.Dialogue!.Money=10000;legacy.EnemyCardIdentities[0]=54;var old=PcSession.Restore(content,Json(legacy));
        File.WriteAllText(Path.Combine(root,"native-legacy-reward-receipt.pcsave.json"),old.Save());
        while(old.State.Dialogue is not null){old.AdvanceDialogue();}
        if(!old.State.Party.Take(4).Select((p,i)=>p.Experience==xp[i]+10000).All(v=>v))throw new InvalidDataException("Older already displayed receipt changed amount.");
        for(var i=0;g.State.Story.Frieza.Combat.Phase==PcFriezaCombatPhase.DropReceipt;i++){if(i>20)throw new InvalidDataException("Reward receipt stalled.");Step(x=>x.AdvanceDialogue());}
        if(!g.State.Party.Take(4).Select((p,i)=>p.Experience==xp[i]+8000).All(v=>v)||!g.State.Party.Skip(4).Select((p,i)=>p.Experience==xp[i+4]).All(v=>v))throw new InvalidDataException("Wrong earned XP or dead-fighter reward.");
        var after=Original("withdrawal-dialogue-source",704,"wram");var recordDifferences=new List<object>();
        for(var i=0;i<4;i++)
        {var p=g.State.Party[i];var at=0xB00+i*32;var actual=new{p.Id,p.Level,p.Hp,p.Ki,p.Bp,p.MaxHp,p.MaxKi,p.Experience};var expected=new{Id=(int)after[at+1],Level=(int)after[at+2],Hp=Word(after,at+3),Ki=Word(after,at+5),Bp=(long)Long(after,at+7),MaxHp=Word(after,at+10),MaxKi=Word(after,at+12),Experience=Long(after,at+15)};if(Json(actual)!=Json(expected))recordDifferences.Add(new{Actual=actual,Expected=expected});}
        int Difference(byte[] a,byte[] b,int end=256*239)
        {if(a.Length!=256*239*4)return end;var wrong=0;for(var i=0;i<end;i++){var at=i*4;if(a[at]>>3!=b[at+2]>>3||a[at+1]>>3!=b[at+1]>>3||a[at+2]>>3!=b[at]>>3)wrong++;}return wrong;}
        var pages=new List<object>();var speechBounded=true;
        void Compare(string name,string directory,int frame)
        {
            while(g.DialogueTextRevealing)g.TickDialogueText(false);var ram=Original(directory,frame,"wram");g.State.Ticks=Word(ram,0x4f)-2-g.State.FieldClockOffset.GetValueOrDefault();g.State.FrameCounterOffset=unchecked((ushort)(Word(ram,0x51)-g.State.Ticks));
            var before=g.Save();var field=g.State.Story?.Map24 is not null?PcEarlyStoryRenderer.Render(g):PcFieldRenderer.Render(g,height:239);var pixels=PcDialogueRenderer.Compose(g,field);if(g.Save()!=before)throw new InvalidDataException("Withdrawal drawing mutated state.");if(name=="withdrawal-speech")for(var y=0;y<239;y++)for(var x=0;x<256;x++)if(y<143||x<16||x>=240){var at=(y*256+x)*4;if(!pixels.AsSpan(at,4).SequenceEqual(field.AsSpan(at,4)))speechBounded=false;}File.WriteAllBytes(Path.Combine(root,"native-"+name+".rgba"),pixels);pages.Add(new{Name=name,Directory=directory,Frame=frame,Different=Difference(pixels,Original(directory,frame,"argb32")),UpperDifferent=Difference(pixels,Original(directory,frame,"argb32"),256*143),g.CurrentDialoguePage!.Text});
        }
        Compare("withdrawal-speech","withdrawal-dialogue-source",704);File.WriteAllText(Path.Combine(root,"native-withdrawal-speech.pcsave.json"),g.Save());
        Step(x=>x.AdvanceDialogue());while(g.StoryNeedsTicks)Step(x=>x.TickStory());Compare("party-dende","withdrawal-dialogue-source",1408);
        Step(x=>x.AdvanceDialogue());Compare("party-gohan-0","withdrawal-dialogue-source",2112);Step(x=>x.AdvanceDialogue());Compare("party-gohan-1","withdrawal-dialogue-source",2816);
        Step(x=>x.AdvanceDialogue());Compare("party-caption","map24-return-film-source",704);
        File.WriteAllText(Path.Combine(root,"native-before-map24.pcsave.json"),g.Save());
        var priorParty=g.State.Party.Select(p=>JsonSerializer.Deserialize<PcFighter>(Json(p))!).ToArray();var ready=priorParty.Where(p=>p.ToRecord(content.Data).SlotFlags>=192).ToArray();var inventory=Json(g.State.Inventory);var rebuiltInventory=Json(g.State.Inventory.Select(item=>{var attr=content.Data.Items.Single(x=>x.Id==item.Id).Attributes;return item with{Attributes=(byte)(attr|((attr&0xC0)==0x80?1:0))};}).ToList());var hand=Json(g.State.Hand);var randoms=(g.State.AttackRandom,g.State.DefenseRandom);
        Step(x=>x.AdvanceDialogue());if(g.State.Story?.Frieza?.Combat?.Phase!=PcFriezaCombatPhase.SceneRequest)throw new InvalidDataException("Missing map24 handoff.");Step(x=>x.TickStory());if(g.State.Story?.Map24?.EntryFrame!=0)throw new InvalidDataException("Complete map transition did not begin at the narrative acknowledgement.");
        File.WriteAllText(Path.Combine(root,"native-map24-entry.pcsave.json"),g.Save());Reject(s=>s.Story!.Map24!.EntryFrame=-1);Reject(s=>s.Story!.Map24!.EntryFrame=257);Reject(s=>s.Story!.Map24!.Phase=PcMap24Phase.FadeIn);Reject(s=>s.Story!.Map24!.Timer=1);
        File.WriteAllText(Path.Combine(root,"withdrawal-interim.json"),Json(new{OriginalResourceDifferences=recordDifferences,Pages=pages}));
        var film=new List<object>();
        for(var f=0;f<256;f++)
        {
            var ram=Original("map24-return-film-source",705+f,"wram");var pixels=PcEarlyStoryRenderer.Render(g);film.Add(new{Frame=f,Different=Difference(pixels,Original("map24-return-film-source",705+f,"argb32")),ClockMatch=unchecked((ushort)(g.FieldDrawClock+2))==Word(ram,0x4f),CounterMatch=g.FrameCounter==Word(ram,0x51)});
            if(f==100)File.WriteAllText(Path.Combine(root,"native-map24-middle.pcsave.json"),g.Save());Step(x=>x.TickStory());
            if(Json(g.State.Inventory)!=(g.State.Story!.Map24!.EntryFrame>=content.Data.FirstFrieza.Map24Film!.RestoreFrame?rebuiltInventory:inventory)||Json(g.State.Hand)!=hand||(g.State.AttackRandom,g.State.DefenseRandom)!=randoms)throw new InvalidDataException("Map transition changed stock/cards/random state.");
        }
        if(g.State.Story?.Map24 is not{Phase:PcMap24Phase.Introduction,EntryFrame:256}||g.DialogueTextRevealing||g.State.Map!=24||g.State.X!=896||g.State.Y!=2008||Json(g.State.Party)!=Json(ready))throw new InvalidDataException("Incorrect ready-party restoration or painted introduction.");
        Compare("map24-introduction","map24-return-film-source",1408);File.WriteAllText(Path.Combine(root,"native-map24-introduction.pcsave.json"),g.Save());
        Step(x=>x.AdvanceDialogue());if(g.State.Story is not null||g.State.Phase!=PcPhase.Field)throw new InvalidDataException("Map24 did not release normal field control.");
        File.WriteAllText(Path.Combine(root,"native-map24-field.pcsave.json"),g.Save());
        var legacyMap=PcSession.Restore(content,File.ReadAllText(Path.Combine(root,"native-before-map24.pcsave.json")));var data=content.Data.FirstFrieza.Map24Film;content.Data.FirstFrieza.Map24Film=null;
        try{legacyMap.AdvanceDialogue();legacyMap.TickStory();}finally{content.Data.FirstFrieza.Map24Film=data;}
        var legacyTicks=0;while(legacyMap.StoryNeedsTicks){var copy=PcSession.Restore(content,legacyMap.Save());legacyMap.TickStory();copy.TickStory();if(copy.Save()!=legacyMap.Save())throw new InvalidDataException("Legacy map transition diverges.");if(++legacyTicks>66)throw new InvalidDataException("Legacy map transition restarted.");}
        if(legacyTicks!=66||legacyMap.State.Dialogue?.Script!=261)throw new InvalidDataException("Legacy map continuation changed.");
        var json=Json(new{Pages=pages,Film=film});using var result=JsonDocument.Parse(json);var safePages=result.RootElement.GetProperty("Pages").EnumerateArray().All(v=>v.GetProperty("Name").GetString()=="withdrawal-speech"?v.GetProperty("UpperDifferent").GetInt32()==0:v.GetProperty("Different").GetInt32()==0);var filmGood=result.RootElement.GetProperty("Film").EnumerateArray().All(v=>v.GetProperty("Different").GetInt32()==0&&v.GetProperty("ClockMatch").GetBoolean()&&v.GetProperty("CounterMatch").GetBoolean());
        return new{Passed=filmGood&&safePages&&recordDifferences.Count==0,RewardExperience=8000,SurvivingEnemyHp=20,ShenronDrop=14,OriginalResourceDifferences=recordDifferences,ConsecutivePictures=256,SavedFutures=futures,MalformedGuards=guards,LegacyRewardExperience=10000,LegacyMapTicks=legacyTicks,Pages=pages,Film=film,AssistedFixtures=true,EarnedCampaignClaim=false,PlayerFilesChanged=false};
    }
}
