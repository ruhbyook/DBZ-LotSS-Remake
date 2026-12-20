using System.Drawing;
using System.Windows.Forms;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakePc;

internal sealed partial class PcWorkshop
{
    internal static void Verify(PcModStudio studio, string output, Action<bool,string> check, Action<PcTutorialRun> playRun)
    {
        PcStudioTutorial Panel() => studio.Controls.Find("tutorial",true).OfType<PcStudioTutorial>().Single();
        void Capture(Form window, string name, string? hint = null)
        {
            void Prepare(Control c)
            {
                _=c.Handle;
                foreach(Control child in c.Controls) Prepare(child);
                c.PerformLayout();
            }
            Prepare(window);
            var pointer = window==studio ? Panel().Pointer! : window.Controls.OfType<StudioPointer>().Single();
            pointer.Track();
            check(pointer.Hint!=null && (hint==null || pointer.Hint==hint) && pointer.TargetUncovered(),
                $"{name}: expected {hint}, found {pointer.Hint}.");
            using var bmp = new Bitmap(window.Width,window.Height);
            window.DrawToBitmap(bmp,new(Point.Empty,window.Size));
            if (pointer.Region is { } region)
            {
                using var layer = new Bitmap(pointer.Width,pointer.Height);
                pointer.DrawToBitmap(layer,new(Point.Empty,pointer.Size));
                using var g = Graphics.FromImage(bmp);
                var offset=pointer.PointToScreen(Point.Empty);
                g.TranslateTransform(offset.X-window.Left,offset.Y-window.Top);
                g.SetClip(region,System.Drawing.Drawing2D.CombineMode.Replace);
                g.DrawImageUnscaled(layer,Point.Empty);
            }
            bmp.Save(Path.Combine(output,"workshop-"+name+".png"));
        }
        void Go(string expected)
        {
            var panel=Panel();
            check(panel.Shortcut.Text==expected,$"Wanted {expected}, found {panel.Shortcut.Text}");
            studio.Current!.UseTool(panel.Shortcut);
        }
        DialogResult Fill(Form dialog)
        {
            var all = Fields(dialog).ToArray();
            T Get<T>(string caption) where T:Control => all.OfType<T>().Single(x=>x.AccessibleName==caption);
            void Click(string text)=>studio.Current!.UseTool(ButtonNamed(dialog,text));
            switch(dialog.Text)
            {
                case "Duplicate fighter":
                    Capture(dialog,"duplicate","Type spark");
                    Get<TextBox>("Fighter ID").Text="spark";
                    Get<TextBox>("Name (7 letters)").Text="Spark";
                    break;
                case "Recolor fighter":
                    Get<NumericUpDown>("Hue shift").Value=120;
                    Capture(dialog,"hue","Confirm");
                    break;
                case "Sprite frames   /   spark":
                    all.OfType<ListBox>().Single().SelectedItem="guard";
                    Capture(dialog,"guard","Flash copy");
                    Click("Flash copy");
                    all.OfType<TextBox>().Single().Text="charge";
                    Click("Rename");
                    Capture(dialog,"frame","Apply sheet");
                    Click("Apply sheet");
                    return DialogResult.OK;
                case "Duplicate move":
                    Get<TextBox>("New move ID").Text="surge";
                    break;
                case "Level attacks":
                    Get<StudioPicker>("Primary").SelectedItem="surge";
                    var extra=all.OfType<CheckedListBox>().Single();
                    for(int i=0;i<extra.Items.Count;i++)extra.SetItemChecked(i,extra.Items[i].ToString()=="piston");
                    Capture(dialog,"loadout","Confirm");
                    break;
                case "New film":
                    Get<TextBox>("Film ID").Text="wake";
                    break;
                case "Shot    /    60 frames per second":
                    Get<TextBox>("Caption").Text="Warning! Beacon offline!";
                    Get<StudioPicker>("Sound").SelectedItem="pulse";
                    break;
                case "Event properties":
                    Capture(dialog,"field","Choose fighter/spark/field");
                    Get<StudioPicker>("Sprite").SelectedItem="fighter/spark/field";
                    break;
                case "sentry   /   Step 1":
                    Get<TextBox>("Dialogue pages").Text="Intruder! Stand down!";
                    Get<StudioPicker>("Cutscene").SelectedItem="wake";
                    var battle=Get<StudioPicker>("Base battle");
                    battle.SelectedItem=battle.Items.Cast<string>().First(x=>x.StartsWith("spark "));
                    Capture(dialog,"event","Apply step");
                    Click("Apply step");
                    return dialog.DialogResult;
                default:
                    if(dialog.Text.EndsWith("Actor tracks"))
                    {
                        Click("Add actor");
                        Capture(dialog,"tracks","Apply tracks");
                        Click("Apply tracks");
                        return dialog.DialogResult;
                    }
                    check(dialog.Text.StartsWith("Actor movement"),dialog.Text);
                    Get<StudioPicker>("Sprite").SelectedItem="fighter/spark/field";
                    Capture(dialog,"pose","Use only this");
                    Click("Use only this");
                    Get<NumericUpDown>("To X").Value=152;
                    Get<NumericUpDown>("To Y").Value=88;
                    break;
            }
            return DialogResult.OK;
        }
        studio.WindowState=FormWindowState.Normal;
        studio.ClientSize=StudioUi.S(new Size(1060,640));
        studio.InitializeForChecks(Id);
        check(!studio.Controls.OfType<PcStudioStart>().Any(),"Workshop opened the project picker.");
        check(studio.Current is PcMapEditor,"Workshop skipped the Maps tab.");
        Capture(studio,"navigation","Characters");
        studio.ClickWorkshopCharacters();
        Panel().Workshop!.Inspect=Fill;
        Capture(studio,"choose-robot","Select rook");
        ((PcCharacterEditor)studio.Current!).Navigate("rook");
        Capture(studio,"begin","Duplicate");
        Go("Duplicate");
        Go("Recolor");
        Go("Edit frames");
        Capture(studio,"spark","Save edits");
        Go("Save edits");
        Go("Attacks");
        Go("Copy move");
        Capture(studio,"surge","Name the move");
        ((PcAttackEditor)studio.Current!).VerifySurge();
        Go("Save edits");
        studio.InitializeForChecks(Id);
        Go("Characters");
        Panel().Workshop!.Inspect=Fill;
        Go("Choose moves");
        Go("Save edits");
        Go("Attacks");
        Capture(studio,"timing","Choose charge");
        var keys=((PcAttackEditor)studio.Current!).KeyGrid;
        keys.Rows[0].Cells[0].Value="charge";
        Capture(studio,"frames","Set frames");
        keys.Rows[0].Cells[1].Value=18;
        Go("Save edits");
        Go("Cutscenes");
        Go("New film");
        Go("Edit shot");
        Go("Actor tracks");
        Capture(studio,"wake","Save edits");
        Go("Save edits");
        Go("Maps");
        Go("Edit sentry");
        Go("Link battle");
        Go("Save edits");
        Capture(studio,"test","Playtest   F5");
        var map = (PcMapEditor)studio.Current!;
        void Broken(string id, Func<PcModFieldEvent,PcModFieldEvent> breakEvent)
        {
            var field = map.WorkingStory.Field;
            int index = Array.FindIndex(field,e=>e.Id==id);
            var original = field[index];
            field[index] = breakEvent(original);
            Panel().Workshop!.Update(map);
            check(!Panel().Workshop!.Ready,"Accepted broken "+id);
            field[index] = original;
            Panel().Workshop!.Update(map);
            check(Panel().Workshop!.Ready,"Did not recover "+id);
        }
        Broken("entrance",e=>e with { Steps=[e.Steps[0] with { Yes="end" }, e.Steps[1]] });
        Broken("exit",e=>e with { Steps=[e.Steps[0] with { Travel=null }] });
        Broken("sentry",e=>e with { Repeat=true });
        Broken("sentry",e=>e with { Steps=[e.Steps[0] with { Next="end" },e.Steps[1]] });
        var launch = new System.Diagnostics.ProcessStartInfo();
        Panel().PrepareTest(launch,()=>{});
        check(!Panel().PollTest(),"Launch completed Storm Watch.");
        playRun(PcTutorialRun.ForCheck(launch));
        check(Panel().PollTest(),"No Storm Watch completion.");
        Panel().Workshop!.Update(studio.Current!);
        Go("Make a copy");
        var start=studio.Controls.OfType<PcStudioStart>().Single();
        studio.Current!.UseTool(ButtonNamed(start,"Create project"));
    }
}

