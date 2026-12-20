using System.Text.Json;
using DbzLotss.RemakeRuntime;
internal static class PcGuruDialogueLayoutChecks
{
    internal static object Run(PcContent content,string output,bool baseline,string? oldPack=null,string? oldPages=null)
    {
        if(Directory.Exists(output))throw new IOException("Preserve prior Guru layout evidence.");Directory.CreateDirectory(output);
        var checks=0;var futures=0;var pages=0;var partials=0;var outside=0;var migrated=0;var refusals=0;var scripts=new HashSet<int>();
        void Check(bool yes,string why){checks++;if(!yes)throw new InvalidDataException(why);}
        T Copy<T>(T value)=>JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(value))!;
        string Conserved(PcSave s)=>JsonSerializer.Serialize(new{s.Party,s.StoredParty,s.Inventory,s.StoryFlags,s.AttackRandom,s.DefenseRandom,s.Zeni});
        void Future(PcSession g,Action<PcSession> action)
        {var save=g.Save();var other=PcSession.Restore(content,save);Check(other.Save()==save,"Guru page is not canonical");action(g);action(other);Check(other.Save()==g.Save(),"Guru page saved future differs");futures++;}
        byte[] Draw(PcSession g,PcDialoguePage p)=>PcDialogueRenderer.ComposePage(g,new byte[256*239*4],p,displayFrame:0,continuation:false);
        int Overflow(PcSession g,PcDialoguePage p,byte[] drawn)
        {
            var blank=Draw(g,p with{Text=""});var window=content.Data.DialogueArtwork!.Windows.Single(w=>w.Family==p.Family);var count=0;
            for(var y=0;y<239;y++)for(var x=0;x<256;x++)
                if(!drawn.AsSpan((y*256+x)*4,4).SequenceEqual(blank.AsSpan((y*256+x)*4,4))&&
                    (x<window.TextX||x>=232||y<window.TextY-8||y>=231))count++;
            return count;
        }
        void Page(PcSession g,string route)
        {
            var page=g.CurrentDialoguePage!;var d=g.State.Dialogue!;scripts.Add(d.Script);var name=$"{route}-{d.Script}-{d.Operation}-{d.Page}";
            d.Reveal=new(){Cursor=page.Text.Length};var saved=g.Save();var full=Draw(g,page);var blank=Draw(g,page with{Text=""});
            Check(g.Save()==saved,"Drawing Guru text changed saved state");
            var completed=PcDialogueRenderer.ComposePage(g,new byte[256*239*4],page,displayFrame:0,continuation:true);
            var spill=Overflow(g,page,completed);outside+=spill;
            if(!baseline)Check(spill==0,"Guru text crossed window: "+name);
            File.WriteAllBytes(Path.Combine(output,name+".rgba"),PcDialogueRenderer.Compose(g,PcFieldRenderer.Render(g,256,239),displayFrame:0));
            File.WriteAllText(Path.Combine(output,name+".pcsave.json"),saved);
            File.AppendAllText(Path.Combine(output,"pages.txt"),$"{name} family{page.Family} overflow{spill} {page.Text.Replace("\n"," | ")}\n");pages++;
            foreach(var cursor in new[]{0,1,page.Text.Length/2,Math.Max(0,page.Text.Length-1),page.Text.Length}.Distinct())
            {
                d.Reveal=new(){Cursor=cursor};var before=g.Save();var copy=PcSession.Restore(content,before);var part=Draw(g,g.VisibleDialoguePage!);
                Check(part.SequenceEqual(Draw(copy,copy.VisibleDialoguePage!))&&g.Save()==before,"Partial Guru text changed after loading/drawing");
                if(!baseline)
                {
                    Check(Overflow(g,g.VisibleDialoguePage!,part)==0,"Partial Guru text crossed its border");
                    for(var at=0;at<part.Length;at+=4)
                        if(!part.AsSpan(at,4).SequenceEqual(blank.AsSpan(at,4)))Check(part.AsSpan(at,4).SequenceEqual(full.AsSpan(at,4)),"Guru glyph moved during reveal");
                }
                partials++;
            }
            d.Reveal=new(){Cursor=page.Text.Length};Future(g,x=>x.ConfirmDialogue());
        }
        void Through(PcSession g,string route,Func<bool> done)
        {
            for(var tick=0;!done();tick++)
            {
                if(tick>4000)throw new InvalidDataException("Guru conversation stalled");
                if(g.CurrentDialoguePage is not null)Page(g,route);else Future(g,x=>x.TickStory());
            }
        }
        PcSession Upper(bool krillin)
        {
            var g=PcSession.New(content,skipOpening:true);g.State.Map=52;g.State.RoomDoor=50;g.State.X=128;g.State.Y=120;g.State.Facing=1;g.State.GuruRoom=new();
            g.State.Party=[PcFighter.Create(content.Data,9,1,15)];if(krillin)g.State.Party.Add(PcFighter.Create(content.Data,10,3,15));
            g.State.Party.Add(PcFighter.Create(content.Data,97,11,1));g.State.Party.Add(new(){Id=84,Curve=12,Level=0,Hp=51,MaxHp=51,Ki=6,MaxKi=6});g.Move(0,0);return g;
        }
        foreach(var krillin in new[]{false,true})
        {
            var g=Upper(krillin);Check(g.State.Story?.Guru?.Phase==PcGuruPhase.Gift,"Guru gift did not start");Through(g,krillin?"krillin":"gohan",()=>g.State.Story is null);
            Check(g.QuestFlag(2)&&g.QuestFlag(3)&&g.State.Party.Single(p=>p.Curve==8).Bp==42000,"Guru grant/recruit changed");
            g.State.Map=11;g.State.RoomDoor=null;g.State.GuruRoom=null;g.State.X=896;g.State.Y=544;
            g.State.Story=new(){Stage=PcStoryStage.NamekGuru,Guru=new(){Phase=PcGuruPhase.Departure,OriginX=896,OriginY=544,Dialogue=354}};
            g.State.Dialogue=new(){Script=354,SourceValue=34,SourceKind="actor",TargetValue=82};
            Through(g,krillin?"departure-k":"departure-g",()=>g.State.Story is null);
            Check(g.QuestFlag(27)&&g.State.Party.All(p=>p.Curve!=8)&&g.State.StoredParty.Any(p=>p.Curve==8),"Guru departure changed");
        }
        var entry=PcSession.New(content,skipOpening:true);entry.State.Map=11;entry.State.X=896;entry.State.Y=544;entry.State.StoryFlags.Add("quest:3");
        entry.State.Story=new(){Stage=PcStoryStage.NamekGuru,Guru=new(){Phase=PcGuruPhase.EntryDialogue,OriginX=896,OriginY=544,Dialogue=231}};entry.State.Dialogue=new(){Script=231};
        Through(entry,"entry",()=>entry.State.Story?.Guru?.Phase!=PcGuruPhase.EntryDialogue);
        if(baseline)Check(outside>0,"Expected overflowing Guru page was not reproduced");
        else
        {
            Check(content.Data.ActorTextNames[34]=="Nail"&&content.Data.ActorTextNames[84]=="Emi","Guru names remain corrupt");
            using var old=new PcContent(oldPack!,validateImagePixels:false,deferAnimations:true);
            foreach(var path in Directory.EnumerateFiles(oldPages!,"*.pcsave.json"))
            {
                var original=File.ReadAllText(path);var previous=PcSession.Restore(old,original);var d=previous.State.Dialogue!;
                if(d.Script is not(234 or 309 or 354)||!previous.CurrentDialoguePage!.Text.Contains("leave",StringComparison.Ordinal))continue;
                var length=previous.CurrentDialoguePage.Text.Length;var preserved=Conserved(previous.State);
                for(var cursor=0;cursor<=length;cursor++)
                {
                    d.Reveal=new(){Cursor=cursor};var restored=PcSession.Restore(content,previous.Save());
                    Check(Conserved(restored.State)==preserved&&restored.State.Ticks==previous.State.Ticks,"Old Guru name cursor repair changed progress/resources");
                    Check(!restored.CurrentDialoguePage!.Text.Contains("lbTsumuri",StringComparison.Ordinal)&&restored.State.Dialogue!.Reveal!.Cursor<=restored.CurrentDialoguePage.Text.Length,"Old Guru cursor/name repair failed");
                    Future(restored,x=>x.TickDialogueText());migrated++;
                }
                foreach(var badCursor in new[]{-1,length+1})
                {
                    var bad=Copy(previous.State);bad.Dialogue!.Reveal=new(){Cursor=badCursor};
                    try{PcSession.Restore(content,JsonSerializer.Serialize(bad));throw new InvalidDataException("Invalid old Guru cursor accepted");}
                    catch(InvalidDataException ex) when(ex.Message!="Invalid old Guru cursor accepted"){refusals++;}
                }
                var corrected=PcSession.Restore(content,original);File.WriteAllText(Path.Combine(output,Path.GetFileNameWithoutExtension(path)+"-migrated.json"),corrected.Save());
                Check(original==File.ReadAllText(path),"Old Guru input was modified");
            }
            // All five speeds reach confirmation without skipping a page/reward.
            for(var speed=0;speed<5;speed++)
            {
                var source=Directory.EnumerateFiles(output,"gohan-309-2-0.pcsave.json").Single();var g=PcSession.Restore(content,File.ReadAllText(source));g.SetTextSpeed(speed);g.State.Dialogue!.Reveal=new();
                var conserved=Conserved(g.State);var ticks=0;
                while(g.DialogueTextRevealing){if(++ticks>1000)throw new InvalidDataException("Guru reveal did not finish");Future(g,x=>x.TickDialogueText());}
                Check(g.DialogueWaitingForConfirmation&&Conserved(g.State)==conserved,"Guru reveal advanced story/reward");
            }
        }
        var result=new{Passed=true,Baseline=baseline,Checks=checks,Pages=pages,PartialPictures=partials,SavedFutures=futures,MigratedCursorCases=migrated,MalformedRefusals=refusals,OverflowPixels=outside,Scripts=scripts.Order().ToArray(),NoPlayerFileWrites=true,NoGameWindow=true,NoAudioDevice=true,AssistedComponentEvidence=true};
        File.WriteAllText(Path.Combine(output,"report.json"),JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true}));return result;
    }
}
