using System.Drawing;
using System.Windows.Forms;
using DbzLotss.RemakeRuntime;
using static DbzLotss.RemakePc.StudioUi;

namespace DbzLotss.RemakePc;

internal sealed partial class PcMapEditor
{
    private readonly ListBox steps = Choices();
    private readonly Label script = Heading("Events"), previewTitle = Heading("Dialogue preview");
    private readonly Label preview = new()
    {
        Dock = DockStyle.Fill,
        ForeColor = Color.FromArgb(21, 32, 63),
        BackColor = Color.FromArgb(255, 239, 204),
        Padding = new(10, 6, 6, 4),
        Font = new Font("Consolas", S(15f), FontStyle.Bold, GraphicsUnit.Pixel),
        UseMnemonic = false
    };
    private Button deleteAction = null!, editAction = null!, addAction = null!, upAction = null!, downAction = null!, removeAction = null!;
    private readonly Panel eventPanel = new() { Dock = DockStyle.Bottom, Padding = new(0, 4, 0, 3) };
    private readonly Panel dialoguePanel = new() { Dock = DockStyle.Right, Width = 283, Padding = new(4, 0, 0, 0) };
    private Button placeEvent = null!, afterNamek = null!;
    private Button previousPage = null!, nextPage = null!, properties = null!;
    private string? EventId;
    private PcModFieldEvent? CurrentEvent => story.Field.FirstOrDefault(e => e.Id == EventId);
    private PcModCampaignEdit? Hook => story.Campaign.FirstOrDefault(e => e.Id == EventId);
    private PcModStoryStep[] Sequence => EventId == PcModStoryBook.Ending ? story.AfterNamek : CurrentEvent?.Steps ?? Hook?.Steps ?? (SelectedNpc is { Custom: true } npc ? npc.Steps : []);
    private string NextId() => Enumerable.Range(1, PcModStoryBook.FieldLimit+1024).Select(i => "event-" + i).First(id => story.Field.All(x => x.Id != id) && story.Campaign.All(x => x.Id != id));
    private int pageIndex;

    private Button toggleSteps=null!;
    private bool collapsed;
    private readonly Splitter eventDivider = new() { Dock = DockStyle.Bottom, Height = 4, BackColor = Ink, MinSize = 120, MinExtra = 140 };
    private int? eventHeight;
    private bool showingEncounters;
    private bool FullEventPanel => EventId != null && CurrentEvent?.Shop == null && CurrentEvent?.Training == null;
    private void SizeEventPanel()
    {
        bool full = !collapsed && FullEventPanel;
        eventDivider.Visible = full && !showingEncounters;
        eventPanel.Height = S(eventPanel, full && eventHeight is { } dragged ? dragged : collapsed ? 42 : full ? 178 : 81);
    }

    private Panel ScriptBar()
    {
        var frame = new Panel { Dock = DockStyle.Fill, Padding = new(3), BackColor = Color.FromArgb(235, 117, 43) };
        frame.Controls.Add(preview);
        var pages = Bar(previousPage = Tool("Previous", () => TurnPage(-1)), nextPage = Tool("Next", () => TurnPage(1)));
        pages.Dock = DockStyle.Bottom;
        dialoguePanel.Controls.AddRange([frame, previewTitle, pages]);
        var buttons = Bar(placeEvent = Tool("Add event", () => mode.SelectedIndex = 5, Blue),
            afterNamek = Tool("After Namek", () => Navigate("@" + PcModStoryBook.Ending)),
            properties = Tool("Edit event", () => EditEvent(false)),
            editAction = Tool("Edit step", () => EditStep(false), Blue),
            editStock = Tool("Edit stock",()=>{if(CurrentEvent?.Training!=null)EditTraining();else OpenShops();},Blue), addAction = Tool("+ Step", () => EditStep(true)), upAction = Tool("Up", () => ChangeStep(-1)),
            downAction = Tool("Down", () => ChangeStep(1)), removeAction = Tool("Remove step", () => ChangeStep(0)), deleteAction = Tool("Delete event", DeleteEvent), restoreNpc, linkedScript);
        StyleList(steps);
        WireReorder();
        steps.SelectedIndexChanged += (_, _) => ShowPage(0);
        steps.DoubleClick += (_, _) => Guard(() => EditStep(false));
        foreach (var b in buttons.Controls.OfType<Button>()) b.Padding=new(1,1,1,1);
        var head=new Panel { Dock=DockStyle.Top, Height=34 };
        toggleSteps=Tool("Hide panel",()=>{
            collapsed=!collapsed;
            layout.StepsHidden=collapsed;
            toggleSteps.Text=collapsed ? "Show panel" : "Hide panel";
            buttons.Visible=!collapsed;
            dialoguePanel.Visible=!collapsed && EventId!=null && CurrentEvent?.Shop==null && CurrentEvent?.Training==null;
            SizeEventPanel();
        });
        toggleSteps.Dock=DockStyle.Right;
        script.Dock=DockStyle.Fill;
        head.Controls.AddRange([script,toggleSteps]);
        eventPanel.Controls.AddRange([steps, buttons, head, dialoguePanel]);
        return eventPanel;
    }

