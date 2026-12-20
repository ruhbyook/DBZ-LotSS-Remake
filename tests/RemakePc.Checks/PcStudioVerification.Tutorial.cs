using System.Drawing;
using System.Windows.Forms;
using DbzLotss.RemakeRuntime;
using Lesson = DbzLotss.RemakePc.PcStudioTutorial.Lesson;

namespace DbzLotss.RemakePc;

internal sealed partial class PcLauncher
{
    internal static void VerifyTutorial(string path, PcContent content, string output, Action<bool,string> check)
    {
        string root = Path.Combine(output, "practice");
        PcStudioTutorial.Install(content, root, null);
        using var launcher = new PcLauncher(root);
        launcher.ShowMods();
        launcher.StartMod();
        check(launcher.Arguments.SequenceEqual(["--studio", PcStudioTutorial.Id]), "Tutorial opened as a game.");
        using var studio = new PcModStudio(content, false, true, projectRoot:root);
        studio.InitializeForChecks(launcher.Arguments[1]);
        studio.WindowState = FormWindowState.Normal;
        studio.ClientSize = StudioUi.S(new Size(1060,640));
        void Prepare(Control control)
        {
            _ = control.Handle;
            foreach (Control child in control.Controls) Prepare(child);
            control.PerformLayout();
        }
        void Capture(Form owner, string name, string expected)
        {
            Prepare(owner);
            var pointer = owner == studio ? Guide().Pointer! : owner.Controls.OfType<StudioPointer>().Single();
            pointer.Track();
            Prepare(owner);
            using var bmp = new Bitmap(owner.Width, owner.Height);
            owner.DrawToBitmap(bmp, new(Point.Empty, owner.Size));
            // WM_PRINT paints overlapping siblings in reverse order. Capture the
            // foreground window separately and composite only its window region.
            check(pointer.Parent!.Controls.GetChildIndex(pointer)==0, "Pointer behind editor");
            if (pointer.Region is { } region && pointer.Width>0 && pointer.Height>0)
            {
                using var layer = new Bitmap(pointer.Width,pointer.Height);
                pointer.DrawToBitmap(layer,new(Point.Empty,pointer.Size));
                using var surface = Graphics.FromImage(bmp);
                var offset=pointer.PointToScreen(Point.Empty);
                offset.Offset(-owner.Left,-owner.Top);
                surface.TranslateTransform(offset.X,offset.Y);
                surface.SetClip(region, System.Drawing.Drawing2D.CombineMode.Replace);
                surface.DrawImageUnscaled(layer,Point.Empty);
            }
            bmp.Save(Path.Combine(output, name + ".png"));
            check(pointer.Hint == expected, $"{name}: expected {expected}, got {pointer.Hint}.");
            check(pointer.TargetUncovered(), "Pointer intercepted the target in "+name);

        }
        PcStudioTutorial Guide() => studio.Controls.Find("tutorial",true).OfType<PcStudioTutorial>().Single();
        Capture(studio,"guide","Edit step 1");
        studio.ClientSize = StudioUi.S(new Size(1440,840));
        Capture(studio,"guide-wide","Edit step 1");
        studio.ClientSize = StudioUi.S(new Size(1060,640));
        var map = (PcMapEditor)studio.Current!;
        var toggle = Guide().Controls.OfType<Button>().Single(b=>b.Text == "Hide guide");
        launcher.InvokeOnClick(toggle,EventArgs.Empty);
        Guide().Pointer!.Track();
        check(Guide().Pointer!.Hint == null,"Collapsed guide still pointing.");
        launcher.InvokeOnClick(toggle,EventArgs.Empty);
        Capture(studio,"guide-restored","Edit step 1");
        check(Guide().Step == Lesson.Question, "Missing first lesson.");
        map.VerifyLessonEdit("entrance", "Investigate the signal?",Capture);
        check(Guide().Step == Lesson.Arrival, "Missing landing clue.");
        map.VerifyLessonEdit("arrival", "Find the keeper to the north.",Capture);
        Capture(studio,"guide-navigate","Open first-map");
        check(Guide().Step == Lesson.Island, "Question was not recognized.");
        map.ShowIsland(false);
        Capture(studio,"guide-island","Right-click water");
        map.VerifyLessonPaint(false,()=>Capture(studio,"guide-paint","Click to paint"));
        Capture(studio,"guide-block","Choose Block");
        check(Guide().Step == Lesson.Block, "Brush change was not recognized.");
        map.Undo(false);
        check(Guide().Step == Lesson.Island, "Undo skipped a lesson.");
        map.Undo(true);
        map.VerifyPointerScroll(check);
        map.ShowIsland(true);
        Capture(studio,"guide-pond","Click to block");
        map.VerifyLessonPaint(true,()=>{});
        check(Guide().Step == Lesson.Return, "The pond was not blocked.");
        map.VerifyLessonEdit("exit", "Signal found. Back home!",Capture);
        Capture(studio,"guide-route","Test the trip");
        studio.SavePage();
        Test(true);
        Guide().UpdateLesson(map);
        check(Guide().Step == Lesson.Keeper, "Missing second part.");
        launcher.InvokeOnClick(Guide().Shortcut,EventArgs.Empty);
        Capture(studio,"guide-place","Place keeper here");
        map.VerifyLessonEdit("keeper", "Help! They're after me!",Capture);
        check(Guide().Step == Lesson.Victory, "Missing post-battle step.");
        map.VerifyLessonEdit("victory", "I'm safe! Claim your pay at the pod.",Capture);
        Capture(studio,"guide-payout-shortcut","Set up the reward");
        map.VerifyLessonEdit("payout", "Rescue bounty: 50 Zeni!",Capture);
        Capture(studio,"guide-sound","Open Music and sound");
        map.VerifyLessonEdit("music", "",Capture);
        Capture(studio,"guide-save","Save your edits");
        check(Guide().Step == Lesson.Save, "Exit was not recognized.");
        studio.SavePage();
        studio.InitializeForChecks(PcStudioTutorial.Id);
        check(Guide().Step == Lesson.Test, "Saved lesson did not resume.");
        Capture(studio,"guide-test","Test your rescue");
        var finalMap = (PcMapEditor)studio.Current!;
        var keeper = finalMap.WorkingStory.Field.Single(e=>e.Id=="keeper");
        var fight = keeper.Steps[0];
        keeper.Steps[0] = fight with { Next="end" };
        Guide().UpdateLesson(finalMap);
        check(Guide().Step == Lesson.Battle,"Keeper can bypass victory.");
        keeper.Steps[0] = fight;
        Guide().UpdateLesson(finalMap);
        Test(false);
        Guide().UpdateLesson((PcMapEditor)studio.Current!);
        Capture(studio,"guide-copy","Make a copy");
        launcher.InvokeOnClick(Guide().Shortcut,EventArgs.Empty);
        var start = studio.Controls.OfType<PcStudioStart>().Single();
        start.VerifyRescueCopy(check);
        var library = new PcModLibrary(root, content.CampaignData);
        var zip = Path.Combine(output,"Island-Rescue.zip");
        library.Export(library.DirectoryFor("island-rescue"), zip);
        var fresh = new PcModLibrary(Path.Combine(output,"rescue-install"), content.CampaignData);
        check(fresh.Install(zip)=="island-rescue","Rescue failed to install.");
        PlayIsland(fresh.DirectoryFor("island-rescue"),false,null);

        void Test(bool route)
        {
            var start = new System.Diagnostics.ProcessStartInfo();
            Guide().PrepareTest(start,()=>{});
            check(!Guide().PollTest(),"Launch completed the lesson.");
            PlayIsland(Path.Combine(root,PcStudioTutorial.Id),route,PcTutorialRun.ForCheck(start));
            check(Guide().PollTest(),"Missing island completion.");
        }

        void PlayIsland(string directory,bool route,PcTutorialRun? run)
        {
            using var game = Program.LoadGameContent(path);
            game.ApplyMod(directory,PcModTools.ReadPng);
            var session = PcSession.New(game, skipOpening:true);
            void Talk(string expected, int answer)
            {
                int dy = expected == "keeper" ? -1 : 1;
                for (int i=0; i<96 && session.Move(0,dy); i++) { }
                session.Talk();
                check(session.State.ModEvent?.Id == expected, "Cannot reach "+expected);
                for (int i=0; i<15 && session.State.Dialogue != null; i++)
                {
                    run?.Observe(session);
                    if (session.State.Dialogue.Choice == 7) session.ChooseDialogue(answer);
                    else session.AdvanceDialogue();
                }
                run?.Observe(session);
            }
            Talk("entrance",1);
            check(session.State.ModLocation == null, "No should stay home.");
            Talk("entrance",0);
            check(session.State.ModLocation?.Id == "first-map", "Yes should visit the island.");
            if (run != null) check(!Guide().PollTest(),"Arrival completed the lesson.");
            int before = session.State.Zeni;
            Talk("exit",0);
            check(session.State.ModLocation == null && session.State.Zeni == before, "Early departure paid a bounty.");
            if (route) return;
            if (run != null) check(!Guide().PollTest(),"Early exit completed the rescue.");
            Talk("entrance",0);
            Talk("keeper",0);
            check(session.State.Battle != null && !session.HasModFlag("safe"), "Expected the keeper fight.");
            for (int i=0; i<40 && session.State.Phase == PcPhase.Battle; i++)
            {
                session.CommitAutomaticRound();
                var battle = session.State.Battle!;
                for (int j=0; j<2000 && battle.EventCursor<battle.Events.Count; j++) session.AdvanceEvent();
            }
            check(session.State.Phase == PcPhase.Victory && session.BeginVictoryPresentation(), "Starter fight failed.");
            for (int i=0; i<4000 && session.VictoryPresentationActive; i++)
            {
                session.ConfirmVictoryPresentation();
                session.TickVictoryPresentation();
            }
            run?.Observe(session);
            for (int i=0; i<15 && session.State.Dialogue != null; i++) session.AdvanceDialogue();
            check(session.HasModFlag("safe"), "Winning did not mark the rescue.");
            session = PcSession.Restore(game, session.Save());
            int won = session.State.Zeni;
            Talk("exit",0);
            check(session.State.ModLocation == null && !session.HasModFlag("safe") && session.State.Zeni == won + 50, "Missing payout.");
            Talk("entrance",0);
            check(session.VisibleNpcs.All(n => n.X != 152 || n.Y != 88), "Keeper respawned.");
            Talk("exit",0);
            check(session.State.Zeni == won + 50, "Paid twice.");
        }
        check(!File.Exists(Path.Combine(root,"active.json")), "Changed the default mod.");
        Console.WriteLine("Tutorial launcher, edits, undo, resume, choices and return verified.");
    }
}

