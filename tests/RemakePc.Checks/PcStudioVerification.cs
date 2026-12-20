using System.Drawing;
using System.Windows.Forms;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakePc;

// Runs against disposable projects and unshown WinForms controls. No game
// window, user profile, keyboard input, restart or sound device is involved.
internal static class PcStudioVerification
{
    private sealed class ValidationProbe : Form
    {
        internal bool Apply()
        {
            DialogResult=DialogResult.OK;
            var closing=new FormClosingEventArgs(CloseReason.UserClosing,false);
            OnFormClosing(closing);
            return !closing.Cancel;
        }
    }

    internal static void Run(string path, string output)
    {
        if (Directory.Exists(output)) throw new IOException("Choose a fresh Studio test folder.");
        Directory.CreateDirectory(output);
        output = Path.GetFullPath(output);
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        string root = Path.Combine(output, "mods");
        int checks = 0;
        void Require(bool ok, string error) { if (!ok) throw new InvalidDataException(error); checks++; }
        using var content = PcStudioLoading.Verify(path, output, Require);
        var library = new PcModLibrary(root, content.CampaignData);
        using (var probe=new ValidationProbe())
        {
            var input=new TextBox {Text="Keep this draft"};
            probe.Controls.Add(input);
            int commits=0;
            StudioUi.BeforeApply(probe,input,()=>{if(input.Text.Length>10)throw new InvalidDataException("Too long");});
            StudioUi.BeforeApply(probe,input,()=>commits++);
            Require(!probe.Apply() && commits==0 && input.Text=="Keep this draft" && probe.DialogResult==DialogResult.None,
                "Invalid input closed the editor or applied a partial change.");
            input.Text="Corrected";
            Require(probe.Apply() && commits==1,"Could not apply a corrected draft.");
        }
        using (var blank = new PcModStudio(content, false, true, projectRoot: root))
        {
            blank.PrepareStart();
            Require(blank.Current == null && Children(blank).OfType<Button>().All(b => !b.Enabled ||
                !new[] { "Check", "Save", "Export ZIP", "Set as default" }.Contains(b.Text.Trim())), "Empty studio exposed project actions.");
        }
        string folder = library.Create(content, "The Signal", "signal", ProjectTemplate.Example);
        string dir = library.DirectoryFor(folder);
        string starter = library.Create(content, "Starter", "starter", ProjectTemplate.Island);
        PcLauncher.Verify(root, output, Require);
        VerifyStart(content, path, output, Require);
        PcModStudio.VerifyProjects(content, output, Require);
        PcModStudio.VerifyLayout(content, root, folder, output, Require);
        var original = library.Validate(dir);
        string copy = library.Create(content, "Signal copy", "signal-copy", ProjectTemplate.Copy, dir);
        var clone = library.DirectoryFor(copy);
        var zip = Path.Combine(output, "test.zip");
        library.Export(clone, zip);
        library.Export(clone, zip, overwrite: true);
        var fresh = new PcModLibrary(Path.Combine(output, "installed"), content.CampaignData);
        Require(fresh.Install(zip) == copy, "Reinstall failed.");
        Require(fresh.Validate(fresh.DirectoryFor(copy)).Revision == library.Validate(clone).Revision, "Round trip changed data.");
        var actors = PcModFiles.Read<PcModCharacter[]>(clone, "characters.json");
        var initial = actors[0];
        actors[0] = initial with { Name = "Too many letters" };
        bool rejected = false;
        try { library.SaveFile(clone, "characters.json", actors); } catch (InvalidDataException) { rejected = true; }
        Require(rejected && PcModFiles.Read<PcModCharacter[]>(clone, "characters.json")[0].Name == initial.Name, "Invalid edit escaped.");
        actors[0] = initial with { Name = "Echo" }; library.SaveFile(clone, "characters.json", actors);
        Require(PcModFiles.Read<PcModCharacter[]>(clone, "characters.json")[0].Name == "Echo", "Missing fighter change.");

        using var studio = new PcModStudio(content, false, true, folder, root);
        studio.WindowState = FormWindowState.Normal;
        studio.ClientSize = StudioUi.S(new Size(1440,840));
        studio.InitializeForChecks(folder);
        void Capture(string name)
        {
            void Prepare(Control c)
            {
                _ = c.Handle;
                foreach (Control child in c.Controls) Prepare(child);
                c.PerformLayout();
            }
            Prepare(studio);
            using var image = new Bitmap(studio.Width, studio.Height);
            studio.DrawToBitmap(image, new Rectangle(Point.Empty, studio.Size));
            image.Save(Path.Combine(output, name + ".png"));
            Require(studio.Current?.Width > StudioUi.S(700) && studio.Current.Height > StudioUi.S(420), "Workspace collapsed in " + name);
        }
        studio.OpenPage("Maps", "relay");
        Capture("map");
        var explorer = Children(studio).OfType<TreeView>().Single();
        // Windows 10 2004 and later accept a dark title bar.
        Require(Environment.OSVersion.Version.Build < 19041 || StudioTheme.Applied(studio) == "dark title", "Studio kept a light title bar.");
        Require(StudioTheme.Applied(explorer) == "DarkMode_Explorer", "The project tree kept light scrollbars.");
        Require(Children(studio.Current!).OfType<StudioCheck>().Count(c => c.Text is "Grid" or "Walls" or "Exits") == 3 &&
            Children(studio.Current!).OfType<StudioCheck>().All(c => c.Width >= c.GetPreferredSize(Size.Empty).Width),
            "Map toggles are light or cut off.");
        var allTools = Children(studio).OfType<Button>().Single(b => b.Text.Trim() == "All tools");
        var saveTool = Children(studio).OfType<Button>().Single(b => b.Text.Trim() == "Save");
        bool Inline() => allTools.Parent!.Top == saveTool.Parent!.Top;
        Require(!Inline() && allTools.Parent!.Top > saveTool.Parent!.Top, "Page tabs did not wrap below the tools in a 1440 px window.");
        studio.ClientSize = StudioUi.S(new Size(1920, 900));
        var strip = allTools.Parent!;
        Require(Inline() && strip.Right <= strip.Parent!.ClientSize.Width && strip.Bottom <= strip.Parent.ClientSize.Height,
            "A wide window kept a separate row of page tabs.");
        Capture("wide");
        studio.ClientSize = StudioUi.S(new Size(1440, 840));
        Require(!Inline(), "Page tabs stayed on the header after narrowing.");
        var place = Children(studio.Current!).OfType<Label>().Single(l => l.Text.Contains("\nStart"));
        Require(place.Height >= TextRenderer.MeasureText(place.Text, place.Font, new Size(place.Width, 0), TextFormatFlags.WordBreak).Height,
            "Map properties cut off their last line.");
        var find = Children(studio).OfType<TextBox>().Single(t => t.AccessibleName == "Search project");
        Require(explorer.Nodes["Campaign maps"]!.Nodes.Count == content.Data.Maps.Count, "Campaign maps missing from explorer.");
        explorer.Nodes["Attacks"]!.Expand();
        find.Text = "RADITZ";
        Require(explorer.Nodes.Cast<TreeNode>().Any(n => n.Name == "npc-map-0-48") &&
            explorer.Nodes.Cast<TreeNode>().Any(n => n.Name == "script-1"), "NPC or script search failed.");
        Capture("search");
        find.Clear();
        Require(explorer.Nodes["Attacks"]!.IsExpanded, "Search lost expanded folders.");
        studio.OpenPage("Maps", "@the-pod");
        Capture("campaign");
        studio.OpenPage("Maps", "#npc-room-0-0");
        Capture("residents");
        ((PcMapEditor)studio.Current!).InspectProperties(output);
        ((PcMapEditor)studio.Current!).VerifyThumbnails(output, Require);
        studio.OpenPage("Maps", "#npc-map-0-48");
        Capture("raditz");
        studio.ClientSize = StudioUi.S(new Size(1060,640));
        studio.OpenPage("Maps", "@rook");
        Capture("compact");
        var historyButton=Children(studio).OfType<Button>().Single(b=>b.Text.Trim()=="History");
        Require(historyButton.Bottom<=historyButton.Parent!.ClientSize.Height,"Compact toolbar clipped History.");
        ((PcMapEditor)studio.Current!).VerifyWorkspace(Require);
        studio.ClientSize = StudioUi.S(new Size(1440,840));
        ((PcMapEditor)studio.Current!).VerifyEdits(Require);
        ((PcMapEditor)studio.Current!).VerifyPainting(Require, Capture);
        ((PcMapEditor)studio.Current!).VerifyClipboard(Require, Capture);
        ((PcMapEditor)studio.Current!).VerifyResidents(Require);
        Capture("script");
        studio.Check();
        Require(studio.Current!.Dirty && library.Validate(dir).Revision == original.Revision, "Checking map edits saved them.");
        find.Text = "rook";
        studio.SavePage();
        Require(!studio.Current.Dirty, "Save did not clear edits.");
        Require(explorer.Nodes.Cast<TreeNode>().Any(n => n.Name == "Characters/rook"), "Save lost filtered results.");
        find.Clear();
        Require(explorer.Nodes["Attacks"]!.IsExpanded, "Save collapsed project.");
        Require(PcModStudio.Launch("--playtest", folder).ArgumentList.TakeLast(2).SequenceEqual(["--playtest", folder]),
            "Playtest target changed.");
        Require(library.Validate(dir).Revision != original.Revision, "Map changes were not saved.");
        string changes = Path.Combine(output, "campaign.zip");
        library.Export(dir, changes);
        Require(fresh.Validate(fresh.DirectoryFor(fresh.Install(changes))).Revision == library.Validate(dir).Revision,
            "Campaign edits were lost in ZIP export.");
        static IEnumerable<Control> Children(Control parent)
        {
            foreach (Control c in parent.Controls)
            {
                yield return c;
                foreach (var sub in Children(c)) yield return sub;
            }
        }
        foreach (var tab in new[] { "Characters", "Attacks", "Cutscenes", "Dialogue", "Stats" })
        {
            studio.OpenPage(tab);
            Capture(tab);
            studio.ClientSize = StudioUi.S(new Size(1014,640));
            Capture("compact-" + tab);
            studio.ClientSize = StudioUi.S(new Size(1440,840));
            Require(!studio.Current!.Dirty, tab + " changed on open.");
            var widgets = Children(studio.Current).ToList();
            var before = library.Validate(dir).Revision;
            switch (tab)
            {
                case "Characters":
                    widgets.OfType<DataGridView>().Single().Rows[0].Cells[1].Value = 282;
                    ((PcCharacterEditor)studio.Current).VerifyUndo(Require);
                    break;
                case "Attacks":
                    Require(widgets.OfType<NumericUpDown>().Count() == 2 && widgets.OfType<NumericUpDown>().All(StudioTheme.Skinned),
                        "Attack number boxes kept light arrows.");
                    var keys = widgets.OfType<DataGridView>().Single();
                    Require(keys.Columns[0] is DataGridViewComboBoxColumn && keys.Columns[5] is DataGridViewComboBoxColumn &&
                        keys.Columns[7] is DataGridViewComboBoxColumn,"Missing attack pickers.");
                    var frames = keys.RowCount;
                    var attack = (PcAttackEditor)studio.Current;
                    keys.CurrentCell = keys.Rows[0].Cells[0];
                    attack.Change(0);
                    Require(keys.RowCount == frames + 1 && keys.CurrentCell.RowIndex == 1, "Duplicate key selection failed.");
                    var cells=keys.CurrentRow!.Cells;
                    cells[7].Value="pulse";
                    Require(Enumerable.Range(8,4).All(i=>cells[i].Value!=null),"New projectile lacks coordinates.");
                    cells[7].Value="";
                    Require(Enumerable.Range(8,4).All(i=>cells[i].Value==null),"Removed projectile left stale coordinates.");
                    attack.Change(2);
                    Require(keys.RowCount == frames && keys.CurrentCell.RowIndex == 1, "Removing a key skipped the next frame.");
                    widgets.OfType<TextBox>().Single(t => t.MaxLength == 16).Text = "Nova";
                    attack.VerifyUndo(Require);
                    break;
                case "Cutscenes":
                    var seek = widgets.OfType<TrackBar>().Single();
                    seek.Value = seek.Maximum;
                    Require(widgets.OfType<ListBox>().Single().SelectedIndex == 1, "Seeking lost the last shot.");
                    ((PcFilmPreview)studio.Current).Remove();
                    Require(widgets.OfType<ListBox>().Single().Items.Count == 1 && seek.Value <= seek.Maximum, "Shot removal left an invalid selection.");
                    ((PcFilmPreview)studio.Current).VerifyUndo(Require);
                    break;
                case "Dialogue":
                    var draft = widgets.OfType<TextBox>().Single(t => t.Multiline);
                    var lines = widgets.OfType<ListBox>().Single();
                    draft.Text = new string('x', 25);
                    lines.SelectedIndex = 1;
                    bool failed = false;
                    try { studio.SavePage(); } catch (InvalidDataException) { failed = true; }
                    Require(failed && lines.SelectedIndex == 0 && draft.Text.Length == 25 && studio.Current.Dirty &&
                        library.Validate(dir).Revision == before, "Invalid dialogue was saved or lost.");
                    draft.Text = "A second signal!";
                    ((PcDialogueEditor)studio.Current).VerifyUndo(Require);
                    break;
                case "Stats":
                    var stats = widgets.OfType<DataGridView>().Single();
                    var view = widgets.OfType<StudioPicker>().Single();
                    var filter = widgets.OfType<TextBox>().Single();
                    stats.Rows[0].Cells[1].Value = 123;
                    filter.Text = "Raditz";
                    Require(stats.CurrentRow?.Index == 2, "Actor search failed.");
                    view.SelectedIndex = 1;
                    Require(view.Text.Contains("Goku") && stats.CurrentRow!.Cells[1].Value!.ToString() == "80", "Level row mismatch.");
                    stats.CurrentRow!.Cells[1].Value = 91;
                    Capture("levels");
                    view.SelectedIndex = 7;
                    stats.CurrentRow!.Cells[1].Value = 71;
                    view.SelectedIndex = 0;
                    Require(stats.CurrentRow!.Cells[1].Value!.ToString() == "123", "Actor edits lost after switching views.");
                    ((PcStatsEditor)studio.Current).VerifyUndo(Require);
                    break;
            }
            Require(studio.Current.Dirty, tab + " edit was ignored.");
            var history = Children(studio.Current).OfType<Button>().Where(b => b.Text is "Undo" or "Redo").ToArray();
            Require(history.Length == 2 && history[0].Enabled == studio.Current.CanUndo && history[1].Enabled == studio.Current.CanRedo,
                tab + " Undo and Redo buttons are missing or out of date.");
            studio.Check();
            Require(studio.Current.Dirty && library.Validate(dir).Revision == before, tab + " check wrote an unsaved draft.");
            studio.SavePage();
            Require(!studio.Current.Dirty && library.Validate(dir).Revision != before, tab + " failed to save.");
        }
        Require(PcModFiles.Read<PcModCharacter[]>(dir, "characters.json")[0].Levels[0].Hp == 282, "Fighter HP edit did not stick.");
        Require(PcModFiles.Read<PcModAnimation[]>(dir, "animations.json")[0].Name == "Nova", "Move name did not stick.");
        Require(PcModFiles.Read<PcModDialogue>(dir, "dialogue.json").Replacements.Single().Text == "A second signal!", "Text edit did not stick.");
        Require(PcModFiles.Read<PcModStats>(dir, "stats.json").Actors.Single().Hp == 123, "Stat edit did not stick.");
        var revised = library.Validate(dir);
        Require(revised.Curves[0].Levels[0].Hp == 91 && revised.Curves[6].Levels[0].Hp == 71, "Party growth edits lost.");
        var badStats = PcModFiles.Read<PcModStats>(dir, "stats.json");
        badStats.Levels[0].Experience = 99999;
        rejected = false;
        try { library.SaveFile(dir, "stats.json", badStats); } catch (InvalidDataException) { rejected = true; }
        Require(rejected && library.Validate(dir).Revision == revised.Revision, "New descending XP thresholds accepted.");
        var finalZip = Path.Combine(output, "edited.zip");
        library.Export(dir, finalZip);
        var archive = new PcModLibrary(Path.Combine(output, "roundtrip"), content.CampaignData);
        var installed = archive.DirectoryFor(archive.Install(finalZip));
        Require(archive.Validate(installed).Revision == revised.Revision, "Export after editing every tab changed the project.");
        studio.InitializeForChecks(starter);
        studio.OpenPage("Maps","@entrance");
        studio.ClientSize = StudioUi.S(new Size(1014,640));
        Capture("compact-island");
        ((PcMapEditor)studio.Current!).VerifyCompactMap(Require);
        var page = studio.Current!;
        int narrow = page.Width;
        studio.ShowProjects(false);
        Require(!studio.ProjectsShown && page.Width >= narrow + StudioUi.S(200), "Hiding the project column did not widen the page.");
        Capture("compact-hidden");
        studio.ShowShortcuts(form =>
        {
            void Ready(Control c) { _ = c.Handle; foreach (Control child in c.Controls) Ready(child); c.PerformLayout(); }
            Ready(form);
            using var sheet = new Bitmap(form.Width, form.Height);
            form.DrawToBitmap(sheet, new(Point.Empty, form.Size));
            sheet.Save(Path.Combine(output, "shortcuts.png"));
            var labels = Children(form).OfType<Label>().ToArray();
            Require(labels.Count(l => l.Text.StartsWith("Ctrl+")) >= 8 && labels.Any(l => l.Text == "F1"), "Shortcut sheet is missing keys.");
            var table = Children(form).OfType<TableLayoutPanel>().Single();
            Require(labels.All(l => l.Right <= table.ClientSize.Width && l.Width >= l.PreferredWidth),
                "Shortcut sheet cut off a key or description.");
            Require(table.Height <= table.Parent!.ClientSize.Height, "Shortcut sheet needs scrolling at 1080p.");
        });
        studio.ShowProjects(true);
        Require(page.Width == narrow, "Showing the project column again changed the page width.");
        studio.OpenPage("Cutscenes");
        Require(!Children(studio.Current!).OfType<TrackBar>().Single().Enabled, "An empty film list allowed scrubbing.");
        foreach (var name in new[] { "Shot effects", "Timeline", "New film" })
            Require(Children(studio.Current!).OfType<Button>().Single(b => b.Text.Trim() == name).Enabled == (name == "New film"),
                "Unexpected tool state without a film: " + name);
        studio.InitializeForChecks(folder);
        studio.OpenPage("Stats");
        var levelView = Children(studio.Current!).OfType<StudioPicker>().Single();
        levelView.SelectedIndex = 1;
        Require(Children(studio.Current!).OfType<DataGridView>().Single().CurrentRow!.Cells[1].Value!.ToString() == "91",
            "Reopening Studio lost level edits.");
        using (var test = Program.LoadGameContent(path))
        {
            test.ApplyMod(dir, PcModTools.ReadPng);
            var baseMap = test.CampaignData.Map(0);
            var changed = test.Data.Map(0);
            var patch = PcModFiles.Read<PcModStory>(dir, "story.json").MapPatches!.Single();
            int brush = patch.Tiles[0], cols = baseMap.Width / 16;
            byte[] Tile(PcMap map, int n) => PcFieldRenderer.RenderMap(test, map, n % cols * 16, n / cols * 16, 16, 16);
            Require(Tile(changed, 0).SequenceEqual(Tile(baseMap, brush)) && !changed.Tiles.SequenceEqual(baseMap.Tiles),
                "Saved campaign paint did not reach gameplay.");
            Require(baseMap.Tiles.SequenceEqual(content.Data.Map(0).Tiles), "Original map was changed.");
            Require(!PcFieldTerrain.CanStep(changed, 24, 8, false, 0) && PcFieldTerrain.CanStep(changed, 40, 8, false, 0),
                "Walking overrides did not reach gameplay.");
            Require(changed.SpawnX == 40 && changed.SpawnY == 8 && test.Data.InitialSpawn.X == 40, "Start was not applied.");
            Require(PcFieldTerrain.CanStep(changed, 24, 8, true, 0) == PcFieldTerrain.CanStep(baseMap, 24, 8, true, 0),
                "Walking edits changed flight.");
            VerifyCampaignPlay(test, Require);
            var invalid = patch with { Tiles = new() { [0] = cols * (baseMap.Height / 16) } };
            bool refused = false;
            try { invalid.Apply(baseMap); } catch (InvalidDataException) { refused = true; }
            Require(refused, "Out-of-range brush accepted.");
        }
        using var gameData = Program.LoadGameContent(path);
        gameData.ApplyMod(library.DirectoryFor(starter), PcModTools.ReadPng);
        var game = PcSession.New(gameData, skipOpening: true);
        for (int i = 0; i < 32 && game.Move(0, 1); i++) { }
        game.Talk();
        Require(game.State.ModEvent?.Id == "entrance", "Starter entrance is unreachable.");
        void ReadConversation()
        {
            for (int i = 0; i < 10 && game.State.Dialogue != null; i++)
            {
                if (game.State.Dialogue.Choice == 7) game.ChooseDialogue(0);
                else game.AdvanceDialogue();
            }
        }
        ReadConversation();
        Require(game.State.ModLocation?.Id == "first-map", "Starter choice did not lead to map.");
        Require(PcSession.Restore(gameData, game.Save()).Save() == game.Save(), "Starter save changed.");
        for (int i = 0; i < 96 && game.Move(0, 1); i++) { }
        game.Talk(); ReadConversation();
        Require(game.State.ModLocation == null, "The starter exit did not return to the field.");
        Require(!File.Exists(Path.Combine(root, "active.json")), "Default mod changed.");
        File.WriteAllText(Path.Combine(output, "result.json"), JsonSerializer.Serialize(new { Passed = true, Checks = checks }));
    }