internal sealed partial class PcModStudio
{
    internal void ClickWorkshopCharacters() => InvokeOnClick(tabs["Characters"], EventArgs.Empty);
}

internal sealed partial class PcAttackEditor
{
    internal void VerifySurge()
    {
        label.Text="Storm Surge";
        damage.Value=115;
        ki.Value=4;
    }
}

internal sealed partial class PcLauncher
{
    internal static void VerifyWorkshop(string path, PcContent content, string output, Action<bool,string> check)
    {
        string root=Path.Combine(output,"advanced");
        PcStudioTutorial.Install(content,root,null);
        using var launcher=new PcLauncher(root);
        launcher.ShowMods();
        launcher.mods.SelectedItem=launcher.mods.Items.Cast<PcModLibrary.Entry>().Single(m=>m.Id==PcWorkshop.Id);
        launcher.StartMod();
        check(launcher.Arguments.SequenceEqual(["--studio",PcWorkshop.Id]),"Wrong workshop destination.");
        using (var studio=new PcModStudio(content,false,true,projectRoot:root))
            PcWorkshop.Verify(studio,output,check,run=>PlayStorm(Path.Combine(root,PcWorkshop.Id),run));
        var library=new PcModLibrary(root,content.CampaignData);
        var zip=Path.Combine(output,"Storm-Watch.zip");
        library.Export(library.DirectoryFor("storm-watch"),zip);
        var fresh=new PcModLibrary(Path.Combine(output,"storm-install"),content.CampaignData);
        string dir=fresh.DirectoryFor(fresh.Install(zip));
        var m=fresh.Validate(dir).Manifest;
        var cast=PcModFiles.Read<PcModCharacter[]>(dir,m.Characters!);
        var spark=cast.Single(c=>c.Id=="spark");
        var rook=cast.Single(c=>c.Id=="rook");
        check(spark.Sheet!=rook.Sheet && spark.Portrait!=rook.Portrait && spark.Levels[0].Attack=="surge","Fighter changed after export.");
        var surge=PcModFiles.Read<PcModAnimation[]>(dir,m.Animations!).Single(a=>a.Id=="surge");
        check(surge.Keys[0] is {Pose:"charge",Frames:18} && surge.KiCost==4,"Lost charge pose or KI cost.");
        PlayStorm(dir,null);
        void PlayStorm(string dir,PcTutorialRun? run)
        {
            using var game=Program.LoadGameContent(path);
            game.ApplyMod(dir,PcModTools.ReadPng);
            var session=PcSession.New(game,skipOpening:true);
            bool shown=false;
            void Text()
            {
                for(int i=0;i<25 && session.State.Dialogue!=null;i++)
                {
                    run?.Observe(session);
                    if(session.ModFilmActive){shown=true;session.SkipTrialScene();}
                    else if(session.State.Dialogue.Choice==7)session.ChooseDialogue(0);
                    else session.AdvanceDialogue();
                }
                run?.Observe(session);
            }
            void Talk(int y,string id)
            {
                for(int i=0;i<96 && session.Move(0,y);i++){}
                session.Talk();
                check(session.State.ModEvent?.Id==id,"Cannot reach "+id);
                Text();
            }
            Talk(1,"entrance");
            Talk(-1,"sentry");
            check(shown && session.State.Battle!=null,"Missing film or fight.");
            for(int i=0;i<40 && session.State.Phase==PcPhase.Battle;i++)
            {
                session.CommitAutomaticRound();
                var b=session.State.Battle!;
                for(int j=0;j<2000 && b.EventCursor<b.Events.Count;j++) session.AdvanceEvent();
            }
            check(session.State.Phase==PcPhase.Victory && session.BeginVictoryPresentation(),"Robot did not fall.");
            for(int i=0;i<4000 && session.VictoryPresentationActive;i++)
            {
                session.ConfirmVictoryPresentation();
                session.TickVictoryPresentation();
            }
            Text();
            Talk(1,"exit");
            check(session.State.ModLocation==null,"Storm Watch return failed.");
        }
        Console.WriteLine("Storm Watch verified through ZIP install, film, battle and return.");
    }
}
