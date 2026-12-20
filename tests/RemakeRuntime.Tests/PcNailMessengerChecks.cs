using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeGame;

internal static class PcNailMessengerChecks
{
    public sealed record Picture(string Name,string Directory,string ReportSha256,int Frame);
    public sealed record Inputs(string Seed,string SeedSha256,Picture[] Pictures);
    internal static object Run(PcContent content,byte[] rom,string config)
    {
        var input=JsonSerializer.Deserialize<Inputs>(File.ReadAllText(config))!;
        int checks=0,futures=0,guards=0,pictures=0;long pixels=0;
        void Check(bool value,string why){checks++;if(!value)throw new InvalidDataException(why);}
        string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes));
        var bytes=File.ReadAllBytes(input.Seed);Check(Hash(bytes).Equals(input.SeedSha256,StringComparison.OrdinalIgnoreCase),"Authenticated source-outcome initialized seed.");
        var g=PcSession.LoadSave(content,System.Text.Encoding.UTF8.GetString(bytes));
        void Step(Action<PcSession> action){var save=g.Save();var copy=PcSession.Restore(content,save);action(g);action(copy);Check(g.Save()==copy.Save()&&PcSession.Restore(content,g.Save()).Save()==g.Save(),"Exact saved messenger public continuation.");futures++;}
        void Reject(Action<PcSave> edit){var copy=JsonSerializer.Deserialize<PcSave>(g.Save())!;edit(copy);try{PcSession.Restore(content,JsonSerializer.Serialize(copy));}catch(InvalidDataException){guards++;return;}throw new InvalidDataException("Invalid messenger save accepted.");}
        void Snapshot(string name)
        {
            var p=input.Pictures.Single(p=>p.Name==name);var reportBytes=File.ReadAllBytes(Path.Combine(p.Directory,"report.json"));Check(Hash(reportBytes).Equals(p.ReportSha256,StringComparison.OrdinalIgnoreCase),"Immutable physical-reference report.");using var doc=JsonDocument.Parse(reportBytes);var root=doc.RootElement;
            Check(root.GetProperty("passed").GetBoolean()&&root.GetProperty("romSha256").GetString()!.Equals(Hash(rom),StringComparison.OrdinalIgnoreCase),"Pinned original-ROM picture.");var row=root.GetProperty("rows").EnumerateArray().Single(r=>r.GetProperty("frame").GetInt32()==p.Frame);var file=Path.Combine(p.Directory,$"frame{p.Frame:0000}");var reference=File.ReadAllBytes(file+".argb32");var ram=File.ReadAllBytes(file+".wram");
            Check(Hash(reference).Equals(row.GetProperty("argbSha256").GetString(),StringComparison.OrdinalIgnoreCase)&&Hash(ram).Equals(row.GetProperty("wramSha256").GetString(),StringComparison.OrdinalIgnoreCase),"Authenticated source raw picture and drawing clock.");
            for(int i=0;g.DialogueTextRevealing;i++){Check(i<3000,"Text revelation terminates.");g.TickDialogueText(false);}
            // Explicit field drawing-clock alignment, not an input-film claim.
            g.State.Ticks=(ram[0x4f]|ram[0x50]<<8)-2;var before=g.Save();var actual=PcDialogueRenderer.Compose(g,PcEarlyStoryRenderer.Render(g));Check(g.Save()==before,"Scene composition is read-only.");Check(actual.Length==reference.Length&&actual.Length==256*239*4,"Complete original viewport.");var wrong=0;
            for(int i=0;i<actual.Length;i+=4)if((actual[i]>>3)!=(reference[i+2]>>3)||(actual[i+1]>>3)!=(reference[i+1]>>3)||(actual[i+2]>>3)!=(reference[i]>>3))wrong++;
            Check(wrong==0,$"{name} differs in {wrong} original RGB555 pixels.");pictures++;pixels+=256*239;
        }
        var source=new OriginalEffectData(rom);var code=Convert.FromHexString("03079002F00304020A056901161B31");for(int i=0;i<code.Length;i++)Check(source.ReadByte(0x06DADF+i)==code[i],"Original timed-cave actor7/move0A/empty361/burst order.");
        var path=0x060000|source.ReadWord(0x06DFAE+20);Check(source.ReadByte(path)==0&&source.ReadByte(path+1)==1&&source.ReadByte(path+2)==136&&source.ReadByte(path+3)==255,"Original messenger heads down one pixel for136 steps.");
        for(int pose=0;pose<2;pose++)
        {
            var sprite=content.Data.Nail.Messenger![pose];var image=new byte[256*224*4];for(int y=0;y<sprite.Height;y++)for(int x=0;x<sprite.Width;x++)sprite.Pixels.AsSpan((y*sprite.Width+x)*4,4).CopyTo(image.AsSpan(((112+sprite.OriginY+y)*256+128+sprite.OriginX+x)*4,4));
            Check(image.SequenceEqual(PcNailReference.Actor(rom,7,pose)),"Embedded messenger matches the independent original OAM/palette writer.");
        }
        Check(g.State.Story?.Nail?.Phase==PcNailPhase.AfterBattleDialogue&&g.State.Dialogue?.Script==248&&g.QuestFlag(25),"Actual timed ending context.");Snapshot("aftermath");Step(s=>s.AdvanceDialogue());Snapshot("stall");Step(s=>s.AdvanceDialogue());Snapshot("accusation");Step(s=>s.AdvanceDialogue());
        while(g.State.Story!.Nail!.Phase==PcNailPhase.AfterBattlePause)Step(s=>s.TickStory());Check(g.State.Story.Nail.Phase==PcNailPhase.MessengerArrival&&g.State.Story.Nail.MessengerPresent,"Timed branch spawns the messenger before its acknowledgement.");
        Reject(s=>s.Story!.Nail!.MessengerPresent=false);Reject(s=>s.Story!.Nail!.Timer=140);
        var ticks=0;while(g.State.Story.Nail.Phase==PcNailPhase.MessengerArrival)
        {
            var timer=g.State.Story.Nail.Timer;if(timer==45)Snapshot("arrival-middle");if(timer==101)Snapshot("arrival-late");Step(s=>s.TickStory());ticks++;
        }
        Check(ticks==140&&g.State.Dialogue?.Script==361&&g.CurrentDialoguePage is{Text:"",Portrait:53},"The source blank page retains the inherited Freeza portrait and waits for input.");
        Check(!g.StoryNeedsTicks,"No automatic skip across the empty acknowledgement.");for(int i=0;i<20;i++)g.TickDialogueText(false);Check(g.State.Dialogue?.Script==361,"Idle text ticks never consume the original empty confirmation.");Snapshot("blank");
        Step(s=>s.AdvanceDialogue());var legacy=JsonSerializer.Deserialize<PcSave>(g.Save())!;legacy.Story!.Nail!.MessengerPresent=false;var old=PcSession.Restore(content,JsonSerializer.Serialize(legacy));var burst=0;
        while(g.StoryNeedsTicks){Step(s=>s.TickStory());old.TickStory();burst++;}
        Check(burst==84&&g.State.Dialogue?.Script==249&&!g.State.Story.Nail.MessengerPresent&&g.Save()==old.Save(),"New and older in-progress bursts finish without replaying the messenger or retaining its actor.");Snapshot("threat");Step(s=>s.AdvanceDialogue());while(g.StoryNeedsTicks)Step(s=>s.TickStory());Snapshot("dende-caption");while(g.State.Dialogue is not null)Step(s=>s.AdvanceDialogue());while(g.StoryNeedsTicks)Step(s=>s.TickStory());Snapshot("dende-talk");while(g.State.Dialogue is not null)Step(s=>s.AdvanceDialogue());while(g.StoryNeedsTicks)Step(s=>s.TickStory());Snapshot("summoning-spot");
        var control=PcSession.LoadSave(content,System.Text.Encoding.UTF8.GetString(bytes));control.State.StoryFlags.Remove("quest:25");while(control.State.Dialogue is not null)control.AdvanceDialogue();var waits=0;while(control.StoryNeedsTicks){control.TickStory();waits++;}
        Check(waits==32&&control.State.Dialogue?.Script==249&&!control.State.Story!.Nail!.MessengerPresent,"The quick-cave branch goes directly to Freeza's threat without the timed messenger.");
        return new{Passed=true,Checks=checks,SavedFutures=futures,RejectedMalformed=guards,FullPictures=pictures,ComparedRgb555Pixels=pixels,OriginalMessengerPoses=2,ArrivalTicks=ticks,BurstTicks=burst,OriginalBlankAcknowledgementPreserved=true,LegacyBurstFinite=true,SourceOutcomeRecordsAndDrawingClocksInitialized=true,WholeInputFilmMatched=false,EarnedCampaign=false,PlayerFilesChanged=false};
    }
}
