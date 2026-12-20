using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

internal static class PcSummoningSceneChecks
{
    public sealed record Picture(string Name,string Directory,string ReportSha256,int Frame,int Script);
    public sealed record Inputs(string Seed,string SeedSha256,string RomSha256,string CoreSha256,Picture[] Pictures);

    internal static object Run(PcContent content,string configPath)
    {
        var input=JsonSerializer.Deserialize<Inputs>(File.ReadAllText(configPath))!;
        var checks=0;var futures=0;var normalized=0;long pixels=0;
        void Check(bool value,string why){checks++;if(!value)throw new InvalidDataException(why);}
        string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes));
        var seed=File.ReadAllBytes(input.Seed);
        Check(Hash(seed).Equals(input.SeedSha256,StringComparison.OrdinalIgnoreCase),"Authenticated native starting scene.");
        var g=PcSession.LoadSave(content,System.Text.Encoding.UTF8.GetString(seed));
        Check(g.State.TestAssisted,"This is declared source-record/clock initialized component evidence.");
        void Step(Action<PcSession> action)
        {
            var before=g.Save();var copy=PcSession.Restore(content,before);
            action(g);action(copy);
            Check(g.Save()==copy.Save(),"The exact public scene continuation survives save/restore.");
            Check(PcSession.Restore(content,g.Save()).Save()==g.Save(),"The scene save stays canonical.");futures++;
        }
        void DialogueEnd(){for(int i=0;g.State.Dialogue is not null;i++){Check(i<20,"Bounded original dialogue pages.");Step(s=>s.AdvanceDialogue());}}
        void Wait(){for(int i=0;g.StoryNeedsTicks;i++){Check(i<500,"Bounded native cutaway wait.");Step(s=>s.TickStory());}}
        void Legacy()
        {
            var formation=g.State.Story?.Summoning??g.State.Story?.Nail?.Prelude;
            if(formation?.Actors is not{Length:>=1 and <=5})return;
            var save=g.Save();var old=JsonSerializer.Deserialize<PcSave>(save)!;
            var f=old.Story!.Summoning??old.Story.Nail!.Prelude;
            var point=content.Data.Summoning.Coordinates[f.Actors.Length-1];
            f.Actors[^1]=f.Actors[^1] with{X=point.X,Y=point.Y};
            Check(PcSession.Restore(content,JsonSerializer.Serialize(old)).Save()==save,
                "A recognized old ball position repairs in memory without replaying rewards or changing other fields.");
            normalized++;
            f.Actors[^1]=f.Actors[^1] with{X=1};var rejected=false;
            try{PcSession.Restore(content,JsonSerializer.Serialize(old));}catch(InvalidDataException){rejected=true;}
            Check(rejected,"An unrelated corrupt formation is rejected rather than normalized.");
        }
        Step(s=>s.TickStory());
        var results=new List<object>();
        foreach(var picture in input.Pictures)
        {
            if(picture.Script!=243){DialogueEnd();if(picture.Script!=0)Wait();}
            Check(picture.Script==0?g.State.Story?.Nail?.Phase==PcNailPhase.Flight:g.State.Dialogue?.Script==picture.Script,"Public progression reaches the expected original scene.");
            var reportBytes=File.ReadAllBytes(Path.Combine(picture.Directory,"report.json"));
            Check(Hash(reportBytes).Equals(picture.ReportSha256,StringComparison.OrdinalIgnoreCase),"Immutable physical-reference report.");
            using var report=JsonDocument.Parse(reportBytes);var root=report.RootElement;
            Check(root.GetProperty("passed").GetBoolean()&&root.GetProperty("romSha256").GetString()!.Equals(input.RomSha256,StringComparison.OrdinalIgnoreCase)&&root.GetProperty("nativeCoreSha256").GetString()!.Equals(input.CoreSha256,StringComparison.OrdinalIgnoreCase),"Pinned original cartridge/core identity.");
            var row=root.GetProperty("rows").EnumerateArray().Single(r=>r.GetProperty("frame").GetInt32()==picture.Frame);
            Check(row.GetProperty("width").GetInt32()==256&&row.GetProperty("height").GetInt32()==239,"Full original viewport.");
            var basename=Path.Combine(picture.Directory,$"frame{picture.Frame:0000}");var reference=File.ReadAllBytes(basename+".argb32");var ram=File.ReadAllBytes(basename+".wram");
            Check(Hash(reference).Equals(row.GetProperty("argbSha256").GetString(),StringComparison.OrdinalIgnoreCase)&&Hash(ram).Equals(row.GetProperty("wramSha256").GetString(),StringComparison.OrdinalIgnoreCase),"Authenticated physical picture and field clock.");
            if(picture.Script==0)
            {
                var frames=0;
                while(g.State.Story!.Nail!.Phase==PcNailPhase.Flight)
                {
                    var before=g.Save();var frame=PcEarlyStoryRenderer.Render(g);var media=content.Pixels(content.Data.Nail.FlightFrames[g.State.Story.Nail.Frame]);
                    Check(g.Save()==before&&frame.Length==256*239*4&&frame.AsSpan(0,media.Length).SequenceEqual(media),"The retained flight rows remain unchanged on a full-height read-only surface.");
                    for(int i=256*224*4;i<frame.Length;i+=4)
                        Check((frame[i]>>3)==(reference[i+2]>>3)&&(frame[i+1]>>3)==(reference[i+1]>>3)&&(frame[i+2]>>3)==(reference[i]>>3),"Every flight frame includes the original lower caption border/backdrop.");
                    pixels+=256*15;frames++;Step(s=>s.TickStory());
                }
                Check(frames==220,"The full retained flight order is covered.");
                results.Add(new{picture.Name,picture.Script,Frames=frames,FullFilmTimingAcceptance=false});continue;
            }
            for(int i=0;g.DialogueTextRevealing;i++){Check(i<3000,"Text revelation terminates.");g.TickDialogueText(false);}
            // These snapshots initialize the source clock explicitly. They do
            // not claim controller/text/fade film timing or earned ancestry.
            g.State.Ticks=(ram[0x4f]|ram[0x50]<<8)-2;
            var saved=g.Save();var image=PcDialogueRenderer.Compose(g,g.State.Story?.Scene is null?PcFieldRenderer.Render(g,256,239):PcEarlyStoryRenderer.Render(g));
            Check(g.Save()==saved,"Picture composition is read-only.");
            Check(image.Length==256*239*4&&reference.Length==image.Length,"No missing lower background rows.");
            var wrong=0;
            for(int i=0;i<image.Length;i+=4)
                if((image[i]>>3)!=(reference[i+2]>>3)||(image[i+1]>>3)!=(reference[i+1]>>3)||(image[i+2]>>3)!=(reference[i]>>3))wrong++;
            Check(wrong==0,$"{picture.Name}: complete SNES scene has {wrong} different RGB555 pixels.");pixels+=256*239;
            Legacy();results.Add(new{picture.Name,picture.Script,picture.Frame,SourceClock=g.State.Ticks,DifferentPixels=wrong,FullSurface=true});
        }
        return new{Passed=true,Checks=checks,SavedFutures=futures,OldFormationsNormalized=normalized,ComparedPixels=pixels,Pictures=results,SourceRecordAndClockInitialization=true,WholeFilmTiming=false,EarnedCampaign=false,PlayerFilesWritten=false};
    }
}
