using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using DbzLotss.RemakeRuntime;
using static DbzLotss.RemakePc.StudioUi;

namespace DbzLotss.RemakePc;

internal sealed partial class PcModStudio : Form
{
    private readonly PcContent content;
    private readonly PcModLibrary library;
    private readonly bool standalone, inGame;
    private readonly Panel editor = new() { Dock = DockStyle.Fill };
    private PcStudioStart? start;
    private readonly StudioPicker projects = Pick(200);
    private readonly TreeView tree = new()
    {
        Dock = DockStyle.Fill,
        BackColor = StudioUi.Panel,
        ForeColor = TextColor,
        BorderStyle = BorderStyle.None,
        Font = Body,
        ItemHeight = S(27),
        Indent = S(16),
        FullRowSelect = true,
        ShowLines = false,
        HideSelection = false,
        ShowNodeToolTips = true
    };
    private readonly Panel workspace = new() { Dock = DockStyle.Fill, Padding = new(1, 1, 1, 0), BackColor = Edge };
    private readonly Label status = Heading("");
    private string summary = "";
    private readonly Dictionary<string, Button> tabs = new();
    private readonly ImageList icons = new() { ImageSize = S(new Size(20, 20)), ColorDepth = ColorDepth.Depth32Bit };
    private readonly Button save, play, check, export, active, folderButton, testHere, manage;
    private readonly Button[] storyTools;
    private readonly TextBox find = Box(200);
    private readonly Label empty = Heading("");
    private TreeNode[] catalog = [];
    private readonly HashSet<string> expanded = [];
    private string? lastTarget, scrollTarget;
    private PcModLibrary.Entry? selected;
    private PcModPackage? package;
    private StudioPage? page;
    private string section = "";
    private bool syncing;
    internal bool Restart { get; private set; }
    internal StudioPage? Current => page;
    private string Root => library.DirectoryFor(selected?.Folder ?? throw new InvalidOperationException("Choose a project first."));