    internal override void Navigate(string id)
    {
        if (collapsed && id.Length>0 && id[0] is '@' or '#' or '!') InvokeOnClick(toggleSteps,EventArgs.Empty);
        if (id.StartsWith('!') && int.TryParse(id[1..], out int request))
        {
            if (story.Campaign.FirstOrDefault(h => h.Script == request) is { } change) Navigate("@" + change.Id);
            else EditScript(null, request, global: true);
            return;
        }
        if (id.StartsWith('#')) { NavigateNpc(id); return; }
        if (id.StartsWith('@'))
        {
            string key = id[1..];
            var ev = story.Field.FirstOrDefault(e => e.Id == key);
            if (ev != null)
            {
                maps.SelectedItem = ev.Location ?? "Campaign " + ev.Map;
                SetRoom(ev.Door);
                CenterOn(ev.X, ev.Y);
            }
            if (ev == null && key != PcModStoryBook.Ending && story.Campaign.All(x => x.Id != key)) return;
            EventId = key;
            mode.SelectedIndex = 0;
            ShowSteps(); canvas.Invalidate();
        }
        else if (maps.Text == id) SelectMap(maps.SelectedIndex);
        else maps.SelectedItem = id;
    }

    private string? BattleName(PcModStoryStep step)
    {
        if(step.Boss?.Opening is {} lineup) return string.Join(" + ",lineup.Members.Select(EnemyName));
        if(step.Opponent is {} id)
            return (cast.FirstOrDefault(c=>c.Id==id)?.Name ?? id)+(step.Level is {} level ? $" L{level}" : "");
        return step.Encounter is int group ? "Group "+group : null;
    }

    private TextBox FlagName(int width,string? value)
    {
        var box=Box(width,value??"");
        var steps=story.Field.SelectMany(e=>e.Steps).Concat(story.AfterNamek)
            .Concat(story.Campaign.SelectMany(e=>e.Steps)).Concat((story.Residents??[]).SelectMany(r=>r.Steps));
        var names=steps.SelectMany(step=>new[]{step.SetFlag,step.ClearFlag,step.IfFlag})
            .Concat(story.Field.SelectMany(e=>new[]{e.IfFlag,e.UnlessFlag})).Concat(Saga.Worlds.Select(w=>w.Flag))
            .OfType<string>().Distinct().Order().ToArray();
        box.PlaceholderText="Optional story flag";
        if(names.Length>0)
        {
            box.AutoCompleteCustomSource.AddRange(names);
            box.AutoCompleteSource=AutoCompleteSource.CustomSource;
            box.AutoCompleteMode=AutoCompleteMode.Suggest;
        }
        return box;
    }

    private void PickEvent()
    {
        var ids = story.Field.Select(e => e.Id).Concat(story.Campaign.Select(h => h.Id)).Append(PcModStoryBook.Ending).ToArray();
        var pick = Pick(250, ids);
        if (EventId != null) pick.SelectedItem = EventId;
        using var prompt = Prompt("Open event", ("Story event", pick));
        if (prompt.ShowDialog(this) == DialogResult.OK) Navigate("@" + pick.Text);
    }

