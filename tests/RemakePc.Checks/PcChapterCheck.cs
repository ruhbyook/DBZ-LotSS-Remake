using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakePc;

internal static class PcChapterCheck
{
    internal static void Run(string path,string output)
    {
        if(Directory.Exists(output))throw new IOException("Use a fresh chapter folder.");
        output=Directory.CreateDirectory(output).FullName;
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        using var content=Program.LoadGameContent(path);
        string root=Path.Combine(output,"mods");
        var library=new PcModLibrary(root,content.CampaignData);
        var watch=Stopwatch.StartNew();
        var id=library.Create(content,"The Last Relay","last-relay",ProjectTemplate.Relay);
        var dir=library.DirectoryFor(id);
        var starter=library.Create(content,"First Island","first-island",ProjectTemplate.Island);
        library.Export(library.DirectoryFor(starter),Path.Combine(output,"First-Island.zip"));
        string zip=Path.Combine(output,"The-Last-Relay.zip");
        library.Export(dir,zip);
        var fresh=new PcModLibrary(Path.Combine(output,"installed"),content.CampaignData);
        var installed=fresh.DirectoryFor(fresh.Install(zip));
        Console.WriteLine($"Templates and ZIP round trip {watch.ElapsedMilliseconds} ms");
        using var game=Program.LoadGameContent(path);
        game.ApplyMod(installed,PcModTools.ReadPng);
        var book=PcModFiles.Read<PcModStory>(installed,"story.json");
        foreach(var map in book.Maps)
            PcModTools.WritePng(Path.Combine(output,map.Id+".png"),map.Render(game,map.Width*16,map.Height*16),map.Width*16,map.Height*16);
        int checks=0;
        void Require(bool ok,string why){if(!ok)throw new InvalidDataException(why);checks++;}
        PcLauncher.VerifyWorkshop(path,content,output,Require);
        PcLauncher.VerifyTutorial(path,content,output,Require);
        var legacy=book with {Field=book.Field.Select(e=>e.Id=="warden" ? e with {Image="fighter/scout/field"} : e).ToArray()};
        library.SaveStory(dir,"story.json",legacy,true);
        library.EnableHistory=true;
        library.HistoryFolder=Path.Combine(output,"history");
        var draft=book with {AfterNamek=[new(["Draft."])]};
        library.CaptureDraft(()=>library.SaveStory(dir,"story.json",draft,true));
        var revision=library.Revisions(dir).Single();
        bool Changed()=>PcModFiles.Read<PcModStory>(dir,"story.json").AfterNamek.Length!=book.AfterNamek.Length;
        Require(!Changed(),"Draft wrote to the project.");
        var reopened = new PcModLibrary(root, content.CampaignData) { HistoryFolder = library.HistoryFolder, EnableHistory = true };
        Require(reopened.HasDraft(dir) && reopened.Revisions(dir).Any(r=>r.Copy==revision.Copy),"Reopening lost a recovery draft.");
        library.RestoreEdit(dir,false,revision);
        Require(Changed(),"Recovery failed.");
        Require(!reopened.HasDraft(dir),"Restored draft was still offered as unsaved.");
        library.RestoreEdit(dir,false);
        Require(!Changed(),"Undo failed.");
        library.RestoreEdit(dir,true);
        Require(Changed(),"Redo failed.");
        library.RestoreEdit(dir,false);
        watch.Restart();
        var maps=Enumerable.Range(0,PcModStoryBook.MapLimit).Select(i=>book.Maps[1] with {Id="room-"+i}).ToArray();
        var stress=new PcModStory(Enumerable.Range(0,PcModStoryBook.FieldLimit).Select(i=>
            new PcModFieldEvent("event-"+i,0,80+i%4*16,112,"story/departure/pod",[new(["Ready."])]){Location=maps[i/4].Id}).ToArray(),[]){Maps=maps};
        library.SaveStory(library.DirectoryFor(starter),"story.json",stress,true);
        Console.WriteLine($"Validated {maps.Length} maps and {stress.Field.Length} events in {watch.ElapsedMilliseconds} ms");
        using(var studio=new PcModStudio(content,false,true,id,root))
        {
            studio.WindowState=FormWindowState.Normal;studio.ClientSize=StudioUi.S(new Size(1512,890));
            studio.InitializeForChecks(id);
            void Capture(string section,string key)
            {
                studio.OpenPage(section,key);
                void Layout(Control c){_=c.Handle;foreach(Control child in c.Controls)Layout(child);c.PerformLayout();}
                Layout(studio);
                using var bmp=new Bitmap(studio.Width,studio.Height);
                studio.DrawToBitmap(bmp,new(Point.Empty,studio.Size));
                bmp.Save(Path.Combine(output,"Studio-"+section+".png"));
            }
            Capture("Maps","@mine");
            studio.ShowTools(form=>{
                void Layout(Control c){_=c.Handle;foreach(Control child in c.Controls)Layout(child);c.PerformLayout();}
                Layout(form);
                using var bmp=new Bitmap(form.Width,form.Height);
                form.DrawToBitmap(bmp,new(Point.Empty,form.Size));
                bmp.Save(Path.Combine(output,"Studio-Tools.png"));
                var entries=form.Controls.OfType<ListBox>().Single();
                Require(entries.Items.Count>=20,"Tool index incomplete.");
                Require(entries.ClientSize.Height%entries.ItemHeight==0&&entries.ClientSize.Height>=entries.ItemHeight*20,
                    "Tool list cut a row or showed fewer than 20 tools.");
                var inset=form.PointToScreen(Point.Empty);
                var bounds=entries.PointToScreen(Point.Empty);
                int x=(form.Width-form.ClientSize.Width)/2+bounds.X-inset.X;
                int y=form.Height-form.ClientSize.Height-(form.Width-form.ClientSize.Width)/2+bounds.Y-inset.Y;
                Require(Enumerable.Range(0,entries.ItemHeight).Any(d=>bmp.GetPixel(x+3,y+d).ToArgb()==StudioUi.Blue.ToArgb()),
                    "Selected tool was not drawn.");
            });
            Capture("Characters","rook");
            Capture("Attacks","ion-lance");
            Capture("Cutscenes","sos");
        }
        var s=PcSession.New(game);
        Require(s.ModFilmActive,"Opening did not start.");
        for(int i=0;i<60;i++)s.TickModFilm();
        PcModTools.WritePng(Path.Combine(output,"Intro.png"),s.RenderModFilm(),256,239);
        void Reload(){s=PcSession.Restore(game,s.Save());}
        void Talk(string key)
        {
            var ev=book.Field.Single(x=>x.Id==key);
            Require(s.State.ModLocation?.Id==ev.Location,"Wrong location before "+key);
            var map=book.Maps.Single(x=>x.Id==ev.Location);
            var residents=s.VisibleNpcs;
            var start=new Point(s.State.X,s.State.Y);
            var path=new Dictionary<Point,Point>{{start,start}};
            var queue=new Queue<Point>();
            queue.Enqueue(start);
            var end=new Point(ev.X,ev.Y+(key is "outside" or "escape" ? -16 : 16));
            while(!path.ContainsKey(end) && queue.TryDequeue(out var here))
            {
                foreach(var step in new Size[]{new(8,0),new(-8,0),new(0,8),new(0,-8)})
                {
                    var p=here+step;
                    if(path.ContainsKey(p) || !map.Open(p.X,p.Y) ||
                       residents.Any(n=>Math.Abs(n.X-p.X)<13 && Math.Abs(n.Y-p.Y)<13))continue;
                    path.Add(p,here);queue.Enqueue(p);
                }
            }
            Require(path.ContainsKey(end),$"Cannot reach {key} from {start} to {end}");
            var walk=new Stack<Point>();
            for(var p=end;p!=start;p=path[p])walk.Push(p);
            foreach(var p in walk)
                for(int i=0;i<8;i++)
                    if(!s.Move(Math.Sign(p.X-s.State.X),Math.Sign(p.Y-s.State.Y)))throw new InvalidDataException("Blocked on way to "+key);
            s.State.Facing=end.Y<ev.Y?0:1;s.Talk();
            Require(s.State.ModEvent?.Id==key,"Cannot talk to "+key);
        }
        void Text()
        {
            for(int i=0;i<50 && s.State.Dialogue!=null;i++)
            {
                if(s.ModFilmActive)s.SkipTrialScene();
                else if(s.State.Dialogue.Choice!=null)s.ChooseDialogue(0);
                else s.AdvanceDialogue();
            }
            Require(s.State.Dialogue==null,"Dialogue stalled.");
        }
        void Fight(string name)
        {
            var saved=s.Save();
            bool reinforced=false,transformed=false;
            for(int turn=0;turn<40 && s.State.Battle!=null;turn++)
            {
                var b=s.State.Battle;
                reinforced|=b.Enemies.Count>1;
                transformed|=s.State.Party.Any(p=>p.ActiveForm?.SpriteCurve==128);
                Console.WriteLine($"{name} round {b.Round} {s.State.Phase} party {string.Join(",",s.State.Party.Select(p=>p.Hp))} enemies {string.Join(",",b.Enemies.Select(p=>p.Hp))}");
                if(s.ModBattlePage!=null){s.AdvanceModBattle();continue;}
                if(s.State.Phase==PcPhase.Victory)
                {
                    Require(s.BeginVictoryPresentation(),"Victory rewards missing.");
                    for(int i=0;i<4000 && s.VictoryPresentationActive;i++){s.ConfirmVictoryPresentation();s.TickVictoryPresentation();}
                    break;
                }
                Require(s.State.Phase==PcPhase.Battle,"Defeat on sample route.");
                s.CommitAutomaticRound();
                b=s.State.Battle!;
                if(turn==0 && b.EventCursor<b.Events.Count && game.Data.BattleArtwork!=null)
                {
                    s.BeginBattlePresentation();
                    Require(s.SkipTrialScene() && !s.BattlePresentationActive,"Scene skip stalled.");
                }
                for(int i=0;i<2000 && b.EventCursor<b.Events.Count;i++)s.AdvanceEvent();
                if(turn==0)Require(PcSession.Restore(game,saved).State.Battle?.Round==1,"Restart failed.");
            }
            Require(s.State.Battle==null,"Fight did not finish.");
            if(name is "warden" or "boss")Require(reinforced && transformed,"Missing boss phase.");
            Text();
        }
        Reload();Text();
        Require(s.State.Party.Count==2,"Recruit failed.");
        Talk("refuge");Text();Reload();Talk("rest");Text();Talk("outside");Text();
        watch.Restart();
        for(int i=0;i<100;i++)PcFieldRenderer.Render(s,256,239);
        Console.WriteLine($"100 field frames in {watch.ElapsedMilliseconds} ms");
        string fork=s.Save();
        Talk("rescue");Text();Fight("rescue");Require(s.HasModFlag("key"),"No key.");
        Talk("mine");Text();Reload();Talk("warden");Text();
        Require(s.TrialReport().Any(line=>line.Contains("warden")),"No event report.");
        Fight("warden");Reload();
        Require(s.HasModFlag("campaign-complete"),"Missing ending.");
        Talk("beacon");Text();Talk("home");Text();Reload();
        Require(s.State.ModLocation?.Id=="ridge","Postgame failed.");
        s=PcSession.Restore(game,fork);
        Talk("mine");Text();Talk("warden");Text();Fight("guard");Fight("boss");
        Require(s.HasModFlag("campaign-complete"),"Missing alternate ending.");
        Console.WriteLine($"Passed {checks} chapter checks. Peak working set {Process.GetCurrentProcess().PeakWorkingSet64/1048576} MiB");
    }
}
