using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

internal static class PcNamekNoGokuEndingChecks
{
    internal static object Run(PcContent content,string directory,string reportPath,string? continuation=null)
    {
        var root=Path.GetFullPath(directory);var output=Path.GetFullPath(reportPath)+".files";if(File.Exists(reportPath)||Directory.Exists(output))throw new IOException("Preserve prior no-Goku ending evidence.");Directory.CreateDirectory(output);
        var g=PcSession.LoadSave(content,File.ReadAllText(continuation??Path.Combine(root,"native-round-roster-1.json.files/piccolo-continues.pcsave.json")));
        // Declared public finishing-hit component after the actual native
        // continuation regression. No earned victory or reward-video claim.
        g.State.Battle!.Enemies[0].Hp=0;g.State.Phase=PcPhase.Victory;g.CompleteVictory();
        while(g.State.Battle?.RewardReceipt is not null)g.AdvanceEvent();
        for(var i=0;g.State.Dialogue is not null&&i<32;i++)g.AdvanceDialogue();
        if(g.State.Story?.FinalFrieza is not{Phase:PcFinalFriezaPhase.EndingRequest})throw new InvalidDataException("Piccolo's win did not request the ending.");
        g.TickStory();if(g.ActiveEnding is not{Mask:4,FirstCredits:not null}||g.State.Party[0].Hp!=0)throw new InvalidDataException("The no-Goku victory has the wrong survivors.");
        File.WriteAllText(Path.Combine(output,"start.pcsave.json"),g.Save());var samples=new List<(string Source,int Frame,int Counter,string Sha)>();
        foreach(var name in new[]{"goku-out-victory-source","goku-out-credits-source","goku-out-end-source"})
        {
            using var doc=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(root,name,"report.json")));var r=doc.RootElement;
            if(!r.GetProperty("passed").GetBoolean()||r.GetProperty("romSha256").GetString()!="f5226e5174e8eee85ff4700a99be8e35759f41419c97295c73dd33b3cd16010c"||r.GetProperty("nativeCoreSha256").GetString()!="ef64641eff824c8ca772b6e71ad144689d4d146f991da850bfa1eeb465125ab2")throw new InvalidDataException("Changed no-Goku ending authority.");
            foreach(var row in r.GetProperty("rows").EnumerateArray())
            {
                var f=row.GetProperty("frame").GetInt32();var m=File.ReadAllBytes(Path.Combine(root,name,$"frame{f:0000}.wram"));if(!Convert.ToHexString(SHA256.HashData(m)).Equals(row.GetProperty("wramSha256").GetString(),StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Changed original ending observation.");
                var t=m[0x73]|m[0x74]<<8;if(m[0x24]==17&&m[0x25]==3&&m[0x82]==4&&t<8192)samples.Add((name,f,t,row.GetProperty("argbSha256").GetString()!));
            }
        }
        var rows=new List<object>();var failures=0;var futures=0;var recorded=new HashSet<int>();
        foreach(var group in samples.GroupBy(s=>s.Counter).OrderBy(s=>s.Key))
        {
            while(g.ActiveEnding!.Counter<group.Key)g.TickStory();var before=g.Save();var actual=PcEarlyStoryRenderer.Render(g);if(g.Save()!=before)throw new InvalidDataException("Ending drawing changed its saved state.");
            foreach(var sample in group)
            {
                var expected=File.ReadAllBytes(Path.Combine(root,sample.Source,$"frame{sample.Frame:0000}.argb32"));if(expected.Length!=actual.Length||!Convert.ToHexString(SHA256.HashData(expected)).Equals(sample.Sha,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Changed original ending picture.");var different=0;
                for(var at=0;at<actual.Length;at+=4)if((expected[at]>>3)!=(actual[at+2]>>3)||(expected[at+1]>>3)!=(actual[at+1]>>3)||(expected[at+2]>>3)!=(actual[at]>>3))different++;
                if(different!=0){failures++;if(recorded.Add(group.Key/128))File.WriteAllBytes(Path.Combine(output,$"different-{sample.Counter}-{sample.Frame}.rgba"),actual);}
                rows.Add(new{sample.Source,sample.Frame,sample.Counter,DifferentPixels=different});
                if(group.Key is 255 or 511 or 1023 or 1678 or 3841)File.WriteAllBytes(Path.Combine(output,$"native-{group.Key}.rgba"),actual);
            }
            if(group.Key%31==0){var kept=PcSession.Restore(content,before);kept.TickStory();g.TickStory();if(kept.Save()!=g.Save()||!PcEarlyStoryRenderer.Render(kept).SequenceEqual(PcEarlyStoryRenderer.Render(g)))throw new InvalidDataException("No-Goku ending future changed after restore.");futures++;}
        }
        while(g.ActiveEnding!.Phase!=PcEndingPhase.EndCard)g.TickStory();var end=PcEarlyStoryRenderer.Render(g);
        using var last=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(root,"goku-out-end-source/report.json")));var lastRow=last.RootElement.GetProperty("rows").EnumerateArray().Last();var frame=lastRow.GetProperty("frame").GetInt32();var originalEnd=File.ReadAllBytes(Path.Combine(root,"goku-out-end-source",$"frame{frame:0000}.argb32"));
        if(!Convert.ToHexString(SHA256.HashData(originalEnd)).Equals(lastRow.GetProperty("argbSha256").GetString(),StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Changed terminal END picture.");
        var endDifferences=0;for(var at=0;at<end.Length;at+=4)if((originalEnd[at]>>3)!=(end[at+2]>>3)||(originalEnd[at+1]>>3)!=(end[at+1]>>3)||(originalEnd[at+2]>>3)!=(end[at]>>3))endDifferences++;
        File.WriteAllText(Path.Combine(output,"end.pcsave.json"),g.Save());_=PcSession.Restore(content,g.Save());
        var result=new{Passed=failures==0&&endDifferences==0,SurvivorMask=4,Pictures=rows.Count,DifferentPictures=failures,EndDifferentPixels=endDifferences,SavedFutures=futures,GokuRemainsKnockedOut=g.State.Party[0].Hp==0,SourceCounterAligned=true,PhysicalTimingQualified=false,AssistedVictoryComponent=true,CampaignComplete=false,Rows=rows};File.WriteAllText(reportPath,JsonSerializer.Serialize(result));if(!result.Passed)throw new InvalidDataException($"No-Goku ending differs in {failures} pictures; END {endDifferences}.");return result;
    }
}
