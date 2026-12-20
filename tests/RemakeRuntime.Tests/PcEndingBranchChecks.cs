using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

internal static class PcEndingBranchChecks
{
    internal static object Run(PcContent content,string directory,string reportPath)
    {
        var root=Path.GetFullPath(directory);var output=Path.GetFullPath(reportPath)+".files";
        if(Directory.Exists(output))throw new IOException("Preserve prior ending branch evidence.");Directory.CreateDirectory(output);
        var results=new List<object>();var mismatches=0;
        foreach(var optional in new[]{false,true})
        {
            var name=optional?"super-saiyan-vegeta":"normal-goku";
            var fixture=optional?"ssj-probe/pending.pcsave.json":"native-planning-2DD77843/frame361.pcsave.json";
            var game=PcSession.LoadSave(content,File.ReadAllText(Path.Combine(root,fixture)));
            while(game.State.Battle!.EventCursor<game.State.Battle.Events.Count)game.AdvanceEvent();
            // Explicit public-victory component, not an earned final battle.
            // Source-side stat/KO edits and inherited assistance are recorded
            // in the original journals, not concealed by picture comparisons.
            if(optional){var vegeta=game.State.Party.Single(p=>(p.RosterIdentity??p.Curve)==7);vegeta.Hp=vegeta.MaxHp;vegeta.BodyFlags=192;}
            game.State.Battle.Enemies[0].Hp=0;game.State.Phase=PcPhase.Victory;game.CompleteVictory();
            while(game.State.Battle?.RewardReceipt is not null)game.AdvanceEvent();game.TickStory();
            var mask=optional?133:7;
            if(game.ActiveEnding is not{FirstCredits:not null}||game.ActiveEnding.Mask!=mask)throw new InvalidDataException("Wrong native survivor branch.");
            File.WriteAllText(Path.Combine(output,name+"-start.pcsave.json"),game.Save());
            var rows=new List<(string Source,int Frame,int Counter,string Sha)>();
            var sources=optional?new[]{"ssj-living-vegeta-final-hit-source","ssj-living-vegeta-credits-a-source","ssj-living-vegeta-credits-b-source","ssj-living-vegeta-fade-staff-start-source","ssj-living-vegeta-staff-boundary-source","ssj-living-vegeta-flash-cadence-source"}:new[]{"normal-goku-final-hit-source","normal-goku-ending-continue-source"};
            foreach(var source in sources)
            {
                var path=Path.Combine(root,source,"report.json");if(!File.Exists(path))continue;
                using var doc=JsonDocument.Parse(File.ReadAllBytes(path));var report=doc.RootElement;
                if(!report.GetProperty("passed").GetBoolean()||report.GetProperty("romSha256").GetString()!="f5226e5174e8eee85ff4700a99be8e35759f41419c97295c73dd33b3cd16010c"||report.GetProperty("nativeCoreSha256").GetString()!="ef64641eff824c8ca772b6e71ad144689d4d146f991da850bfa1eeb465125ab2")throw new InvalidDataException("Original ending authority differs.");
                foreach(var row in report.GetProperty("rows").EnumerateArray())
                {
                    var frame=row.GetProperty("frame").GetInt32();var memory=File.ReadAllBytes(Path.Combine(root,source,$"frame{frame:0000}.wram"));
                    if(!Convert.ToHexString(SHA256.HashData(memory)).Equals(row.GetProperty("wramSha256").GetString(),StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Original ending memory changed.");
                    var counter=memory[0x73]|memory[0x74]<<8;
                    if(memory[0x24]==17&&memory[0x25]==3&&memory[0x82]==mask&&counter<(optional?PcEndingRules.OptionalEnd:8192))rows.Add((source,frame,counter,row.GetProperty("argbSha256").GetString()!));
                }
            }
            if(rows.Count==0)throw new InvalidDataException("No original branch pictures.");
            var comparisons=new List<object>();var futures=0;var savedRanges=new HashSet<int>();
            foreach(var group in rows.GroupBy(r=>r.Counter).OrderBy(g=>g.Key))
            {
                while(game.ActiveEnding!.Counter<group.Key)game.TickStory();var saved=game.Save();var actual=PcEarlyStoryRenderer.Render(game);
                if(game.Save()!=saved)throw new InvalidDataException("Ending drawing changed state.");
                foreach(var row in group)
                {
                    var expected=File.ReadAllBytes(Path.Combine(root,row.Source,$"frame{row.Frame:0000}.argb32"));
                    if(!Convert.ToHexString(SHA256.HashData(expected)).Equals(row.Sha,StringComparison.OrdinalIgnoreCase)||actual.Length!=expected.Length)throw new InvalidDataException("Original picture changed or viewport differs.");
                    var count=0;for(var a=0;a<actual.Length;a+=4)if((expected[a]>>3)!=(actual[a+2]>>3)||(expected[a+1]>>3)!=(actual[a+1]>>3)||(expected[a+2]>>3)!=(actual[a]>>3))count++;
                    if(count!=0){mismatches++;if(savedRanges.Add(row.Counter>=11168?1000+(row.Counter-11168)/4:row.Counter/128))File.WriteAllBytes(Path.Combine(output,$"{name}-{row.Counter}-{row.Frame}.rgba"),actual);}
                    comparisons.Add(new{row.Source,row.Frame,row.Counter,DifferentPixels=count,NativeNear=game.ActiveEnding!.NearX,NativeFar=game.ActiveEnding.FarX,NativeFrame=game.ActiveEnding.FrameX});
                }
                if(group.Key%17==0){var restored=PcSession.Restore(content,saved);restored.TickStory();game.TickStory();if(restored.Save()!=game.Save()||!PcEarlyStoryRenderer.Render(restored).SequenceEqual(PcEarlyStoryRenderer.Render(game)))throw new InvalidDataException("Restored branch future differs.");futures++;}
            }
            while(game.ActiveEnding!.Phase==PcEndingPhase.FirstCredits)game.TickStory();
            if(optional)
            {
                if(game.ActiveEnding!.Phase!=PcEndingPhase.OptionalBattle||game.State.Battle is not{Encounter:111}||game.State.Party.Any(p=>(p.RosterIdentity??p.Curve)==7))throw new InvalidDataException("Optional Vegeta handoff differs.");
            }
            else
            {
                while(game.ActiveEnding!.Phase==PcEndingPhase.EndReveal)game.TickStory();
                if(game.ActiveEnding!.Phase!=PcEndingPhase.EndCard||game.State.Party.Single(p=>(p.RosterIdentity??p.Curve)==7).BodyFlags!=128)throw new InvalidDataException("Normal-form Vegeta branch differs.");
            }
            File.WriteAllText(Path.Combine(output,name+"-outcome.pcsave.json"),game.Save());
            results.Add(new{Name=name,Mask=mask,Pictures=comparisons.Count,SavedFutures=futures,Comparisons=comparisons});
        }
        var result=new{Passed=mismatches==0,DifferentPictures=mismatches,Branches=results,SourceCounterAligned=true,PhysicalTimingQualified=false,AssistedVictoryComponents=true,CampaignComplete=false};
        File.WriteAllText(reportPath,JsonSerializer.Serialize(result));if(mismatches!=0)throw new InvalidDataException($"Ending branches differ in {mismatches} pictures.");return result;
    }
}