    private void ShowSteps(int selected = 0)
    {
        palette.Invalidate();
        RefreshResidents();
        bool original = SelectedNpc is { Custom: false };
        bool skip = Hook?.Mode == "skip";
        addAction.Text = original ? "Custom steps" : "+ Step";
        bool merchant = CurrentEvent?.Shop != null || CurrentEvent?.Training!=null;
        editStock.Text=CurrentEvent?.Training!=null ? "Edit course" : "Edit stock";
        editStock.Visible = merchant || NativeShop;
        SizeEventPanel();
        editAction.Visible = EventId != null && !merchant && !skip;
        properties.Text = SelectedNpc != null ? "Edit NPC" : Hook != null ? "Edit script" : "Edit event";
        steps.Visible = EventId != null && !merchant;
        dialoguePanel.Visible = EventId != null && !merchant && !collapsed;
        placeEvent.Visible = afterNamek.Visible = EventId == null;
        properties.Visible = EventId != null && EventId != PcModStoryBook.Ending;
        addAction.Visible = !merchant && !skip && EventId != null;
        upAction.Visible = downAction.Visible = removeAction.Visible = !merchant && !original && !skip && EventId != null;
        deleteAction.Text = SelectedNpc is { } resident ? resident.Removed ? "Show NPC" : "Remove NPC"
            : Hook != null ? "Restore script" : "Delete event";
        deleteAction.Visible = SelectedNpc != null || Hook != null || CurrentEvent != null;
        editAction.Text = original ? "Edit line" : "Edit step";
        var ev = CurrentEvent;
        script.Text = ev != null ? $"Event    /    {ev.Id}     |     {ev.Location ?? "Campaign map " + ev.Map}    ({ev.X}, {ev.Y})     |     {ev.Trigger}" :
            EventId == null ? "Select a marker to edit its steps, or add a new event." : EventId == PcModStoryBook.Ending ? "After Namek    /    Continue from END" : "Campaign    /    " + EventId;
        steps.Items.Clear();
        if (ev?.Training is {} course)
        {
            script.Text=$"Training   /   {ev.Id}    ({ev.X}, {ev.Y})    /    {course.Sessions} sessions";
            return;
        }
        if (ev?.Shop is {} rows)
        {
            script.Text=$"Shop   /   {ev.Id}    ({ev.X}, {ev.Y})    /    {rows.Length} cards";
            return;
        }
        if (SelectedNpc is { } npc)
        {
            script.Text = NpcHeading(npc);
            if (!npc.Custom) { ShowOriginal(npc, selected); return; }
        }
        if (Hook is { } h) script.Text = $"{ScriptName(h.Script)}    /    {h.Mode}    /    {h.Id}";
        foreach (var step in Sequence)
        {
            string action = BattleName(step) is {} lineup ? "Battle   " + lineup :
                step.Yes != null ? "Choice" : step.Travel != null ? "Travel   " + step.Travel : step.Film != null ? "Film   " + step.Film : step.Join != null ? "Recruit" : step.Leave!=null ? "Leave" : step.Transform!=null ? "Transform" : step.Reward!=null ? "Reward" : "Dialogue";
            steps.Items.Add($"{steps.Items.Count + 1:00}      {action}      |      {step.Pages[0].Replace('\n', ' ')}");
        }
        if (steps.Items.Count > 0) steps.SelectedIndex = Math.Clamp(selected, 0, steps.Items.Count - 1);
        else ShowPage(0);
    }
    private void TurnPage(int delta)
    {
        if (SelectedNpc is { Custom: false })
        {
            int target = steps.SelectedIndex + delta;
            if ((uint)target < steps.Items.Count) steps.SelectedIndex = target;
        }
        else ShowPage(pageIndex + delta);
    }
    private void ShowPage(int i)
    {
        int n = steps.SelectedIndex;
        previousPage.Enabled = nextPage.Enabled = false;
        upAction.Enabled = n > 0;
        downAction.Enabled = n >= 0 && n + 1 < steps.Items.Count;
        removeAction.Enabled = n >= 0 && (steps.Items.Count > 1 || EventId == PcModStoryBook.Ending);
        editAction.Enabled = n >= 0 || Hook?.Mode == "skip" || SelectedNpc is { Custom: false };
        if (SelectedNpc is { Custom: false } npc)
        {
            previousPage.Enabled = n > 0;
            nextPage.Enabled = n >= 0 && n + 1 < steps.Items.Count;
            PreviewOriginal(npc, n);
            return;
        }
        if (n < 0 || n >= Sequence.Length)
        {
            previewTitle.Text = "Dialogue preview";
            preview.Text = Hook?.Mode == "skip" ? "The original event will be skipped." : EventId == null ? "Choose an event to see its dialogue." : "Add a step to begin.";
            return;
        }
        var pages = Sequence[n].Pages;
        pageIndex = Math.Clamp(i, 0, pages.Length - 1);
        previousPage.Enabled = pageIndex > 0;
        nextPage.Enabled = pageIndex + 1 < pages.Length;
        previewTitle.Text = $"Dialogue preview     /     {pageIndex + 1} of {pages.Length}";
        preview.Text = PcModFiles.FitPage(pages[pageIndex]).Replace("\r", "").Replace("\n", Environment.NewLine);
    }
    private void ReplaceEvent(PcModFieldEvent ev)
    {
        Commit(story with { Field = story.Field.Select(s => s.Id == ev.Id ? ev : s).ToArray() });
        EventId = ev.Id; ShowSteps();
    }
    private void SaveSteps(PcModStoryStep[] updated, int select)
    {
        if (SelectedNpc is { } npc) SaveNpc(npc with { Steps = updated });
        else if (EventId == PcModStoryBook.Ending) Commit(story with { AfterNamek = updated });
        else if (Hook != null) Commit(story with { Campaign = story.Campaign.Select(h => h.Id == EventId ? h with { Steps = updated } : h).ToArray() });
        else ReplaceEvent(CurrentEvent! with { Steps = updated });
        ShowSteps(select);
    }
    private void ChangeStep(int delta)
    {
        if (SelectedNpc is { Custom: false }) { Status.Text = "Choose a custom trigger in Edit NPC to reorder or remove steps."; return; }
        int i = steps.SelectedIndex, j = i + delta;
        var list = Sequence.ToList();
        if (i < 0 || j < 0 || j >= list.Count) return;
        if (delta == 0)
        {
            if (list.Count == 1 && EventId != PcModStoryBook.Ending) throw new InvalidOperationException("Keep at least one step.");
            list.RemoveAt(i);
        }
        else (list[i], list[j]) = (list[j], list[i]);
        SaveSteps(list.ToArray(), j);
    }
    private void DeleteEvent()
    {
        if (SelectedNpc is { } npc)
        {
            if (npc.Removed || MessageBox.Show(this, "Hide this NPC and disable its interactions in your mod?", "Remove NPC", MessageBoxButtons.OKCancel) == DialogResult.OK)
                SaveNpc(npc with { Removed = !npc.Removed });
            return;
        }
        if (Hook is { } hook)
        {
            if (MessageBox.Show(this, "Remove this change and restore the campaign script?", "Restore script", MessageBoxButtons.OKCancel) == DialogResult.OK)
                RestoreScript(hook);
            return;
        }
        if (CurrentEvent == null) return;
        if (story.Field.Any(s => s.Requires == EventId)) throw new InvalidDataException("Another event needs " + EventId + ". Change its prerequisite first.");
        if (MessageBox.Show(this, "Delete " + EventId + " and all its steps?", "Remove event", MessageBoxButtons.OKCancel) != DialogResult.OK) return;
        Commit(story with { Field = story.Field.Where(e => e.Id != EventId).ToArray() }); EventId = null; ShowSteps();
    }
    private string[]? eventSprites;
    private string[] EventSprites => eventSprites ??= content.Data.Images
        .Where(i => i.Width <= 64 && i.Height <= 64 && i.Id.StartsWith("field/npc/", StringComparison.Ordinal))
        .Select(i => i.Id).Where(id => HasInk(content.Pixels(id))).ToArray();