    private static void VerifyStart(PcContent content, string path, string output, Action<bool, string> check)
    {
        var root = Path.Combine(output, "start", "mods");
        var library = new PcModLibrary(root, content.CampaignData);
        library.Create(content, "The Signal", "story-example", ProjectTemplate.Example);
        PcModTools.CreateExample(content, Path.Combine(root, "example-mod"));
        library.Activate("story-example");
        var original = library.Validate(library.DirectoryFor("story-example")).Revision;
        using var form = new PcModStudio(content, false, true, projectRoot: root);
        form.WindowState = FormWindowState.Normal;
        form.ClientSize = StudioUi.S(new Size(1060,640));
        void Capture(string name)
        {
            void Prepare(Control c)
            {
                _ = c.Handle;
                foreach (Control child in c.Controls) Prepare(child);
                c.PerformLayout();
            }
            Prepare(form);
            using var bmp = new Bitmap(form.Width, form.Height);
            form.DrawToBitmap(bmp, new(Point.Empty, form.Size));
            bmp.Save(Path.Combine(output, name + ".png"));
        }
        form.InitializeForChecks(null);
        check(form.Current == null && library.List().Count() == 2, "Starting Studio opened or created a project.");
        Capture("new-project");
        form.Controls.OfType<PcStudioStart>().Single().VerifyCreate(check);
        check(form.Current is PcMapEditor && !form.Current.Dirty, "Create did not open the map editor.");
        var dir = library.DirectoryFor("my-story");
        var manifest = library.Validate(dir).Manifest;
        var story = PcModFiles.Read<PcModStory>(dir, "story.json");
        check(!manifest.SkipOpening && manifest.Characters == null && story.Maps.Length == 0 &&
            story.Field.Length == 0 && story.AfterNamek.Length == 0 && Directory.GetFiles(dir).Length == 5,
            "The original campaign inherited example files.");
        Capture("new-campaign");
        var editor = (PcMapEditor)form.Current!;
        editor.VerifyEmptyProject(check);
        editor.VerifyEntrances(output, check, Capture);
        form.Check();
        using (var test = Program.LoadGameContent(path))
        {
            test.ApplyMod(dir, PcModTools.ReadPng);
            var game = PcSession.New(test, skipOpening:true);
            check(game.State.ModEvent == null && game.State.Map == test.CampaignData.InitialSpawn.Map &&
                PcSession.Restore(test, game.Save()).Save() == game.Save(), "Blank campaign did not start or save.");
        }
        editor.VerifyHouses(output, path, check, Capture);
        editor.VerifyTunnels(output, path, check, Capture);
        editor.VerifyShops(output, path, check, Capture);
        library.AddFighters(content, dir);
        form.InitializeForChecks("my-story");
        form.OpenPage("Maps","Campaign 0");
        ((PcMapEditor)form.Current!).VerifyChapter(output,path,check,Capture);
        ((PcMapEditor)form.Current!).VerifyEncounters(output,path,check,Capture);
        form.OpenPage("Characters");
        form.OpenPage("Attacks");
        form.Check();
        var zip = Path.Combine(output, "new-campaign.zip");
        library.Export(dir, zip);
        var other = new PcModLibrary(Path.Combine(output, "start", "installed"), content.CampaignData);
        check(other.Validate(other.DirectoryFor(other.Install(zip))).Revision == library.Validate(dir).Revision,
            "Optional fighter files did not survive export and import.");
        form.InitializeForChecks(null);
        form.Controls.OfType<PcStudioStart>().Single().VerifyOpen(check);
        check(form.Current is PcMapEditor && form.Text.StartsWith("The Signal") && library.List().Count() == 3,
            "Open existing changed the project list.");
        check(library.DefaultFolder == "story-example" && original == library.Validate(library.DirectoryFor("story-example")).Revision,
            "Studio changed the default mod or original example.");
    }