internal sealed partial class PcMapEditor
{
    internal void VerifyLessonEdit(string id, string text,Action<Form,string,string> capture)
    {
        inspectChapter = dialog =>
        {
            if (dialog.Text == "Music and sound")
            {
                var picks = dialog.Controls.OfType<StudioPicker>().ToArray();
                capture(dialog,"guide-music","Choose the island music");
                var track = picks.Single(b=>b.AccessibleName=="Music");
                track.SelectedItem=track.Items.Cast<string>().First(x=>x.StartsWith("Outdoor (late)"));
                capture(dialog,"guide-effect","Add an arrival sound");
                picks.Single(b=>b.AccessibleName=="On entry").SelectedItem="Arrival";
                capture(dialog,"guide-sound-ok","Confirm the island sound");
                return DialogResult.OK;
            }
            if (dialog.Text == "Place event")
            {
                capture(dialog,"guide-event","Type keeper");
                dialog.Controls.OfType<TextBox>().Single(b=>b.AccessibleName=="Event ID").Text="keeper";
                capture(dialog,"guide-confirm","Confirm to write the rescue");
                return DialogResult.OK;
            }
            if (dialog.Text == "Quest rewards before dialogue")
            {
                capture(dialog,"guide-zeni","Enter 50 Zeni");
                dialog.Controls.OfType<NumericUpDown>().Single(b=>b.AccessibleName=="Award Zeni").Value=50;
                capture(dialog,"guide-zeni-ok","Confirm payment");
                return DialogResult.OK;
            }
            capture(dialog,"guide-"+id,id switch
            {
                "entrance" => "Type your question here",
                "arrival" => "Point north to the keeper",
                "keeper" => "Ask for help against the attackers",
                "victory" => "Send the player to the pod for payment",
                "payout" => "Write the bounty message",
                _ => "Write your farewell here"
            });
            var fields = dialog.Controls.OfType<Panel>().SelectMany(p=>p.Controls.Cast<Control>()).ToArray();
            T Field<T>(string key) where T:Control => fields.OfType<T>().Single(b=>b.AccessibleName==key);
            Field<TextBox>("Dialogue pages").Text=text;
            if(id=="exit") Field<TextBox>("Step label").Text="home";
            if(id=="keeper")
            {
                var pick=Field<StudioPicker>("Base battle");
                capture(dialog,"guide-enemy",$"Choose group {PracticeGroup()} for a starter fight");
                pick.SelectedItem=pick.Items.Cast<string>().First(x=>x.StartsWith(PracticeGroup()+" "));
            }
            if(id=="victory") Field<TextBox>("Set flag").Text="safe";
            if(id=="payout")
            {
                Field<TextBox>("Needs flag").Text="safe";
                Field<StudioPicker>("Otherwise").SelectedItem="home";
                Field<TextBox>("Clear flag").Text="safe";
                capture(dialog,"guide-rewards","Set the bounty in Rewards");
                InvokeOnClick(fields.OfType<Button>().Single(b=>b.Text=="Rewards"),EventArgs.Empty);
            }
            capture(dialog,"guide-"+id+"-apply","Apply your changes");
            InvokeOnClick(fields.OfType<Button>().Single(b=>b.Text=="Apply step"),EventArgs.Empty);
            return dialog.DialogResult;
        };
        try
        {
            if (id=="keeper")
            {
                previous=-1;
                PaintAt(new(MouseButtons.Left,1,Origin.X+9*Unit+4,Origin.Y+5*Unit+4,0));
            }
            else InvokeOnClick(Guide!.Shortcut,EventArgs.Empty);
        }
        finally { inspectChapter = null; }
    }