    // Empty frames occur in the NPC animation bank. Options still retains
    // an existing project's selected frame even when it is invisible.
    private static bool HasInk(byte[] rgba)
    {
        for (int i = 3; i < rgba.Length; i += 4)
            if (rgba[i] != 0) return true;
        return false;
    }

    // A 32 x 32 picture of the sprite's standing frame for picker lists.
    private Bitmap? SpriteThumbnail(string id)
    {
        try
        {
            var raw = new byte[48 * 48 * 4];
            PcModMap.Sprite(content, raw, 48, 48, id, 24, 40, sprites: sprites);
            // Crop to the visible pixels, padded to a square, so small sprites fill the row.
            int left = 48, top = 48, right = -1, bottom = -1;
            for (int y = 0; y < 48; y++)
                for (int x = 0; x < 48; x++)
                    if (raw[(y * 48 + x) * 4 + 3] != 0)
                    { left = Math.Min(left, x); right = Math.Max(right, x); top = Math.Min(top, y); bottom = Math.Max(bottom, y); }
            if (right < 0) return null;
            int side = Math.Max(right - left, bottom - top) + 3;
            var crop = new byte[side * side * 4];
            int dx = (side - (right - left + 1)) / 2, dy = (side - (bottom - top + 1)) / 2;
            for (int y = top; y <= bottom; y++)
                Array.Copy(raw, (y * 48 + left) * 4, crop, ((y - top + dy) * side + dx) * 4, (right - left + 1) * 4);
            return BitmapOf(crop, side, side);
        }
        catch (Exception e) when (e is InvalidDataException or KeyNotFoundException or ArgumentException) { return null; }
    }
    private static StudioPicker Options(IEnumerable<string> names, string? selected, string none = "None")
    {
        var box = Pick(245, new[] { none }.Concat(names).Distinct().ToArray());
        box.DropDownWidth = 420;
        if (selected != null) { if (!box.Items.Contains(selected)) box.Items.Add(selected); box.SelectedItem = selected; }
        return box;
    }
    private static string? Value(StudioPicker b) => b.SelectedIndex <= 0 ? null : b.Text;
    private static string? Optional(TextBox box) => box.Text.Trim() is { Length: > 0 } s ? s : null;