    private static void VerifyCampaignPlay(PcContent test, Action<bool, string> check)
    {
        PcSession NewField()
        {
            var game = PcSession.New(test, skipOpening: true);
            for (int i = 0; i < 10 && game.State.Dialogue != null; i++) game.AdvanceDialogue();
            return game;
        }
        PcSession Room(int door)
        {
            var game = NewField();
            game.EnterRoom(door);
            return game;
        }
        void Face(PcSession game, int npc)
        {
            var n = game.VisibleNpcs.Single(p => p.Id == npc);
            game.State.X = n.X;
            game.State.Y = n.Y + 8;
            game.State.Facing = 1;
            game.Talk();
        }
        var original = Room(0);
        Face(original, 0);
        check(original.CurrentDialoguePage?.Text == "New greeting!" && original.QuestFlag(0), "Local text lost its quest action.");
        check(original.State.Dialogue?.SourceValue == 4, "Item override missing.");
        check(PcSession.Restore(test, original.Save()).CurrentDialoguePage?.Text == "New greeting!", "Local text did not survive reload.");
        var edited = Room(0);
        check(edited.VisibleNpcs.Any(n => n.Id == 1 && n.X == 160 && n.Image == "field/npc/0/4/20/0"), "NPC art or move missing.");
        Face(edited, 1);
        check(edited.CurrentDialoguePage?.Text == "Test message!" && edited.State.ModEvent != null, "Custom talk failed.");
        edited = PcSession.Restore(test, edited.Save());
        edited.AdvanceDialogue();
        check(edited.QuestFlag(144) && edited.VisibleNpcs.All(n => n.Id != 1), "Once-only NPC did not finish.");
        check(Room(1).VisibleNpcs.All(n => n.Id != 3) && Room(6).VisibleNpcs.Any(n => n.Id == 3), "Removal affected another room.");
        check(test.CampaignData.Rooms.Single(r => r.Door == 0).Npcs[1].X == 152, "Original room mutated.");
        var walk = Room(0);
        walk.State.X = 128; walk.State.Y = 168;
        check(walk.Move(0,-1) && walk.State.ModEvent?.Id == "npc-room-0-2", "Resident step trigger failed.");
        walk.AdvanceDialogue();
        walk.Move(0,-1);
        check(walk.State.ModEvent == null, "Step interaction repeated without leaving.");
        var contact = Room(6);
        var other = contact.VisibleNpcs.Single(n => n.Id == 3);
        contact.State.Ticks += 24;
        check(contact.VisibleNpcs.Single(n => n.Id == 3).X != other.X, "Patrol did not move.");
        contact.State.X = 128; contact.State.Y = 168;
        contact.Move(0,-1);
        check(contact.State.ModEvent?.Id == "npc-room-6-3", "Touch interaction missed its actor.");
        var automatic = NewField();
        automatic.State.X = 2160; automatic.State.Y = 2688;
        automatic.State.StoryFlags.Add("quest:3");
        automatic.State.Party[0].Level = 5;
        automatic.Move(0, 0);
        check(automatic.State.ModEvent?.Id == "automatic-test", "Automatic event missed.");
        automatic.AdvanceDialogue();
        automatic.Move(0, 0);
        check(automatic.State.ModEvent == null && automatic.State.Story == null, "Automatic event trapped the player.");
        var skip = NewField();
        skip.State.StoryFlags.Add("quest:143");
        Face(skip, 48);
        check(skip.State.ModEvent == null && skip.State.Battle == null && skip.QuestFlag(145), "Conditional skip failed.");
        var replace = NewField();
        replace.State.StoryFlags.Add("quest:142");
        Face(replace, 48);
        check(replace.CurrentDialoguePage?.Text == "Alternate scene!", "Replacement did not play.");
        replace.AdvanceDialogue();
        check(replace.State.Battle == null && replace.State.ModEvent == null, "Replacement leaked into original.");
        var field = NewField();
        Face(field, 48);
        check(field.CurrentDialoguePage?.Text == "Before battle!" && field.State.ModEvent?.Id == "raditz-test", "Script not intercepted.");
        field.AdvanceDialogue();
        check(field.State.Battle?.Encounter == 5 && field.State.ModEvent == null, "Before did not resume Raditz.");
    }
}