    internal PcModStudio(PcContent game, bool playing, bool standalone = false, string? initial = null, string? projectRoot = null)
    {
        content = game; inGame = playing; this.standalone = standalone;
        library = new(projectRoot ?? PcModTools.ModsDirectory, game.CampaignData);
        Icon = PcWindowIcon.App;
        Text = "LotSS Studio   /   DBZ LotSS Remake";
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.None; Font = Body; BackColor = Ink; ForeColor = TextColor;
        var screen = LogicalArea(Screen.PrimaryScreen!.WorkingArea);
        MinimumSize = new(Math.Min(1030, screen.Width), Math.Min(680, screen.Height));
        Size = new(Math.Min(1536, screen.Width - 32), Math.Min(936, screen.Height - 32));
        if (screen.Width <= 1400 || screen.Height <= 850) WindowState = FormWindowState.Maximized;
        var brand = Heading("      LotSS Studio");
        brand.Height = 48; brand.Dock = DockStyle.Top; brand.BackColor = Ink;
        brand.Font = new Font("Segoe UI", S(18f), FontStyle.Bold, GraphicsUnit.Pixel);
        brand.Image = Glyph("\uE7FC", Gold); brand.ImageAlign = ContentAlignment.MiddleLeft;
        brand.Disposed += (_, _) => brand.Image?.Dispose();
        save = Tool("Save", SavePage, Blue, "\uE74E");
        play = Tool("Playtest   F5", Play, Green, "\uE768");
        var tools = Bar(Tool("New project", NewProject, null, "\uE710"), Tool("Install ZIP", Install, null, "\uE896"),
            save, check = Tool("Check", ReviewProject, null, "\uE73E"), export = Tool("Export ZIP", Export, null, "\uEDE1"), play,
            testHere = Tool("Test here", () => MapTool(TestHere), Green), Tool("History",HistoryDialog));
        foreach(var b in tools.Controls.OfType<Button>()) b.Padding=new(3,1,3,1);
        save.AutoSize=false; save.Size=new(86,32);
        var tips=new ToolTip();
        tools.Disposed+=(_,_)=>tips.Dispose();
        tips.SetToolTip(play,"Saves your edits and starts the full game with separate test saves.");
        tips.SetToolTip(testHere,"Test a map, a full event or a single fight.");
        tips.SetToolTip(check,"Check unsaved edits and review story routes.");
        tools.BackColor = Ink;
        explorer = new Panel { Dock = DockStyle.Left, Width = PcStudioLayout.Clamp(layout.ProjectWidth, 218, 180, 480), BackColor = StudioUi.Panel, Padding = new(0, 0, 2, 0) };
        projects.DropDownWidth = 340; projects.SelectionChangeCommitted += (_, _) => SelectProject();
        // Leave room for the project menu beside the picker.
        projects.Width = 164;
        var projectBar = Bar(projects, manage = ProjectMenu());
        tips.SetToolTip(manage, "Rename, update or delete this project");
        var shortcuts = Bar(folderButton = Tool("Folder", () => Process.Start(new ProcessStartInfo(Root) { UseShellExecute = true }), null, "\uE8B7"),
            Tool("Refresh", () => { if (CanLeave()) RefreshList(selected?.Folder); }, null, "\uE72C"));
        shortcuts.Dock = DockStyle.Bottom;
        active = Tool(standalone ? "Set as default" : "Enable and restart", () => Apply(true), Blue);
        var vanilla = Tool(standalone ? "Use original campaign" : "Disable and restart", () => Apply(false));
        foreach (var b in new[] { active, vanilla }) { b.AutoSize = false; b.Size = new(198, 32); }
        var buttons = Bar(active, vanilla); buttons.Dock = DockStyle.Bottom;
        foreach (var (key, symbol, color) in new[]{("Maps","\uE707",Gold),("Events","\uE8BD",Cyan),("Characters","\uE77B",Color.LightGreen),
            ("Attacks","\uE945",Color.Coral),("Cutscenes","\uE714",Color.Plum),("Dialogue","\uE8F2",Cyan),("Stats","\uE9D2",Gold)})
            icons.Images.Add(key, Glyph(symbol, color));
        tree.ImageList = icons;
        tree.NodeMouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left && (tree.HitTest(e.Location).Location & TreeViewHitTestLocations.PlusMinus) == 0)
                OpenNode(e.Node);
        };
        tree.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; OpenNode(tree.SelectedNode); }
            if (e.KeyCode == Keys.Escape) { e.SuppressKeyPress = true; find.Clear(); }
        };
        find.PlaceholderText = "Search project   Ctrl+K";
        find.AccessibleName = "Search project";
        find.TextChanged += (_, _) => { if (!syncing) ShowTree(); };
        find.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Escape) { find.Clear(); e.SuppressKeyPress = true; }
            if (e.KeyCode is Keys.Enter or Keys.Down)
            {
                e.SuppressKeyPress = true;
                tree.Focus();
                tree.SelectedNode ??= tree.Nodes.Cast<TreeNode>().FirstOrDefault();
                if (e.KeyCode == Keys.Enter) OpenNode(tree.SelectedNode);
            }
        };
        explorer.Controls.AddRange([tree, Bar(find), Heading("Find in project    /    Ctrl+K"), projectBar, Heading("Active project"), brand, shortcuts, buttons]);
        var central = new Panel { Dock = DockStyle.Fill, Padding = new(4, 0, 0, 0) };
        var nav = Bar(Tool("All tools",AllTools,Blue,"\uE71D")); nav.BackColor = Ink; nav.Padding = new(0);
        foreach (var key in new[] { "Maps", "Characters", "Attacks", "Cutscenes", "Dialogue", "Stats" })
        {
            var b = Tool(key, () => OpenPage(key), Surface);
            b.Image = icons.Images[key]; b.TextImageRelation = TextImageRelation.ImageBeforeText;
            b.Text = " " + (key=="Dialogue" ? "Game text" : key);
            tabs.Add(key, b); nav.Controls.Add(b);
        }
        var storyMenu=MenuButton("Story",
            ("Chapters and events",()=>MapTool(m=>m.StoryOverview())),
            ("Continue after Namek",()=>MapTool(m=>m.Navigate("@"+PcModStoryBook.Ending))),
            ("Find an event",()=>MapTool(m=>m.FindEvent())),
            ("Change a campaign script",()=>MapTool(m=>m.ChangeScript())),
            ("Edit a story battle",()=>MapTool(m=>m.EditStoryAction(true))),
            ("Quests",()=>MapTool(m=>m.JournalEditor(false))),
            ("Add a hero",()=>MapTool(m=>m.MakeHero())),
            ("Item cards",()=>MapTool(m=>m.ItemCards())),
            ("Campaign settings",()=>MapTool(m=>m.CampaignSettings())));
        storyTools = [storyMenu,testHere];
        nav.Controls.Add(storyMenu);
        foreach (var button in nav.Controls.OfType<Button>()) button.Padding = new(2,1,2,1);
        empty.Dock = DockStyle.Fill;
        empty.TextAlign = ContentAlignment.MiddleCenter;
        empty.BackColor = Ink;
        workspace.Controls.Add(empty);
        // The tools and the page tabs share one row when it is wide enough.
        // Otherwise the tabs wrap below, aligned with the first tool.
        foreach (var group in new[] { tools, nav })
        {
            group.Dock = DockStyle.None;
            group.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            group.WrapContents = false;
        }
        tools.Margin = Padding.Empty;
        nav.Margin = new(5, 0, 0, 0);
        // Small windows can hide the project column, or drag its edge.
        Button Fold(string glyph, bool show, string name)
        {
            var b = Tool("", () => ShowProjects(show), Ink, glyph);
            b.AutoSize = false; b.Size = new(32, 32); b.Padding = Padding.Empty; b.Text = "";
            b.AccessibleName = name;
            tips.SetToolTip(b, name + "    /    Ctrl+B");
            return b;
        }
        hideProjects = Fold("\uE76B", false, "Hide project column");
        hideProjects.Dock = DockStyle.Right;
        brand.Padding = new(brand.Padding.Left, 8, 6, 8);
        brand.Controls.Add(hideProjects);
        showProjects = Fold("\uE700", true, "Show project column");
        showProjects.Margin = new(0, 3, 4, 3);
        showProjects.Visible = false;
        var top = Bar(showProjects, tools, nav);
        top.BackColor = Ink;
        top.Padding = new(0, 4, 0, 4);
        central.Controls.AddRange([workspace, top]);
        status.Dock = DockStyle.Bottom; status.Height = 28; status.BackColor = Ink; status.ForeColor = Cyan; status.Font = Body;
        divider = new Splitter { Dock = DockStyle.Left, Width = 5, BackColor = Ink, MinSize = 180, MinExtra = 560 };
        editor.Controls.AddRange([central, divider, explorer, status]);
        Controls.Add(editor);
        Fit(this);
        // The standalone start page is prepared while the loading screen is visible.
        // Opening an active mod still needs a visible editor for validation dialogs.
        Shown += (_, _) =>
        {
            if (start != null) start.FocusName();
            else Guard(this, () => RefreshList(initial ?? game.Mod?.Id));
        };
        library.EnableHistory=projectRoot==null;
        drafts.Tick+=(_,_)=>Draft();
        FormClosing += (_, e) => { if (!Restart && !CanLeave()) e.Cancel = true; };
        FormClosed += (_, _) => SaveLayout();
        if (layout.WindowBounds(MinimumSize) is { } bounds)
        {
            StartPosition = FormStartPosition.Manual;
            WindowState = FormWindowState.Normal;
            Bounds = bounds;
            if (layout.Maximized) WindowState = FormWindowState.Maximized;
        }
        if (layout.ProjectsHidden) ShowProjects(false);
    }
    private readonly PcStudioLayout layout = PcStudioLayout.Current;
    internal void SaveLayout()
    {
        var normal = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
        layout.Window = [normal.X, normal.Y, normal.Width, normal.Height];
        layout.Maximized = WindowState == FormWindowState.Maximized;
        layout.ProjectsHidden = !ProjectsShown;
        layout.ProjectWidth = PcStudioLayout.Logical(explorer.Width);
        RememberPage();
        // Forget the pages of projects that were deleted.
        var folders = library.List().Select(e => e.Folder).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var gone in layout.Pages.Keys.Where(k => !folders.Contains(k)).ToArray()) layout.Pages.Remove(gone);
        layout.Save();
    }
    private void RememberPage()
    {
        if (selected != null && section != "") layout.Pages[selected.Folder] = [section, lastTarget ?? ""];
    }
    // Reopen the page and project item this project showed last time.
    private bool RestorePage(PcModLibrary.Entry entry)
    {
        if (!layout.Pages.TryGetValue(entry.Folder, out var saved) || saved is not [var key, var name]) return false;
        if (!tabs.TryGetValue(key, out var tab) || !tab.Enabled || key is "Characters" or "Attacks" && package?.Manifest.Characters == null) return false;
        var node = Walk(tree.Nodes).FirstOrDefault(n => n.Name == name && n.Tag is ValueTuple<string, string> t && t.Item1 == key);
        try
        {
            OpenPage(key, node?.Tag is ValueTuple<string, string> target ? target.Item2 : "");
        }
        catch (Exception e) when (e is InvalidDataException or InvalidOperationException or KeyNotFoundException or ArgumentException)
        {
            return false;
        }
        if (page == null || section != key) return false;
        if (node != null) { lastTarget = node.Name; tree.SelectedNode = node; }
        return true;
    }

    internal void InitializeForChecks(string? folder) => RefreshList(folder);
    internal void PrepareStart() => RefreshList(null);
    private void SelectProject()
    {
        if (projects.SelectedItem is not PcModLibrary.Entry entry || entry == selected) return;
        if (!CanLeave()) { projects.SelectedItem = selected; return; }
        Guard(this, () => LoadProject(entry));
    }
    private void RefreshList(string? folder)
    {
        var entries = library.List().ToArray();
        var next = entries.FirstOrDefault(e => e.Folder == folder) ?? entries.FirstOrDefault(e => e.Id == folder);
        projects.Items.Clear(); projects.Items.AddRange(entries);
        if (next == null)
        {
            LoadProject(null);
            ShowStart(entries);
            return;
        }
        CloseStart();
        projects.SelectedItem = next;
        LoadProject(next);
    }
    private void LoadProject(PcModLibrary.Entry? entry)
    {
        RememberPage();
        tutorial?.Dispose();
        tutorial = null;
        selected = entry;
        page?.Dispose(); page = null; section = ""; tree.Nodes.Clear(); package = null;
        foreach (var b in tabs.Values) b.Enabled = false;
        foreach (var b in storyTools) b.Enabled = false;
        syncing = true;
        catalog = []; expanded.Clear(); lastTarget = scrollTarget = null;
        find.Clear(); syncing = false;
        play.Enabled = save.Enabled = check.Enabled = export.Enabled = active.Enabled = find.Enabled = false;
        folderButton.Enabled = projects.Enabled = manage.Enabled = entry != null;
        empty.Visible = true;
        Text = entry == null ? "LotSS Studio" : entry.Name + "    /    LotSS Studio";
        status.Text = "Create a project or install a mod ZIP.";
        empty.Text = "Choose New project or install a mod ZIP.";
        if (entry == null) return;
        status.Text = "Fix this project's files, then click Refresh.";
        empty.Text = "Could not load " + entry.Name + ".\n\nOpen Folder to correct the files, then click Refresh or choose another project.";
        package = library.Validate(Root);
        foreach (var b in storyTools) b.Enabled = package.Story != null;
        empty.Visible = false;
        check.Enabled = export.Enabled = active.Enabled = find.Enabled = true;
        RebuildTree();
        if (package.Story != null && (entry.Id == PcStudioTutorial.Id ||
            entry.Id == PcWorkshop.Id && package.Manifest.Characters != null && package.Manifest.Animations != null))
            AttachTutorial();
        if (tutorial != null || !RestorePage(entry)) OpenPage(package.Story == null ? "Dialogue" : "Maps");
        if (tutorial is { Workshop: null, Step: PcStudioTutorial.Lesson.Question }) page?.Navigate("@entrance");
        status.Text = library.EnableHistory && library.HasDraft(Root)
            ? "A recovery draft is available. Open History to review or restore it."
            : $"{entry.Name}     /     {summary}     /     Ctrl+S to save    |    F5 to test with separate saves";
    }

    private void OpenNode(TreeNode? node)
    {
        if (node?.Tag is not ValueTuple<string, string> target) return;
        Guard(this, () =>
        {
            OpenPage(target.Item1, target.Item2);
            if (section == target.Item1) lastTarget = node.Name;
        });
    }

    private static IEnumerable<TreeNode> Walk(TreeNodeCollection nodes)
    {
        foreach (TreeNode n in nodes)
        {
            yield return n;
            foreach (var child in Walk(n.Nodes)) yield return child;
        }
    }

    private bool filtered;
    private void RememberTree()
    {
        if (filtered || tree.Nodes.Count == 0) return;
        expanded.Clear();
        foreach (var n in Walk(tree.Nodes))
            if (n.IsExpanded) expanded.Add(n.Name);
        scrollTarget = tree.TopNode?.Name;
        lastTarget = tree.SelectedNode?.Name;
    }

    private void ShowTree()
    {
        RememberTree();
        tree.BeginUpdate();
        try
        {
            tree.Nodes.Clear();
            string query = find.Text.Trim();
            filtered = query.Length > 0;
            tree.AccessibleName = "Project explorer";
            if (filtered)
            {
                foreach (var group in catalog)
                foreach (var item in group.Nodes.Count == 0 ? new[] { group } : Walk(group.Nodes))
                {
                    if (item.Nodes.Count != 0 || item.Tag == null) continue;
                    string path = item.ToolTipText.Length == 0 ? item.Text : item.ToolTipText;
                    if (!(path + " " + item.Name + " " + group.Text).Contains(query, StringComparison.OrdinalIgnoreCase)) continue;
                    string title = group.Name == "Campaign NPCs"
                        ? item.Text.Split("   ")[0] + "   " + item.Parent!.Text
                        : item.Text;
                    var match = tree.Nodes.Add(item.Name, title, item.ImageKey, item.ImageKey);
                    match.ToolTipText = group.Text + "   /   " + path;
                    match.Tag = item.Tag;
                }
                if (tree.Nodes.Count == 0) tree.Nodes.Add("No matches");
                else tree.SelectedNode = tree.Nodes[0];
            }
            else
            {
                tree.Nodes.AddRange(catalog);
                foreach (var n in Walk(tree.Nodes))
                    if (expanded.Contains(n.Name)) n.Expand();
                var selectedNode = Walk(tree.Nodes).FirstOrDefault(n => n.Name == lastTarget);
                tree.SelectedNode = selectedNode;
                if (Walk(tree.Nodes).FirstOrDefault(n => n.Name == scrollTarget) is { } top) tree.TopNode = top;
            }
        }
        finally { tree.EndUpdate(); }
    }

    private void RebuildTree(PcModStory? draft = null)
    {
        var m = package!.Manifest;
        RememberTree();
        if (catalog.Length == 0) expanded.UnionWith(["Maps", "Events"]);
        syncing = true; tree.BeginUpdate();
        try
        {
            tree.Nodes.Clear();
            void Group(string key, string[] names)
            {
                var tab = key == "Events" ? "Maps" : key;
                string label = key == "Maps" ? "Custom maps" : key;
                // The After Namek entry is always listed; count only events the project made.
                int count = names.Count(n => n != PcModStoryBook.Ending);
                var parent = tree.Nodes.Add(key, label + "   " + count, key, key);
                parent.Tag = (tab, "");
                foreach (var name in names)
                {
                    var child = parent.Nodes.Add(key + "/" + name, name, key, key);
                    child.Tag = (tab, key == "Events" ? "@" + name : name); child.ToolTipText = name;
                }
            }
            if (m.Story != null)
            {
                var book = draft ?? PcModFiles.Read<PcModStory>(Root, m.Story);
                Group("Maps", book.Maps.Select(x => x.Id).ToArray());
                Group("Events", book.Field.Select(e => e.Id).Concat(book.Campaign.Select(h => h.Id))
                    .Append(PcModStoryBook.Ending).ToArray());
                var fields = tree.Nodes.Add("Campaign maps", "Campaign maps   " + content.CampaignData.Maps.Count, "Maps", "Maps");
                foreach (var field in content.CampaignData.Maps.OrderBy(f => f.Id))
                {
                    string label = "Campaign " + field.Id;
                    var item = fields.Nodes.Add(label, label, "Maps", "Maps");
                    item.Tag = ("Maps", label);
                    item.ToolTipText = $"{label}   /   Map {field.Id}   /   {field.Width / 16} x {field.Height / 16}";
                }
                var requests = tree.Nodes.Add("Campaign scripts", "Campaign scripts", "Events", "Events");
                foreach (var (number, title) in PcMapEditor.CampaignScripts)
                {
                    var item = requests.Nodes.Add("script-" + number, title, "Events", "Events");
                    item.Tag = ("Maps", "!" + number);
                }
                var npcs = tree.Nodes.Add("Campaign NPCs", "Campaign NPCs", "Characters", "Characters");
                void Populate(int map, int? door, PcNpcPlacement[] placements)
                {
                    if (placements.Length == 0) return;
                    string label = "Map " + map + (door == null ? "" : " / Door " + door);
                    var group = npcs.Nodes.Add(label, label, "Maps", "Maps");
                    foreach (var n in placements)
                    {
                        var original = PcModNpc.From(map, door, n);
                        var key = original.Key;
                        var change = book.Residents?.FirstOrDefault(e => e.Key == key);
                        var def = content.CampaignData.Npcs.First(d => d.Id == n.Id);
                        int? script = def.DirectScript ?? ((change ?? original).TriggerCondition == 254 ? null : n.TriggerScript);
                        var title = PcMapEditor.CampaignScripts.FirstOrDefault(s => s.Id == script).Name;
                        string name = "NPC " + n.Id + (change == null ? "" : change.Removed ? " (removed)" : " (edited)");
                        if (title != null) name += "   " + title[2..].Trim();
                        var child = group.Nodes.Add(key, name, "Characters", "Characters");
                        child.Tag = ("Maps", "#" + key);
                        child.ToolTipText = label + "   /   " + name;
                    }
                }
                foreach (var map in content.CampaignData.Maps) Populate(map.Id, null, map.Npcs);
                foreach (var room in content.CampaignData.Rooms) Populate(room.Map, room.Door, room.Npcs);
                if (m.Characters != null)
                {
                    Group("Characters", PcModFiles.Read<PcModCharacter[]>(Root, m.Characters).Select(c => c.Id).ToArray());
                    Group("Attacks", PcModFiles.Read<PcModAnimation[]>(Root, m.Animations!).Select(a => a.Id).ToArray());
                }
                else
                {
                    Group("Characters", []);
                    Group("Attacks", []);
                }
                Group("Cutscenes", book.Films.Select(f => f.Id).ToArray());
                summary = $"{book.Maps.Length} custom maps    |    {book.Field.Length + book.Campaign.Length} events    |    {book.Films.Length} cutscenes";
            }
            else summary = "Campaign overrides";
            foreach (var key in new[] { "Dialogue", "Stats" })
                tree.Nodes.Add(key, "Campaign " + key.ToLowerInvariant(), key, key).Tag = (key, "");
            foreach (var (key, b) in tabs) b.Enabled = tree.Nodes.ContainsKey(key);
            catalog = tree.Nodes.Cast<TreeNode>().ToArray();
            tree.Nodes.Clear();
            ShowTree();
            play.Enabled = true;
        }
        finally { tree.EndUpdate(); syncing = false; }
    }

    internal void OpenPage(string key, string id = "")
    {
        if (page != null && section == key) { if (id != "") page.Navigate(id); return; }
        if (!CanLeave()) return;
        // Project open, Save and Refresh already validate the whole package.
        // Reopening a tab must not decode every sheet and every film again.
        var plan = package ?? library.Validate(Root);
        if (key is "Characters" or "Attacks" && plan.Manifest.Characters == null)
        {
            if (MessageBox.Show(this, "Add two editable fighter templates and their moves to this project? They only appear in battles you assign them to.\n\nTo change existing campaign stats, use the Stats tab.",
                "Add custom fighters", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
            library.AddFighters(content, Root);
            package = plan = library.Validate(Root);
            RebuildTree();
        }
        StudioPage next = key switch
        {
            "Maps" => new PcMapEditor(Root, library, plan, content),
            "Attacks" => new PcAttackEditor(Root, library, plan, content),
            "Characters" => new PcCharacterEditor(Root, library, plan),
            "Dialogue" => new PcDialogueEditor(Root, library, plan, content.CampaignData),
            "Stats" => new PcStatsEditor(Root, library, plan, content.CampaignData),
            "Cutscenes" => new PcFilmPreview(Root, library, plan, content),
            _ => throw new InvalidOperationException("Unknown editor.")
        };
        page?.Dispose(); page = next; section = key; package = plan;
        foreach (var (name, tab) in tabs) tab.BackColor = name == key ? Blue : Surface;
        page.Mount(); Fit(page); workspace.Controls.Add(page);
        if (page is PcMapEditor editor) editor.MapsChanged += RebuildTree;
        page.Changed += () => { if(page.Dirty && !library.Drafting && !drafts.Enabled)drafts.Start(); save.Text = page.Dirty ? " Save *" : " Save"; status.Text = page.Dirty ? "Unsaved changes    /    Ctrl+S to save this editor" : selected!.Name + "    /    " + summary; };
        save.Enabled = true; save.Text = " Save";
        status.Text = selected!.Name + "    /    " + summary;
        if (id != "") page.Navigate(id);
        if (tutorial != null) { page.Changed += UpdateTutorial; UpdateTutorial(); }
    }
    private bool CanLeave()
    {
        if (page?.Dirty != true) return true;
        var answer = MessageBox.Show(this, "Save your changes to " + section + " before leaving?", Text, MessageBoxButtons.YesNoCancel,
            MessageBoxIcon.Question, MessageBoxDefaultButton.Button1);
        if (answer == DialogResult.Yes) Guard(this, SavePage);
        return answer == DialogResult.No || answer == DialogResult.Yes && !page.Dirty;
    }
    internal void SavePage()
    {
        if (page == null) return;
        if (page.Dirty) page.SaveChanges();
        package = library.Validate(Root);
        RebuildTree(); save.Text = " Save"; status.Text = selected!.Name + "    /    Saved and checked";
    }
    private void ReviewProject()
    {
        var project = page is PcMapEditor map ? map.WorkingStory :
            package?.Manifest.Story is {} file ? PcModFiles.Read<PcModStory>(Root,file) : null;
        PcMapEditor.Review(project,Check,dialog=>dialog.ShowDialog(this),issue=>MapTool(m=>m.ShowFinding(issue)));
    }

    internal void Check()
    {
        if (page?.Dirty == true)
        {
            page.SaveChanges(validateOnly: true);
            status.Text = "Project checked, including unsaved edits. Press Ctrl+S to save.";
            return;
        }
        package = library.Validate(Root);
        status.Text = selected!.Name + "    /    All project files passed validation.";
    }
    private void NewProject()
    {
        if (CanLeave()) ShowStart(library.List().ToArray());
    }

    private void ShowStart(PcModLibrary.Entry[] entries)
    {
        start?.Dispose();
        start = new PcStudioStart(entries, selected?.Folder,
            (name, id, preset, source) => Guard(this, () => CreateProject(name, id, preset, source)),
            folder => Guard(this, () => RefreshList(folder)), () => Guard(this, Install),
            selected == null ? null : CloseStart, entry => Guard(this, () => DeleteProject(entry)));
        editor.Visible = false;
        Fit(start);
        Controls.Add(start);
        start.BringToFront();
        Text = "New project    /    LotSS Studio";
        start.FocusName();
    }

    private void CloseStart()
    {
        if (start == null) return;
        start.Dispose();
        start = null;
        editor.Visible = true;
        Text = selected == null ? "LotSS Studio" : selected.Name + "    /    LotSS Studio";
    }

    private void CreateProject(string name, string id, ProjectTemplate template, string? source)
    {
        var folder = library.Create(content, name, id, template, source == null ? null : library.DirectoryFor(source));
        RefreshList(folder);
        if (template == ProjectTemplate.Island)
            status.Text = "Starter island ready. Press F5, start a new game and talk to the pod south of the house.";
        if (template == ProjectTemplate.Campaign)
            status.Text = "Double-click an NPC to edit it, add an event or choose After Namek to continue the story.";
    }
    private void Export()
    {
        if (page?.Dirty == true)
        {
            if (MessageBox.Show(this, "Save and check this project before exporting?", "Export ZIP",
                MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
            SavePage();
        }
        else Check();
        using var picker = new SaveFileDialog { Filter = "Mod ZIP|*.zip", FileName = selected!.Id + (selected.Version is { } version ? "-" + version : "") + ".zip", RestoreDirectory = true };
        if (picker.ShowDialog(this) != DialogResult.OK) return;
        if (!picker.FileName.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Choose a ZIP file.");
        library.Export(Root, picker.FileName, overwrite: true); status.Text = "Exported    /    " + picker.FileName;
    }
    internal static ProcessStartInfo Launch(params string[] args)
    {
        var start = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false, WorkingDirectory = AppContext.BaseDirectory };
        if (Path.GetFileNameWithoutExtension(start.FileName).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
            start.ArgumentList.Add(typeof(Program).Assembly.Location);
        foreach (var a in args) start.ArgumentList.Add(a);
        return start;
    }
    private void MapTool(Action<PcMapEditor> action)
    {
        if (selected==null || package?.Manifest.Story==null) return;
        if (page is not PcMapEditor) OpenPage("Maps");
        if (page is PcMapEditor map) action(map);
    }

    private readonly Dictionary<string,PcModTrial> recentTests=new(StringComparer.OrdinalIgnoreCase);
    private void TestHere(PcMapEditor map)
    {
        Check();
        var trial=map.ChooseTrial(recentTests.GetValueOrDefault(Root));
        if (trial==null) return;
        if (map.Dirty) SavePage();
        var argument=Convert.ToBase64String(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(trial));
        using var process=Process.Start(Launch("--playtest",selected!.Folder,argument))
            ?? throw new IOException("Unable to start playtest.");
        recentTests[Root]=trial;
        status.Text="Testing "+selected.Name+"    /    Separate test saves";
    }

    private void Play()
    {
        if (page?.Dirty == true) SavePage();
        else Check();
#if LOTSS_MCP
        // The MCP supervisor owns the child and its private input/output pipes.
        automationPlaytest = selected!.Folder;
#else
        var startInfo = Launch("--playtest", selected!.Folder);
        tutorial?.PrepareTest(startInfo, UpdateTutorial);
        using var process = Process.Start(startInfo) ?? throw new IOException("Unable to start playtest.");
#endif
        UpdateTutorial();
        status.Text = "Playtesting " + selected.Name + "    /    Test saves are separate. Restart the test to load further edits.";
    }
    private void Apply(bool enabled)
    {
        if (!CanLeave()) return;
        if (inGame && MessageBox.Show(this, "Restart the game now? Unsaved game progress will be lost.", Text,
            MessageBoxButtons.OKCancel, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.OK) return;
        library.Activate(enabled ? (selected ?? throw new InvalidOperationException("Select a mod first.")).Folder : null);
        if (standalone) { status.Text = "Default game    /    " + (enabled ? selected!.Name : "Original campaign"); return; }
        using var process = Process.Start(Launch()) ?? throw new IOException("Could not restart. Reopen Play DBZ.cmd.");
        Restart = true; Close();
    }
    private readonly Panel explorer;
    private readonly Splitter divider;
    private readonly Button hideProjects, showProjects;
    internal bool ProjectsShown { get; private set; } = true;
    internal void ShowProjects(bool show)
    {
        if (ProjectsShown == show) return;
        ProjectsShown = explorer.Visible = divider.Visible = show;
        explorer.Parent?.PerformLayout();
        showProjects.Visible = !show;
        if (show && showProjects.Focused) hideProjects.Focus();
        else if (!show && hideProjects.Focused) showProjects.Focus();
    }
    // True when the focused control takes typed text, so Ctrl+C and Ctrl+V stay its own.
    private bool Typing()
    {
        Control? focus = this;
        while (focus is ContainerControl { ActiveControl: { } inner }) focus = inner;
        return focus is TextBoxBase or UpDownBase || focus is ComboBox { DropDownStyle: not ComboBoxStyle.DropDownList };
    }
    protected override bool ProcessCmdKey(ref Message msg, Keys key)
    {
        if (start != null)
        {
            if (key == Keys.Escape && selected != null) { CloseStart(); return true; }
            if (key == (Keys.Control | Keys.N)) { start.FocusName(); return true; }
            return base.ProcessCmdKey(ref msg, key);
        }
        if (key == Keys.Escape && page is PcMapEditor editor && (editor.CancelHouseMove() || editor.CancelTunnel() || editor.CancelMerchant())) return true;
        if (key is (Keys.Control | Keys.Shift | Keys.Z) or (Keys.Control | Keys.Shift | Keys.Y))
        { Guard(this,()=>TravelHistory((key & Keys.KeyCode)==Keys.Y));return true; }
        if (key == Keys.F1) Guard(this, () => ShowShortcuts());
        else if (key == (Keys.Control | Keys.P)) Guard(this,AllTools);
        else if (key == (Keys.Control | Keys.S)) Guard(this, SavePage);
        else if (key == Keys.F5 && play.Enabled) Guard(this, Play);
        else if (key == (Keys.Control | Keys.N)) Guard(this, NewProject);
        else if (key == (Keys.Control | Keys.K) && find.Enabled) { ShowProjects(true); find.Focus(); find.SelectAll(); }
        else if (key == (Keys.Control | Keys.B)) ShowProjects(!ProjectsShown);
        else if (page != null && key is (Keys.Control | Keys.C) or (Keys.Control | Keys.V) && !Typing())
        {
            bool handled = false;
            Guard(this, () => handled = key == (Keys.Control | Keys.C) ? page.Copy() : page.Paste());
            if (handled) return true;
            return base.ProcessCmdKey(ref msg, key);
        }
        else if (page is { Searching: false } current && !find.Focused && key is (Keys.Control | Keys.Z) or (Keys.Control | Keys.Y))
            Guard(this, () => current.Undo(key == (Keys.Control | Keys.Y)));
        else return base.ProcessCmdKey(ref msg, key);
        return true;
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing) { drafts.Dispose(); icons.Dispose(); }
        base.Dispose(disposing);
    }
}

internal sealed partial class PcGameHost
{
    private bool restartForMods, openModsRequested;
    private void OpenMods()
    {
        controllerInput.Suspend();
        debt = 0;
        restartForMods = PcStudioLoading.Open(Path.Combine(Program.GameDirectory, "content", "game.pcdata"), content, !title);
    }
}