    private void EditEvent(bool create, int x = 0, int y = 0)
    {
        if (!create && SelectedNpc != null) { EditNpc(); return; }
        if (!create && Hook != null) { EditScript(Hook); return; }
        var ev = create ? new PcModFieldEvent(NextId(), Field?.Id ?? content.Data.InitialSpawn.Map, x, y, "story/departure/pod", [new(["Hello!"])]) { Location = Field == null ? Area.Id : null, Door = Door } : CurrentEvent;
        if (ev == null) throw new InvalidOperationException("Choose a field event to edit its location or trigger.");
        bool rescue = create && Guide is { Guiding: true, Step: PcStudioTutorial.Lesson.Keeper }
            && ev.Location == "first-map";
        if (rescue) ev = ev with { Image = "field/npc/0/3/12/0" };
        var name = Box(220, ev.Id); name.ReadOnly = !create;
        var art = Options(EventSprites
            .Concat(ev.Location != null ? sprites.FighterSprites : []), ev.Image, "story/departure/pod");
        var sprite = new StudioCanvas { Height = 71 };
        sprite.Paint += (_, args) =>
        {
            var raw = new byte[80 * 70 * 4];
            PcModMap.Sprite(content, raw, 80, 70, art.Text, 40, 36, sprites: sprites);
            using var png = BitmapOf(raw, 80, 70);
            Pixels(args.Graphics);
            args.Graphics.DrawImage(png, new Rectangle(0, -S(35), S(160), S(140)));
        };
        art.SelectedIndexChanged += (_, _) => sprite.Invalidate();
        art.UseThumbnails(SpriteThumbnail, 40);
        var trigger = Pick(220, "talk", "step"); trigger.SelectedItem = ev.Trigger;
        var repeat = Toggle("Repeat event", ev.Repeat);
        var turn = Toggle("Face player during Talk", ev.FacePlayer);
        void FaceOption() => turn.Enabled = ev.Location != null && trigger.Text == "talk" && ev.Shop == null && ev.Training == null;
        trigger.SelectedIndexChanged += (_, _) => FaceOption();
        FaceOption();
        trigger.Enabled = repeat.Enabled = ev.Shop == null && ev.Training==null;
        var needs = Options(story.Field.TakeWhile(e => e.Id != ev.Id).Where(e => e.Shop==null && e.Training==null).Select(e => e.Id), ev.Requires);
        var px = Number(0, 65535, ev.X); var py = Number(0, 65535, ev.Y);
        var chapter = Box(220, ev.Chapter ?? ""); var flag = FlagName(220, ev.IfFlag); var unless = FlagName(220, ev.UnlessFlag);
        var path=ev.Route;
        var routeButton=Tool("Movement",()=>path=Movement(name.FindForm()!,path));
        routeButton.Enabled=ev.Location!=null;
        using var prompt = Prompt(create ? "Place event" : "Event properties", ("Event ID", name), ("Sprite", art), ("Preview", sprite), ("Trigger", trigger), ("X (pixels)", px), ("Y (pixels)", py),
            ("After event", needs), ("Chapter", chapter), ("Needs flag", flag), ("Hide if flag", unless), ("Completion", repeat),("Field pose", turn),("Project map",routeButton));
        BeforeApply(prompt, name, () =>
        {
            if (rescue && (name.Text != "keeper" || trigger.Text != "talk" || repeat.Checked))
                throw new InvalidDataException("Use keeper, talk and no repeat for this lesson. Hide the guide to create other events.");
            if (create && (!PcModFiles.ValidId(name.Text) || story.Field.Any(s => s.Id == name.Text) || story.Campaign.Any(h => h.Id == name.Text) || story.Residents?.Any(r=>r.Key==name.Text)==true || name.Text == PcModStoryBook.Ending))
                throw new InvalidDataException("Choose a unique event ID.");
        });
        using var tip = !rescue ? null : new StudioPointer(prompt, () =>
        {
            if (name.Text != "keeper") return new(name, "Type keeper");
            if (trigger.Text != "talk") return new(trigger, "Choose talk");
            if (repeat.Checked) return new(repeat, "Turn off Repeat");
            return new((Button)prompt.AcceptButton!, "Confirm to write the rescue");
        });
        if (rescue) prompt.Shown += (_,_) => { name.Focus(); name.SelectAll(); };
        if ((inspectChapter == null ? ShowTool(prompt) : ShowChapter(prompt)) != DialogResult.OK) return;
        ev = ev with
        {
            Id = name.Text,
            Route=path,
            Image = art.Text,
            Trigger = trigger.Text,
            Repeat = repeat.Checked,
            FacePlayer = turn.Enabled && turn.Checked,
            Requires = Value(needs),
            X = (int)px.Value,
            Y = (int)py.Value,
            Chapter = Optional(chapter),
            IfFlag = Optional(flag),
            UnlessFlag = Optional(unless)
        };
        if (create)
        {
            var previousId=EventId;
            EventId=ev.Id;
            try { EditStep(false,ev); }
            finally { if(CurrentEvent==null)EventId=previousId; }
        }
        else ReplaceEvent(ev);
    }