internal sealed partial class PcMapEditor
{
    internal void InspectProperties(string output)
    {
        EditNpc(inspect: form =>
        {
            void Prepare(Control control)
            {
                _ = control.Handle;
                foreach (Control child in control.Controls) Prepare(child);
                control.PerformLayout();
            }
            Prepare(form);
            using var image = new Bitmap(form.Width, form.Height);
            form.DrawToBitmap(image, new Rectangle(Point.Empty, form.Size));
            image.Save(Path.Combine(output, "properties.png"));
        });
    }

    internal void VerifyEntrances(string output, Action<bool, string> check, Action<string> capture)
    {
        var markers = content.CampaignData.FieldMarkers ?? throw new InvalidDataException("Missing entrance artwork.");
        var game = PcSession.New(content, skipOpening: true);
        game.State.TestAssisted = true;
        int count = 0;
        foreach (var map in campaign)
        foreach (var marker in markers.Maps[map.Id])
        {
            game.State.Map = map.Id;
            game.State.X = marker.X;
            game.State.Y = marker.Y + 72;
            var (left, cameraY) = PcFieldRenderer.Camera(game);
            var fieldPicture = PcFieldRenderer.Render(game, showNpcs:false);
            var studio = DrawCampaign(map, left, cameraY + 1, 256, 224);
            var terrainOnly = PcFieldRenderer.RenderMap(content, map, left, cameraY + 1, 256, 224);
            var image = markers.Images[marker.Image].Image;
            int x = marker.X - image.OriginX, y = marker.Y - image.OriginY + 1;
            var clipped = DrawCampaign(map, marker.X, marker.Y, 16, 16);
            int changed = 0;
            for (int j = 0; j < image.Height; j++)
            for (int i = 0; i < image.Width; i++)
            {
                int offset = ((y + j - cameraY - 1) * 256 + x + i - left) * 4;
                var pixel = studio.AsSpan(offset, 4);
                if (!pixel.SequenceEqual(fieldPicture.AsSpan(offset, 4)))
                    throw new InvalidDataException($"Campaign {map.Id} opening {marker.Id} differs at {i}, {j}.");
                if (!pixel.SequenceEqual(terrainOnly.AsSpan(offset, 4))) changed++;
                int dx = x + i - marker.X, dy = y + j - marker.Y;
                if ((uint)dx < 16 && (uint)dy < 16 && !pixel.SequenceEqual(clipped.AsSpan((dy * 16 + dx) * 4, 4)))
                    throw new InvalidDataException("Scrolling clipped a visible part of the opening.");
            }
            check(changed > 0, $"Invisible entrance {marker.Id} on map {map.Id}.");
            Navigate("Campaign " + map.Id);
            var warp = ExitAt(marker.Y / 16 * Columns + marker.X / 16);
            check(warp != null && Math.Abs(warp.From.X - marker.X) <= 8 && Math.Abs(warp.From.Y - marker.Y) <= 12,
                $"Missing link at {map.Id}/{marker.Id}.");
            count++;
        }
        check(count == 24, "Incomplete field marker coverage.");
        foreach (var map in campaign.Where(m => m.Warps.Length != 0))
        {
            Navigate("Campaign " + map.Id);
            foreach (var w in map.Warps)
                check(ExitAt(w.Y / 16 * Columns + w.X / 16) is {} end && tunnels.OriginalTrigger(end) == w, $"Missing exit at {map.Id} ({w.X}, {w.Y}).");
        }
        Navigate("Campaign 0");
        var tunnel = ExitAt(852 / 16 * Columns + 856 / 16)!;
        FollowExit(tunnel);
        check(Field?.Id == 2, "Tunnel did not open the cave map.");
        FollowExit(ExitAt(16 / 16 * Columns + 640 / 16)!);
        check(Field?.Id == 0 && !Dirty, "Following an exit edited the map or failed to return.");
        CenterOn(856, 852);
        using var sample = StudioUi.BitmapOf(DrawCampaign(Field!, 760, 752, 256, 224), 256, 224);
        sample.Save(Path.Combine(output, "tunnel-detail.png"));
        capture("tunnel");
        exits.Checked = true;
        capture("tunnel-links");
        exits.Checked = false;
        check(!Dirty, "The exit overlay edited the project.");
    }