    internal void VerifyPointerScroll(Action<bool,string> check)
    {
        scale.SelectedIndex = 5;
        canvas.PanTo(Point.Empty);
        InvokeOnClick(rail.Controls[2], EventArgs.Empty);
        Guide!.Pointer!.Track();
        check(Guide.Pointer.Hint=="Find pond","Offscreen pond did not offer to recenter.");
        ShowIsland(true);
        Guide.Pointer.Track();
        check(Guide.Pointer.Hint=="Click to block","Lost pond on zoom change.");
    }

    internal void VerifyLessonPaint(bool block,Action sampled)
    {
        previous = -1;
        stroke = false;
        if (!block) PaintAt(new(MouseButtons.Right,1,Origin.X+3*Unit+4,Origin.Y+6*Unit+4,0));
        sampled();
        PaintAt(new(MouseButtons.Left,1, Origin.X+10*Unit+4, Origin.Y+6*Unit+4,0));
        Notify();
    }
}

internal sealed partial class PcStudioStart
{
    internal void VerifyRescueCopy(Action<bool,string> check)
    {
        check(Template == ProjectTemplate.Copy && Selected?.Id == PcStudioTutorial.Id &&
            id.Text == "island-rescue" && create.Enabled, "Tutorial copy was not ready.");
        InvokeOnClick(create, EventArgs.Empty);
    }
}
