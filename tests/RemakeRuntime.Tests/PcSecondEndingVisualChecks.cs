using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;

internal static class PcSecondEndingVisualChecks
{
    internal static object Run(PcContent content,string directory,string reportPath)
    {
        var root=Path.GetFullPath(directory);var output=Path.GetFullPath(reportPath)+".files";if(Directory.Exists(output))throw new IOException("Preserve prior second-ending checks.");Directory.CreateDirectory(output);
        var previous=Path.GetFullPath("generated/qa-namek-final-planning-20261202");
        var g=PcSession.LoadSave(content,File.ReadAllText(Path.Combine(previous,"ending-branches-8.json.files/super-saiyan-vegeta-outcome.pcsave.json")));
        while(g.State.Battle!.EventCursor<g.State.Battle.Events.Count)g.AdvanceEvent();
        // Explicit public finishing-hit component. Original stat assistance is
        // retained in the source journal; neither path is an earned campaign.
        g.State.Battle.Enemies[0].Hp=0;g.State.Phase=PcPhase.Victory;g.CompleteVictory();g.TickStory();
        if(g.ActiveEnding is not{Phase:PcEndingPhase.SecondCredits,Second:{Counter:128,Native:not null}})throw new InvalidDataException("Fresh optional victory lost the second-ending owner.");
        g.State.AttackRandom=24562;File.WriteAllText(Path.Combine(output,"start.pcsave.json"),g.Save());
        var samples=new List<(string Source,int Frame,int Counter,string Sha)>();var overlaps=0;
        var originalRows=new Dictionary<int,(string Picture,string Memory)>();
        foreach(var name in new[]{"optional-finishing-hit-source","second-ending-cadence-source"})
        {
            using var doc=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(root,name,"report.json")));var r=doc.RootElement;
            if(!r.GetProperty("passed").GetBoolean()||r.GetProperty("romSha256").GetString()!="f5226e5174e8eee85ff4700a99be8e35759f41419c97295c73dd33b3cd16010c"||r.GetProperty("nativeCoreSha256").GetString()!="ef64641eff824c8ca772b6e71ad144689d4d146f991da850bfa1eeb465125ab2")throw new InvalidDataException("Changed original second-ending authority.");
            foreach(var row in r.GetProperty("rows").EnumerateArray())
            {
                var f=row.GetProperty("frame").GetInt32();var sha=row.GetProperty("argbSha256").GetString()!;var memorySha=row.GetProperty("wramSha256").GetString()!;
                if(name=="optional-finishing-hit-source")originalRows.Add(f,(sha,memorySha));
                else if(originalRows.TryGetValue(f,out var old)){if(old!=(sha,memorySha))throw new InvalidDataException("Dense observer changed original continuation.");overlaps++;}
                var m=File.ReadAllBytes(Path.Combine(root,name,$"frame{f:0000}.wram"));
                if(m.Length!=131072||!Convert.ToHexString(SHA256.HashData(m)).Equals(memorySha,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Changed original observation.");
                var t=m[0x73]|m[0x74]<<8;if(m[0x24]==18&&m[0x25]==3&&t is>=128 and<2927)samples.Add((name,f,t,sha));
            }
        }
        var rows=new List<object>();var savedFutures=0;string? guardSave=null;var ranges=new HashSet<int>();
        foreach(var group in samples.GroupBy(s=>s.Counter).OrderBy(s=>s.Key))
        {
            while(g.ActiveEnding!.Second!.Counter<group.Key)g.TickStory();var before=g.Save();var actual=PcEarlyStoryRenderer.Render(g);if(g.Save()!=before)throw new InvalidDataException("Drawing changed second-ending state.");
            foreach(var sample in group)
            {
                var expected=File.ReadAllBytes(Path.Combine(root,sample.Source,$"frame{sample.Frame:0000}.argb32"));if(expected.Length!=actual.Length||!Convert.ToHexString(SHA256.HashData(expected)).Equals(sample.Sha,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Changed second-ending picture/viewport.");
                var different=0;for(var a=0;a<actual.Length;a+=4)if((expected[a]>>3)!=(actual[a+2]>>3)||(expected[a+1]>>3)!=(actual[a+1]>>3)||(expected[a+2]>>3)!=(actual[a]>>3))different++;
                if(different!=0&&ranges.Add(group.Key/128))File.WriteAllBytes(Path.Combine(output,$"different-{sample.Counter}-{sample.Frame}.rgba"),actual);
                rows.Add(new{sample.Source,sample.Frame,sample.Counter,DifferentPixels=different});
                if(different!=0)Console.WriteLine($"Picture differs: {sample.Counter}, {different} pixels.");
            }
            if(group.Key is 1103 or 1796 or 2101)File.WriteAllText(Path.Combine(output,$"counter-{group.Key}.pcsave.json"),before);
            if(group.Key==2101)guardSave=before;
            if(group.Key%29==0||group.Key is>=992 and<=1025 or>=1760 and<=1793 or>=1888 and<=1921 or>=2912)
            {
                var kept=PcSession.Restore(content,before);if(kept.Save()!=before||!actual.SequenceEqual(PcEarlyStoryRenderer.Render(kept)))throw new InvalidDataException("Restored second-ending drawing changed.");
                kept.TickStory();g.TickStory();if(kept.Save()!=g.Save()||!PcEarlyStoryRenderer.Render(kept).SequenceEqual(PcEarlyStoryRenderer.Render(g)))throw new InvalidDataException("Restored second-ending future changed.");savedFutures++;
            }
        }
        while(g.ActiveEnding!.Phase!=PcEndingPhase.EndCard)g.TickStory();if(g.StoryNeedsTicks)throw new InvalidDataException("Second ending did not stop at END.");
        var end=PcEarlyStoryRenderer.Render(g);var sourceEnd=File.ReadAllBytes(Path.Combine(root,"optional-finishing-hit-source/frame5000.argb32"));var endDifferent=0;for(var a=0;a<end.Length;a+=4)if((sourceEnd[a]>>3)!=(end[a+2]>>3)||(sourceEnd[a+1]>>3)!=(end[a+1]>>3)||(sourceEnd[a+2]>>3)!=(end[a]>>3))endDifferent++;
        File.WriteAllText(Path.Combine(output,"end.pcsave.json"),g.Save());
        var malformed=0;
        foreach(var field in new[]{"Version","Counter","ShipPose","ShipY","ScrollX","ScrollY","BodyY","ShadowScrollY","StarX","StarY"})
        {
            var node=JsonNode.Parse(guardSave??throw new InvalidDataException("No guard checkpoint."))!;var frame=node["Story"]!["FinalFrieza"]!["Ending"]!["Second"]!["Native"]!;
            if(field is "StarX" or "StarY")frame[field]=JsonSerializer.SerializeToNode(new byte[15]);else frame[field]=field switch{"Version"=>2,"Counter"=>2101,"ShipPose"=>1,"ShipY" or "BodyY"=>99,"ScrollX"=>5,_=>111};
            try{PcSession.Restore(content,node.ToJsonString());throw new InvalidDataException("Guard failed: "+field);}catch(InvalidDataException ex)when(!ex.Message.StartsWith("Guard failed:",StringComparison.Ordinal)){malformed++;}
        }
        using var parent=new PcContent(Path.Combine(previous,"game-v41.pcdata"),validateImagePixels:false,deferAnimations:true);
        var legacy=PcSession.LoadSave(parent,File.ReadAllText(Path.Combine(root,"native-probe-1/start.pcsave.json")));var retained=PcSession.LoadSave(content,legacy.Save());
        string Comparable(PcSession value){var n=JsonNode.Parse(value.Save())!;n["Content"]="";return n.ToJsonString();}
        var retainedFutures=0;
        foreach(var window in new[]{(Start:128,Count:96),(Start:992,Count:48),(Start:1760,Count:48),(Start:1888,Count:48),(Start:2900,Count:160)})
        {
            while(legacy.ActiveEnding!.Second!.Counter<window.Start){legacy.TickStory();retained.TickStory();}
            for(var i=0;i<window.Count;i++)
            {
                if(retained.ActiveEnding!.Second!.Native is not null||!PcEarlyStoryRenderer.Render(legacy).SequenceEqual(PcEarlyStoryRenderer.Render(retained)))throw new InvalidDataException("Retained second ending changed owners/drawing.");
                legacy.TickStory();retained.TickStory();if(Comparable(legacy)!=Comparable(retained))throw new InvalidDataException("Retained second-ending future changed.");retainedFutures++;
            }
            if(window.Start==1888)File.WriteAllText(Path.Combine(output,"retained-second.pcsave.json"),retained.Save());
        }
        var failures=rows.Select(r=>JsonSerializer.SerializeToElement(r)).Count(r=>r.GetProperty("DifferentPixels").GetInt32()!=0);
        var result=new{Passed=failures==0&&endDifferent==0,Pictures=rows.Count,UniqueCounters=samples.Select(s=>s.Counter).Distinct().Count(),DifferentPictures=failures,EndDifferentPixels=endDifferent,SavedFutures=savedFutures,MalformedRefusals=malformed,RetainedPicturesAndFutures=retainedFutures,UninterruptedOverlapPicturesAndMemory=overlaps,SingleTypedRngSeed=24562,SourceCounterAligned=true,SourcePhysicalTimingQualified=false,AssistedVictoryComponent=true,RuntimeSourceSnapshots=false,CampaignComplete=false,Rows=rows};
        File.WriteAllText(reportPath,JsonSerializer.Serialize(result));if(!result.Passed)throw new InvalidDataException("Second-ending visual comparison failed.");return result;
    }
}