    internal void VerifyThumbnails(string output, Action<bool, string> check)
    {
        var ids = EventSprites.Take(48).ToArray();
        var pictures = ids.Select(SpriteThumbnail).ToArray();
        check(pictures.All(p => p != null), "An event sprite has no picker thumbnail.");
        using var sheet = new Bitmap(8 * 96, (ids.Length + 7) / 8 * 96);
        using (var g = Graphics.FromImage(sheet))
        {
            g.Clear(StudioUi.Surface);
            g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
            for (int i = 0; i < pictures.Length; i++) g.DrawImage(pictures[i]!, i % 8 * 96, i / 8 * 96, 96, 96);
        }
        sheet.Save(Path.Combine(output, "sprite-thumbnails.png"));
        foreach (var p in pictures) p?.Dispose();
        using var picker = Options(EventSprites, null, "story/departure/pod");
        picker.UseThumbnails(SpriteThumbnail, 40);
        check(picker.HasThumbnail(1) && picker.HasThumbnail(0), "The event sprite list drew no thumbnails.");
    }

    internal void VerifyCompactMap(Action<bool,string> check)
    {
        var island = story.Maps.Single(m => m.Id == "first-map");
        bool Wall(int x, int y) => island.Blocked[y * island.Width + x];
        check(island.StartX == 152 && island.StartY == 136 && !Wall(9,8) && !Wall(9,9) && !Wall(9,7),
            "Starter landing, return pod or north path blocked.");
        check(Wall(8,11) && Wall(8,12) && Wall(9,10) && Wall(8,8) && Wall(9,3),
            "Starter sea or palm is walkable.");
        check(EventSprites.Length > 0 && EventSprites.All(id => HasInk(content.Pixels(id))),
            "Empty frame in the event picker.");
        using var picker = Options(EventSprites, "legacy-frame");
        check(Value(picker) == "legacy-frame", "Opening properties replaced an existing sprite.");
        check(undo.Top == redo.Top, "Redo wrapped to another toolbar row.");
        check(palette.Height >= StudioUi.S(80), "Campaign properties left less than two rows of tiles.");
        check(rail.Controls.Cast<Control>().All(b => b.Right <= rail.ClientSize.Width && b.Bottom <= rail.ClientSize.Height),
            "A short window clipped the map tools.");
        check(!collapsed && eventDivider.Bottom == eventPanel.Top && eventDivider.Width == eventPanel.Width, "The event panel lost its divider.");
        check(CurrentEvent is { } e && canvas.ClientRectangle.Contains(
            Origin.X + e.X * Unit / 16, Origin.Y + e.Y * Unit / 16), "Resize lost the selected island entrance.");
    }