    private void EditStep(bool add, PcModFieldEvent? pendingEvent=null, bool prepend=false)
    {
        if (EventId == null) throw new InvalidOperationException("Choose an event or After Namek first.");
        if (SelectedNpc is { Custom: false } npc)
        {
            if (add) EditNpc(true);
            else EditOriginal(npc);
            return;
        }
        if (Hook?.Mode == "skip") { EditScript(Hook); return; }
        int n = pendingEvent!=null || prepend ? 0 : add ? steps.SelectedIndex + 1 : steps.SelectedIndex;
        if (n < 0) return;
        var list = (pendingEvent?.Steps ?? Sequence).ToList();
        var step = add ? new PcModStoryStep(["Hello!"]) : list[n];
        var pages = Box(280, string.Join("\r\n\r\n", step.Pages.Select(p => p.Replace("\r", "").Replace("\n", "\r\n"))), 86);
        var label = Box(200, step.Label ?? "");
        var enemies = cast.SelectMany(c => c.Levels.Select(l => (Name: c.Id + "    /    Level " + l.Level, Actor: (string?)c.Id, Level: (int?)l.Level, Group: (int?)null))).ToList();
        foreach (var g in PcModStoryBook.AvailableEncounters(content.Data).OrderBy(g => g.Id))
            enemies.Add((g.Id + "    " + string.Join(", ", g.Slots.OfType<int>().Select(i => content.Data.Actor(i).Name)), null, null, g.Id));
        var battle = Options(enemies.Select(e => e.Name), enemies.OrderBy(e => e.Level).FirstOrDefault(e => e.Actor == step.Opponent && e.Group == step.Encounter && (step.Level == null || e.Level == step.Level)).Name);
        var travel = Options(story.Maps.Select(m => m.Id).Append("return"), step.Travel);
        var film = Options(story.Films.Select(f => f.Id), step.Film);
        film.Enabled = step.Cue == null; travel.Enabled = Hook == null && SelectedNpc == null;
        var labels = list.Skip(add ? n : n + 1).Select(s => s.Label).OfType<string>().Append("end").ToArray();
        var next = Options(labels, step.Next, "Following step");
        var yes = Options(labels, step.Yes); var no = Options(labels, step.No);
        var chapter = Box(200, step.Chapter ?? ""); chapter.Enabled = Hook == null && SelectedNpc == null;
        var set = FlagName(200, step.SetFlag); var clear = FlagName(200, step.ClearFlag);
        var need = FlagName(200, step.IfFlag); var fallback = Options(labels, step.Otherwise);
        using var edit = new StudioForm
        {
            Text = $"{EventId}   /   Step {n + 1}",
            Font = Body,
            ForeColor = TextColor,
            BackColor = Ink,
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            ShowInTaskbar = false,
            MaximizeBox = false,
            MinimizeBox = false,
            ClientSize = new(818, 607)
        };
        var body = new Panel { Dock = DockStyle.Left, Width = 405, Padding = new(10), BackColor = StudioUi.Panel };
        var flow = new Panel { Dock = DockStyle.Right, Width = 405, Padding = new(10), BackColor = StudioUi.Panel };
        void Place(Control parent, Control field, int left, int top, int width)
        {
            field.Location = new(left, top); field.Width = width; parent.Controls.Add(field);
        }
        void Row(Control parent, string caption, Control field, int top)
        {
            field.AccessibleName ??= caption;
            Place(parent, Note(caption), 14, top + 4, 120); Place(parent, field, 141, top, 246);
        }
        void Title(Control parent, string text, int top)
        {
            var h = Heading(text); h.Dock = DockStyle.None; Place(parent, h, 10, top, 385);
        }
        Title(body, "Dialogue", 10);
        var pageTip = Note("Separate pages with a blank line.");
        Place(body, pageTip, 14, 53, 370);
        pages.AccessibleName = "Dialogue pages";
        pages.Height = 108;
        Place(body, pages, 14, 79, 373);
        var bubble = new Label
        {
            Font = new Font("Consolas", S(16f), FontStyle.Bold, GraphicsUnit.Pixel),
            BackColor = preview.BackColor,
            ForeColor = preview.ForeColor,
            UseMnemonic = false,
            Height = 88,
            Padding = new(12, 10, 8, 2)
        };
        Place(body, bubble, 14, 198, 373);
        var counter = Note(""); Place(body, counter, 14, 302, 140);
        int page = 0;
        string[] Pages() => pages.Text.Replace("\r", "").Split("\n\n", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        void Preview(int delta)
        {
            var all = Pages();
            page = Math.Clamp(page + delta, 0, Math.Max(0, all.Length - 1));
            counter.Text = all.Length > 0 ? $"Page {page + 1} of {all.Length}" : "No dialogue";
            try { bubble.Text = all.Length > 0 ? PcModFiles.FitPage(all[page]) : ""; bubble.ForeColor = preview.ForeColor; }
            catch (InvalidDataException ex) { bubble.Text = ex.Message; bubble.ForeColor = Color.Firebrick; }
        }
        pages.TextChanged += (_, _) => { page = Pages().Length - 1; Preview(0); };
        Preview(0);
        Place(body, Tool("Previous", () => Preview(-1)), 200, 295, 82);
        Place(body, Tool("Next", () => Preview(1)), 302, 295, 78);
        Title(body, "Actions", 339);
        Row(body, "Travel first", travel, 384);
        var arrival=step.Arrival;
        var pinpoint=Tool("Pick landing",()=>arrival=Landing(edit,story.Maps.Single(m=>m.Id==Value(travel)),arrival));
        Place(body,pinpoint,14,540,141);
        PcModEnemy? PreviewFoe()
        {
            if(battle.SelectedIndex<=0)return null;
            if(step.Boss?.Opening is {} group)return group.Members.FirstOrDefault(f=>f.Fighter!=null);
            var foe=enemies[battle.SelectedIndex-1];
            return foe.Actor is null ? null : new(null,foe.Actor,foe.Level!.Value);
        }
        var previewBattle=Tool("Preview attack",()=>{
            if(PreviewFoe() is not {} foe)return;
            if(step.Boss?.Opening is {} opening)
            {
                var options=opening.Members.Where(f=>f.Fighter!=null).ToArray();
                if(options.Length>1)
                {
                    var pick=Pick(245,options.Select(EnemyName).ToArray());
                    using var choose=Prompt("Preview attack",("Custom fighter",pick));
                    if(choose.ShowDialog(edit)!=DialogResult.OK)return;
                    foe=options[pick.SelectedIndex];
                }
            }
            ShowAttack(edit,cast.Single(c=>c.Id==foe.Fighter),foe.Level);
        });
        Place(body,previewBattle,166,540,161);
        var lineupLabel=Note("");
        lineupLabel.AutoSize=false;lineupLabel.AutoEllipsis=true;lineupLabel.Height=24;
        Place(body,lineupLabel,14,578,373);
        void UpdateButtons()
        {
            pinpoint.Enabled=travel.Enabled && story.Maps.Any(m=>m.Id==Value(travel));
            previewBattle.Enabled=PreviewFoe()!=null;
            lineupLabel.Text=battle.SelectedIndex<=0 ? "Choose an opponent to enable Boss battle." :
                step.Boss?.Opening!=null ? "Opening override: "+BattleName(step) :
                "Starts with "+battle.Text;
        }
        travel.SelectedIndexChanged+=(_,_)=>{arrival=null;UpdateButtons();};
        battle.SelectedIndexChanged+=(_,_)=>UpdateButtons();UpdateButtons();
        Row(body, "Cutscene", film, 420);
        Row(body, "Base battle", battle, 456);
        Button ActionButton(string name,int x,Func<bool> active,Func<PcModStoryStep> change)
        {
            Button? button=null;
            void Mark() => button!.BackColor=active() ? Blue : Surface;
            button=Tool(name,()=>{step=change();Mark();UpdateButtons();});
            button.AutoSize=false;
            Place(body,button,x,499,91);
            Mark();
            return button;
        }
        ActionButton("Party",12,()=>step.Join!=null || step.Leave!=null,()=>PartyAction(edit,step));
        ActionButton("Form",107,()=>step.Transform!=null,()=>FormAction(edit,step,labels));
        var rewards = ActionButton("Rewards",202,()=>step.Reward!=null,()=>step with {Reward=RewardAction(edit,step.Reward,labels)});
        var boss=ActionButton("Boss battle",297,()=>step.Boss!=null,()=>step with {Boss=BossAction(edit,step.Boss,labels)});
        boss.Enabled=battle.SelectedIndex>0;
        battle.SelectedIndexChanged+=(_,_)=>boss.Enabled=battle.SelectedIndex>0;
        Title(flow, "Story flow", 10);
        Row(flow, "Step label", label, 54);
        Row(flow, "Next", next, 89);
        Row(flow, "If Yes", yes, 124);
        Row(flow, "If No", no, 159);
        Place(flow, Note("Use labels on later steps to create a choice."), 14, 198, 371);
        Title(flow, "Chapter and flags", 234);
        Row(flow, "Start chapter", chapter, 278);
        Row(flow, "Set flag", set, 314);
        Row(flow, "Clear flag", clear, 350);
        Row(flow, "Needs flag", need, 386);
        Row(flow, "Otherwise", fallback, 422);
        var cancel = Tool("Cancel", () => edit.DialogResult = DialogResult.Cancel);
        var apply = Tool("Apply step", () =>
        {
            var values = Pages();
            if (values.Length is < 1 or > 32) throw new InvalidDataException("Write between 1 and 32 pages.");
            foreach (var value in values) PcModFiles.FitPage(value);
            if ((Value(yes) == null) != (Value(no) == null) || Value(yes) != null && (Value(next) != null || battle.SelectedIndex > 0))
                throw new InvalidDataException("Use both Yes and No targets without Next or a battle. Create labeled steps first.");
            if (Value(yes) != null && PcModFiles.FitPage(values[^1]).Count(c => c == '\n') > 1)
                throw new InvalidDataException("Allow one line for the choices. Shorten the last page to two lines.");
            if ((Optional(need) == null) != (Value(fallback) == null))
                throw new InvalidDataException("Set both Needs flag and Otherwise, or leave both blank.");
            if (Optional(label) is { } target && (target == "end" || !PcModFiles.ValidId(target) ||
                list.Where((_, i) => add || i != n).Any(s => s.Label == target)))
                throw new InvalidDataException("Choose a unique step label. The name 'end' is reserved.");
            if (!add && step.Label is { } old && Optional(label) != old &&
                list.Any(s => s.Sequence?.Failure==old || s.Sequence?.Answers.Any(a=>a.To==old)==true || s.Yes == old || s.No == old || s.Next == old || s.Otherwise == old || s.Reward?.Failure == old || s.Boss?.Loss == old || s.Transform?.Failure == old))
                throw new InvalidDataException("Another step points to this label. Redirect the link before renaming it.");
            edit.DialogResult = DialogResult.OK;
        }, Blue);
        var scene=Tool(step.Beat==null ? "Team / ending" : "Team / ending *",()=>step=EditBeat(edit,step));
        Place(flow,scene,14,478,162);
        Place(flow,Tool("Party action",()=>step=step with {Action=Intervention(edit,step.Action,false)}),14,530,137);
        Place(flow,Tool("Rules / choices",()=>step=step with {Sequence=Rules(edit,step.Sequence,labels)}),168,530,155);
        const string hideSpeaker = "Hide during this step";
        StudioPicker? speaker = null;
        if ((pendingEvent ?? CurrentEvent)?.Location != null)
        {
            speaker = Options(new[] { hideSpeaker }.Concat(sprites.FighterSprites).Concat(EventSprites),
                step.EventSprite == PcModStoryStep.HideEventSprite ? hideSpeaker : step.EventSprite, "Use event sprite");
            Row(flow, "Map sprite", speaker, 571);
        }
        Place(flow, cancel, 198, 478, 76); Place(flow, apply, 291, 478, 99);
        edit.Controls.AddRange([body, flow]); edit.CancelButton = cancel;
        using var pointer = add && !prepend ? null : GuideDialogue(edit, n, pages, apply, yes, no, travel,
            label, battle, set, need, fallback, clear, rewards, () => step.Reward, next);
        if (pointer != null) pageTip.Visible = false;
        if ((Workshop == null ? ShowChapter(edit) : ShowTool(edit)) != DialogResult.OK) return;
        var text = Pages();
        var encounter = battle.SelectedIndex > 0 ? enemies[battle.SelectedIndex - 1] : default;
        step = step with
        {
            Pages = text,
            Label = Optional(label),
            Travel = Value(travel),
            Arrival = arrival,
            Film = Value(film),
            EventSprite = speaker == null ? null : Value(speaker) == hideSpeaker ? PcModStoryStep.HideEventSprite : Value(speaker),
            Chapter = Optional(chapter),
            Boss = battle.SelectedIndex>0 ? step.Boss : null,
            Encounter = encounter.Group,
            Opponent = encounter.Actor,
            Level = encounter.Level,
            Yes = Value(yes),
            No = Value(no),
            Next = Value(next),
            SetFlag = Optional(set),
            ClearFlag = Optional(clear),
            IfFlag = Optional(need),
            Otherwise = Value(fallback)
        };
        if (add) list.Insert(n, step); else list[n] = step;
        if (n == list.Count - 1 && battle.SelectedIndex > 0) list.Add(new(["We made it!"]));
        if(pendingEvent==null)SaveSteps(list.ToArray(), n);
        else
        {
            Commit(story with {Field=[..story.Field,pendingEvent with {Steps=list.ToArray()}]});
            ShowSteps();
        }
    }
}
