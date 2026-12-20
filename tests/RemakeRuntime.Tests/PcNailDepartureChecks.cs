using System.Text.Json;
using DbzLotss.RemakeRuntime;
internal static class PcNailDepartureChecks
{
    internal static object Run(PcContent content,PcContent qa233,PcContent earlier,string save233,string olderSave,string output)
    {
        if(Directory.Exists(output))throw new IOException("Preserve prior departure evidence.");Directory.CreateDirectory(output);
        var checks=0;var futures=0;var cursors=0;var refusals=0;
        void Check(bool yes,string why){checks++;if(!yes)throw new InvalidDataException(why);}
        T Copy<T>(T value)=>JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(value))!;
        string Conserved(PcSave s)=>JsonSerializer.Serialize(new{s.Party,s.StoredParty,s.Inventory,s.StoryFlags,s.AttackRandom,s.DefenseRandom,s.Zeni});
        void Future(PcSession g,Action<PcSession> action)
        {var saved=g.Save();var other=PcSession.Restore(content,saved);Check(other.Save()==saved,"Departure save is not canonical");action(g);action(other);Check(other.Save()==g.Save(),"Departure saved future differs");futures++;}
        const string expected="Nail leaves the\ngroup.";
        foreach(var (old,path,label) in new[]{(qa233,save233,"qa233"),(earlier,olderSave,"pre-name-fix")})
        {
            var input=File.ReadAllText(path);var previous=PcSession.Restore(old,input);var text=previous.CurrentDialoguePage!.Text;var preserved=Conserved(previous.State);
            Check(previous.State.Story?.Guru?.Phase==PcGuruPhase.Departure&&text.Contains(" and ",StringComparison.Ordinal),"Expected earlier two-name departure template");
            File.WriteAllBytes(Path.Combine(output,label+"-before.rgba"),PcDialogueRenderer.Compose(previous,PcFieldRenderer.Render(previous,256,239),displayFrame:0));
            for(var cursor=0;cursor<=text.Length;cursor++)
            {
                previous.State.Dialogue!.Reveal=new(){Cursor=cursor};var corrected=PcSession.Restore(content,previous.Save());
                Check(corrected.CurrentDialoguePage!.Text==expected,"Nail departure did not become singular");
                Check(Conserved(corrected.State)==preserved&&corrected.State.Ticks==previous.State.Ticks,"Departure cursor migration changed resources/progress");
                Check(corrected.State.Dialogue!.Reveal!.Cursor<=expected.Length,"Departure reveal exceeds corrected sentence");
                Future(corrected,x=>x.TickDialogueText());cursors++;
            }
            foreach(var bad in new[]{-1,text.Length+1})
            {
                var invalid=Copy(previous.State);invalid.Dialogue!.Reveal=new(){Cursor=bad};
                try{PcSession.Restore(content,JsonSerializer.Serialize(invalid));throw new InvalidOperationException("Malformed old departure cursor accepted");}
                catch(InvalidDataException){refusals++;}
            }
            var g=PcSession.Restore(content,input);g.State.Dialogue!.Reveal=new(){Cursor=expected.Length};
            Check(g.CurrentDialoguePage!.Text==expected,"Completed departure still names the wrong person");
            File.WriteAllBytes(Path.Combine(output,label+"-after.rgba"),PcDialogueRenderer.Compose(g,PcFieldRenderer.Render(g,256,239),displayFrame:0));
            File.WriteAllText(Path.Combine(output,label+"-corrected.pcsave.json"),g.Save());
            Future(g,x=>x.ConfirmDialogue());
            Check(g.State.Story is null&&g.QuestFlag(27)&&g.State.Party.All(p=>p.Curve!=8)&&g.State.StoredParty.Any(p=>p.Curve==8&&p.Bp==42000),"Nail must leave once,retain his stored record and retain corrected BP");
            Check(input==File.ReadAllText(path),"Historical departure input was modified");
        }
        // The screenshot predates both repairs: migrate the known old BP and name
        // together without dropping the pending departure or granting anything.
        var oldBp=JsonSerializer.Deserialize<PcSave>(File.ReadAllText(olderSave))!;oldBp.Party.Single(p=>p.Curve==8).Bp=952000;
        var repaired=PcSession.Restore(content,JsonSerializer.Serialize(oldBp));Check(repaired.CurrentDialoguePage!.Text==expected&&repaired.State.Party.Single(p=>p.Curve==8).Bp==42000,"Combined original name/BP save was not repaired");
        for(var speed=0;speed<5;speed++)
        {
            var g=PcSession.Restore(content,File.ReadAllText(save233));g.SetTextSpeed(speed);g.State.Dialogue!.Reveal=new();var preserved=Conserved(g.State);var ticks=0;
            while(g.DialogueTextRevealing){if(++ticks>512)throw new InvalidDataException("Departure text stalled");Future(g,x=>x.TickDialogueText());}
            Check(g.DialogueWaitingForConfirmation&&Conserved(g.State)==preserved,"Reading departure must not remove Nail early");
            Future(g,x=>x.ConfirmDialogue());Check(g.QuestFlag(27)&&g.State.Story is null,"Confirming departure must remove Nail");
        }
        foreach(var m in content.Data.Messages.Where(m=>m.Id!=354))Check(JsonSerializer.Serialize(m)==JsonSerializer.Serialize(qa233.Data.Messages.Single(o=>o.Id==m.Id)),"Another dialogue changed");
        var result=new{Passed=true,Checks=checks,SavedFutures=futures,MigratedCursorCases=cursors,MalformedRefusals=refusals,HistoricalVariants=2,TextSpeeds=5,CorrectedText=expected,SourceSavesReadOnly=true,NoGameWindow=true,NoAudioDevice=true,NoPlayerFileWrites=true};
        File.WriteAllText(Path.Combine(output,"report.json"),JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true}));return result;
    }
}