    internal void VerifyEmptyProject(Action<bool, string> check)
    {
        check(eventPanel.Height == StudioUi.S(81) && EventId == null && Field != null && tiles.Count > 0,
            "New project should show campaign terrain with no open dialogue.");
        InvokeOnClick(placeEvent, EventArgs.Empty);
        check(mode.SelectedIndex == 5 && !Dirty, "Add event did not arm placement.");
        InvokeOnClick(afterNamek, EventArgs.Empty);
        check(eventPanel.Height == StudioUi.S(178) && EventId == PcModStoryBook.Ending && Sequence.Length == 0 && !Dirty,
            "After Namek did not open the empty script.");
        Navigate("#npc-map-0-48");
        check(SelectedNpc?.Npc == 48 && eventPanel.Height == StudioUi.S(178), "NPC selection did not restore the script panel.");
    }

    internal void VerifyResidents(Action<bool, string> check)
    {
        int count = 0;
        void Inspect(int map, int? door, PcNpcPlacement[] placements)
        {
            foreach (var placement in placements)
            {
                var npc = PcModNpc.From(map, door, placement);
                Navigate("#" + npc.Key);
                check(SelectedNpc?.Key == npc.Key && Door == door && Field?.Id == map, "Wrong placement " + npc.Key);
                count++;
            }
        }
        foreach (var m in campaign) Inspect(m.Id, null, m.Npcs);
        foreach (var r in content.CampaignData.Rooms) Inspect(r.Map, r.Door, r.Npcs);
        check(count == 188, "Incomplete campaign NPC catalog.");
        Navigate("#npc-room-0-0");
        int initial = steps.SelectedIndex;
        var text = preview.Text;
        TurnPage(1);
        check(steps.SelectedIndex == initial + 1 && preview.Text != text, "Campaign Next did not advance.");
        TurnPage(-1);
        check(steps.SelectedIndex == initial && preview.Text == text, "Campaign Previous did not return.");
        foreach (var id in new[] { 19, 21 })
        {
            var page = steps.Items.Cast<NativeRow>().First(r => r.Page?.Script == id).Page!;
            SetNpcLine(SelectedNpc!, page, "New greeting!");
        }
        SaveNpc(SelectedNpc! with { Item = 4 });
        Navigate("#npc-room-0-1");
        SaveNpc(SelectedNpc! with { X = 160, Image = "field/npc/0/4/20/0", Repeat = false,
            Trigger = "talk", SetQuest = 144, Steps = [new(["Test message!"])] });
        RestoreNpc(); check(SelectedNpc?.X == 152, "NPC restore failed.");
        Undo(false); check(SelectedNpc?.X == 160, "NPC undo failed.");
        Undo(true); check(SelectedNpc?.X == 152, "NPC redo failed.");
        Undo(false);
        Navigate("#npc-room-0-2");
        SaveNpc(SelectedNpc! with { X = 128, Y = 162, Trigger = "step", Steps = [new(["Step test!"])] });
        Navigate("#npc-room-1-3");
        SaveNpc(SelectedNpc! with { Removed = true });
        Navigate("#npc-room-6-3");
        check(SelectedNpc?.Removed == false, "Shared room edited.");
        SaveNpc(SelectedNpc! with { X = 128, Y = 160, PatrolX = 8, HalfWidth = 12, Trigger = "contact", Steps = [new(["Contact test!"])] });
        Navigate("#npc-map-0-48");
        SaveScript(new("automatic-test", 2, "replace", [new(["Ready!"])], 0));
        SaveScript(new("skip-test", 1, "skip", [], 0, SetQuest: 145) { IfQuest = 143 });
        SaveScript(new("replace-test", 1, "replace", [new(["Alternate scene!"])], 0) { IfQuest = 142 });
        SaveScript(new("raditz-test", 1, "before", [new(["Before battle!"])], 0));
        check(Hook?.Script == 1 && Sequence.Length == 1, "Failed to select campaign script.");
        RestoreScript(Hook!);
        check(story.Campaign.All(h => h.Id != "raditz-test"), "Failed to restore script.");
        Undo(false);
        Navigate("@raditz-test");
    }

    internal void VerifyEdits(Action<bool, string> check)
    {
        Navigate("@rook");
        check(Field == null, "Opening a custom event kept the campaign map.");
        Navigate("@the-pod");
        check(Field?.Id == 0 && CurrentEvent?.Id == "the-pod", "The pod did not open on its campaign map.");
        mode.SelectedIndex = 1;
        check(mode.SelectedIndex == 1, "Campaign paint tool was reset.");
        var pod = CurrentEvent!;
        check(canvas.ClientRectangle.Contains(Origin.X + pod.X * Unit / 16, Origin.Y + pod.Y * Unit / 16),
            $"The selected campaign event is offscreen. Origin {Origin}, created {canvas.Created}, client {canvas.ClientSize}.");
        foreach (var map in campaign)
        {
            maps.SelectedItem = "Campaign " + map.Id;
            check(Field == map && sourceId == map.Id && tiles.Count > 0 && sheet != null &&
                settings.Enabled && link.Enabled && walls.Enabled && rail.Controls.Cast<Control>().All(b => b.Enabled),
                $"Campaign {map.Id} has no tools or palette.");
            check(DrawCampaign(map, Math.Max(0, map.SpawnX - 128), Math.Max(0, map.SpawnY - 112), 256, 239).Length == 256 * 239 * 4, "Campaign map render failed.");
        }
        Navigate("@the-pod");
        void Paint(int cell, int tool, bool begin = true)
        {
            canvas.PanTo(Point.Empty);
            if (begin) { stroke = false; previous = -1; }
            mode.SelectedIndex = tool;
            PaintAt(new(MouseButtons.Left, 1, Origin.X + cell * Unit + 4, Origin.Y + 4, 0));
        }
        int sample = tiles[9];
        SetBrush(sample);
        Paint(0, 1);
        Paint(1, 1, false);
        check(Patch?.Tiles.Count == 2 && Patch.Tiles[0] == sample, "Campaign brush failed.");
        Undo(false); check(!Dirty && Patch == null, "Campaign stroke did not undo.");
        Undo(true); check(Patch?.Tiles[1] == sample && brush == sample, "Campaign stroke did not redo.");
        Undo(false);
        Navigate("@rook");
        var first = Sequence[0];
        var edited = Sequence.ToArray();
        edited[0] = first with { Pages = ["The beacon is online."] };
        SaveSteps(edited, 0);
        check(Dirty && Sequence[0].Pages[0] == "The beacon is online.", "Draft was lost.");
        Undo(false); check(!Dirty && Sequence[0] == first, "Undo failed.");
        Undo(true); check(Dirty && Sequence[0].Pages[0] == "The beacon is online.", "Redo failed.");
        Navigate("relay");
        int tile = Area.Tiles[0];
        SetBrush(tiles.First(t => t != tile));
        canvas.AutoScrollPosition = Point.Empty;
        PaintAt(new(MouseButtons.Left, 1, Origin.X + 4, Origin.Y + 4, 0));
        check(Area.Tiles[0] == brush, "Brush missed cell zero.");
        Undo(false); check(Area.Tiles[0] == tile, "Stroke undo missed cell zero.");
        Undo(true); check(Area.Tiles[0] == brush, "Stroke redo missed cell zero.");
        Navigate("@the-pod");
        SetBrush(sample);
        Paint(0, 1);
        Paint(1, 2);
        Paint(2, 3);
        Paint(2, 4);
        check(Patch?.Start == new PcModWorldOrigin(40, 8), "Campaign start was lost.");
        check(Patch?.Blocked[1] == true && Patch.Blocked[2] == false, "Walking tools failed.");
    }
}

internal sealed partial class PcLauncher
{
    internal static void Verify(string root, string output, Action<bool,string> check)
    {
        using var form = new PcLauncher(root);
        void Capture(string name)
        {
            void Prepare(Control c)
            {
                _ = c.Handle;
                foreach (Control child in c.Controls) Prepare(child);
                c.PerformLayout();
            }
            Prepare(form);
            using var bmp = new Bitmap(form.Width, form.Height);
            form.DrawToBitmap(bmp, new(Point.Empty, form.Size));
            bmp.Save(Path.Combine(output, name + ".png"));
        }
        Capture("launcher");
        check(!form.StartFullscreen && form.fullscreen.Parent!.Top >= form.home.Bottom, "Fullscreen option overlaps launcher.");
        form.fullscreen.Checked = true;
        PcDisplay.Verify(output, check);
        form.InvokeOnClick(form.browse, EventArgs.Empty);
        Capture("launcher-mods");
        check(form.StartFullscreen, "Mod selection lost fullscreen choice.");
        check(form.mods.Items.Count == 2, "Launcher failed to find installed mods.");
        form.mods.SelectedIndex = 1;
        form.InvokeOnClick(form.play, EventArgs.Empty);
        check(form.Arguments.SequenceEqual(["--mod", "starter"]), "Launcher selected the wrong mod.");
        form.InvokeOnClick(form.back, EventArgs.Empty);
        check(form.AcceptButton == null, "Back left the mod picker active.");
        form.InvokeOnClick(form.studio, EventArgs.Empty);
        check(form.Arguments.SequenceEqual(["--studio"]), "Studio launcher failed.");
        check(!File.Exists(Path.Combine(root, "active.json")), "Launcher changed the default.");
        string sample = Path.Combine(output, "launcher-test");
        foreach (string folder in new[] { "first", "second" })
        {
            string path = Path.Combine(sample, folder);
            Directory.CreateDirectory(path);
            PcModLibrary.Write(Path.Combine(path, "mod.json"), new PcModManifest { Name = "My mod", Id = "my-" + folder });
        }
        var config = Path.Combine(sample, "active.json");
        PcModLibrary.Write(config, new PcModFiles.Selection { Mod = "second" });
        var before = File.ReadAllText(config);
        using var active = new PcLauncher(sample, startFullscreen:true);
        check(active.StartFullscreen, "Launcher lost fullscreen preference.");
        active.ShowMods();
        active.StartMod();
        check(active.Arguments.SequenceEqual(["--mod", "second"]), "Default mod folder was not preselected.");
        active.ShowHome();
        active.InvokeOnClick(active.campaign, EventArgs.Empty);
        check(active.Arguments.SequenceEqual(["--no-mods"]) && File.ReadAllText(config) == before,
            "Play Campaign failed to bypass the configured default.");
        using var empty = new PcLauncher(Path.Combine(output, "no-mods"));
        empty.ShowMods();
        empty.StartMod();
        check(empty.Arguments.SequenceEqual(["--studio"]), "Empty mod list did not lead to Studio.");
    }
}

internal sealed partial class PcStudioStart
{
    internal void VerifyCreate(Action<bool, string> check)
    {
        check(Template == ProjectTemplate.Campaign && create.Enabled && id.Text == "my-story", "Wrong new project defaults.");
        name.Text = "Story Example";
        check(id.Text == "story-example-2", "The suggested ID was already taken.");
        id.Text = "CON";
        check(!create.Enabled, "Reserved name accepted.");
        id.Text = "STORY-EXAMPLE";
        check(!create.Enabled, "Duplicate ID accepted.");
        id.Text = "";
        name.Text = "My story";
        check(create.Enabled && id.Text == "my-story", "Automatic name did not resume.");
        InvokeOnClick(create, EventArgs.Empty);
    }

    internal void VerifyOpen(Action<bool, string> check)
    {
        check(id.Text == "my-story-2" && Selected?.Id == "my-story", "User project was not first.");
        search.Text = "no matches";
        check(!open.Enabled, "Open enabled with no matches.");
        search.Text = "SIGNAL";
        check(open.Enabled && existing.Items.Count == 1, "Project search failed.");
        InvokeOnClick(open, EventArgs.Empty);
    }
}
