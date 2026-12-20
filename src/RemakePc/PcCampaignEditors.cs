using System.Drawing;
using System.Text.Json;
using System.Windows.Forms;
using DbzLotss.RemakeRuntime;
using static DbzLotss.RemakePc.StudioUi;

namespace DbzLotss.RemakePc;

internal sealed partial class PcDialogueEditor : StudioPage
{
    private sealed record Line(int Script, int Operation, int Page, string Text)
    {
        public override string ToString() => $"{Script}.{Operation}.{Page}    {Text.Replace('\n', ' ')}";
    }
    private readonly ListBox list = Choices();
    private readonly TextBox search = Box(240), draft = Box(300, "", 110);
    private readonly Label original = Heading(""), preview = Heading("");
    private readonly CheckBox edited = Toggle("Only replacements");
    private readonly Dictionary<(int, int, int), PcModText> edits;
    private readonly List<Line> lines = [];
    private readonly Action<bool> persist;
    private bool syncing;
    private readonly record struct Change(int Script, int Operation, int Page, string Text);
    private readonly EditHistory<Change[]> history;
    internal override bool Dirty => history.Dirty;
    internal override bool CanUndo => history.CanUndo;
    internal override bool CanRedo => history.CanRedo;
    internal override bool Searching => search.Focused;
    internal PcDialogueEditor(string root, PcModLibrary library, PcModPackage plan, PcGameData data)
    {
        var file = plan.Manifest.Dialogue;
        var text = PcModFiles.Read<PcModDialogue>(root, file);
        edits = text.Replacements.ToDictionary(t => (t.Script, t.Operation, t.Page));
        history = new(Edits(), (a, b) => a.SequenceEqual(b));
        persist = validateOnly => { text.Replacements = edits.Values.ToArray(); library.SaveFile(root, file, text, validateOnly); };
        foreach (var script in data.Messages)
            for (int i = 0; i < script.Operations.Length; i++)
                if (script.Operations[i] is { Kind: "text", Pages: { } pages })
                    for (int j = 0; j < pages.Length; j++) lines.Add(new(script.Id, i, j, pages[j].Text));
        var right = new Panel { Dock = DockStyle.Right, Width = 375, BackColor = StudioUi.Panel, Padding = new(10) };
        original.Height = 80; original.Font = Body; draft.Dock = DockStyle.Top;
        right.AutoScroll = true;
        right.Resize += (_, _) => draft.Height = Math.Clamp(right.Height - S(345), S(72), S(144));
        preview.Height = 86; preview.Font = new Font("Consolas", S(16f), GraphicsUnit.Pixel);
        right.Controls.AddRange([preview, Heading("In-game preview   /   3 lines of 24"), Bar(Tool("Restore original", ResetLine)), draft, Heading("Replacement"), original, Heading("Original dialogue")]);
        StyleList(list);
        Controls.AddRange([list, right, Bar([Note("Find text or ID"), search, edited, HistoryTools()]), Heading("Campaign dialogue")]);
        list.SelectedIndexChanged += (_, _) => SelectLine();
        search.TextChanged += (_, _) => Filter(); edited.CheckedChanged += (_, _) => Filter();
        draft.TextChanged += (_, _) => UpdateText();
        Filter();
    }
    private void Filter()
    {
        list.BeginUpdate(); list.Items.Clear();
        foreach (var line in lines)
        {
            var change = edits.GetValueOrDefault((line.Script, line.Operation, line.Page));
            if (edited.Checked && change == null) continue;
            if (line.ToString().Contains(search.Text, StringComparison.OrdinalIgnoreCase) || change?.Text.Contains(search.Text, StringComparison.OrdinalIgnoreCase) == true)
                list.Items.Add(line);
        }
        if (list.Items.Count > 0) list.SelectedIndex = 0;
        list.EndUpdate(); SelectLine();
    }
    private Change[] Edits() => edits.Values.Select(t => new Change(t.Script, t.Operation, t.Page, t.Text))
        .OrderBy(c => c.Script).ThenBy(c => c.Operation).ThenBy(c => c.Page).ToArray();
    private void SelectLine()
    {
        // Typing on another line starts a new undo step.
        history.Break();
        syncing = true;
        var line = list.SelectedItem as Line;
        original.Text = line?.Text ?? "No matching lines.";
        draft.Enabled = line != null;
        draft.Text = line == null ? "" : (edits.GetValueOrDefault((line.Script, line.Operation, line.Page))?.Text ?? line.Text).Replace("\r", "").Replace("\n", "\r\n");
        syncing = false; PreviewText();
    }
    private void ResetLine()
    {
        if (list.SelectedItem is not Line line) return;
        history.Break();
        draft.Text = line.Text.Replace("\r", "").Replace("\n", "\r\n");
        history.Break();
        if (edited.Checked) Filter();
    }
    private void UpdateText()
    {
        PreviewText();
        if (syncing || list.SelectedItem is not Line l) return;
        var key = (l.Script, l.Operation, l.Page);
        var value = draft.Text.Replace("\r", "");
        if (value == l.Text.Replace("\r", "")) edits.Remove(key);
        else edits[key] = new PcModText { Script = l.Script, Operation = l.Operation, Page = l.Page, Text = value };
        history.Record(Edits(), $"line {l.Script}.{l.Operation}.{l.Page}");
        Notify();
    }
    internal override void Undo(bool redo)
    {
        if (history.Step(redo) is not { } target) return;
        var before = Edits();
        edits.Clear();
        foreach (var c in target)
            edits[(c.Script, c.Operation, c.Page)] = new PcModText { Script = c.Script, Operation = c.Operation, Page = c.Page, Text = c.Text };
        // Show the line this step changed, even if the filters hid it.
        var changed = before.Except(target).Concat(target.Except(before)).Select(c => (c.Script, c.Operation, c.Page)).ToArray();
        Filter();
        if (changed.Length > 0 && lines.FirstOrDefault(l => (l.Script, l.Operation, l.Page) == changed[0]) is { } line)
        {
            if (!list.Items.Contains(line)) { search.Clear(); edited.Checked = false; }
            list.SelectedItem = line;
        }
        Notify();
    }
    private void PreviewText()
    {
        try { preview.Text = draft.Enabled ? PcModFiles.FitPage(draft.Text) : ""; preview.ForeColor = TextColor; }
        catch (InvalidDataException e) { preview.Text = e.Message; preview.ForeColor = Gold; }
        Status.Text = $"{list.Items.Count} lines   /   {edits.Count} replacements. Edit the new story's event dialogue in Maps.";
    }
    internal override void SaveChanges(bool validateOnly = false)
    {
        foreach (var edit in edits.Values)
        {
            try { PcModFiles.FitPage(edit.Text); }
            catch (InvalidDataException ex)
            {
                search.Clear();
                list.SelectedItem = lines.First(l => l.Script == edit.Script && l.Operation == edit.Operation && l.Page == edit.Page);
                draft.Focus();
                throw new InvalidDataException($"Line {edit.Script}.{edit.Operation}.{edit.Page}   {ex.Message}", ex);
            }
        }
        persist(validateOnly);
        if (!validateOnly) { history.Saved(); Notify(); }
    }
}

internal sealed partial class PcStatsEditor : StudioPage
{
    private readonly DataGridView table = Table("Actor", "HP", "KI", "BP", "Defense", "XP");
    private readonly StudioPicker view = Pick(225, "Base actors and rewards");
    private readonly TextBox find = Box(138);
    private readonly Label heading = Heading("");
    private readonly Button reset;
    private readonly PcModStats stats;
    private readonly Action<bool> persist;
    private sealed record Draft(string Key, object?[][] Rows);
    private readonly EditHistory<Draft> history;
    private int batch;
    private bool restoring;
    internal override bool Dirty => history.Dirty || table.IsCurrentCellDirty;
    internal override bool CanUndo => history.CanUndo;
    internal override bool CanRedo => history.CanRedo;
    internal override bool Searching => find.Focused;

    // Keep all rows alive while filtering. A row is always tied to its source
    // actor or level, independent of the current selection or visible index.
    private sealed record Source(int Group, string Label, int Id, int? Level, int Hp, int Ki, long Bp, int? Defense, int Xp);
    internal PcStatsEditor(string root, PcModLibrary library, PcModPackage plan, PcGameData data)
    {
        var file = plan.Manifest.Stats;
        stats = PcModFiles.Read<PcModStats>(root, file);
        persist = validateOnly => library.SaveFile(root, file, stats, validateOnly);
        table.Columns[0].ReadOnly = true; table.Columns[0].FillWeight = 155;
        reset = Tool("Restore row", ResetRow);
        find.AccessibleName = "Find actor or level";
        Controls.AddRange([table, Bar([view, Note("Find"), find, reset, HistoryTools()]), heading]);
        foreach (var a in data.Actors)
        {
            var b = plan.Actors.GetValueOrDefault(a.Id) ?? a;
            var src = new Source(0, $"{a.Id}    {a.Name}", a.Id, null, a.Hp, a.Ki, a.Bp, a.Defense, a.Experience);
            table.Rows[table.Rows.Add(src.Label, b.Hp, b.Ki, b.Bp, b.Defense, b.Experience)].Tag = src;
        }
        foreach (var curve in data.Curves)
        {
            if (curve.Levels.Length == 0) continue;
            // Campaign curve IDs are roster identities, distinct from actor IDs.
            int actor = curve.Id switch { 0 => 0, 1 => 9, 2 => 1, 3 => 10, 4 => 11, 5 => 12, 6 => 13, 7 => 15, 11 => 97, _ => -1 };
            string name = actor < 0 ? curve.Name : data.Actor(actor).Name;
            int group = view.Items.Add($"Levels   /   {name}");
            var levels = (plan.Curves.GetValueOrDefault(curve.Id) ?? curve).Levels;
            for (int i = 0; i < levels.Length; i++)
            {
                var a = curve.Levels[i]; var b = levels[i];
                string kind = a.Level > data.Combat.LevelCaps[curve.Id] ? "special" : a.Level == 1 ? "base" : "gain";
                var src = new Source(group, $"Level {a.Level}    {kind}", curve.Id, a.Level, a.Hp, a.Ki, a.Bp, null, a.Experience);
                table.Rows[table.Rows.Add(src.Label, b.Hp, b.Ki, b.Bp, null, b.Experience)].Tag = src;
            }
        }
        view.SelectedIndexChanged += (_, _) => { if (find.Text == "") Filter(); else find.Clear(); };
        find.TextChanged += (_, _) => Filter();
        Filter();
        history = new(Snapshot(), (a, b) => a.Key == b.Key);
        table.CellValueChanged += (_, _) => Record();
        table.CurrentCellDirtyStateChanged += (_, _) => Notify();
    }

    private Draft Snapshot()
    {
        var rows = Cells(table);
        return new(JsonSerializer.Serialize(CellText(rows)), rows);
    }
    private void Record()
    {
        if (restoring || batch > 0) return;
        history.Record(Snapshot());
        Notify();
    }
    internal override void Undo(bool redo)
    {
        // Commit a half-typed cell first, so undo reverts it.
        FinishCell(table);
        Record();
        if (history.Step(redo) is not { } draft) return;
        var now = CellText(Cells(table));
        var next = CellText(draft.Rows);
        DataGridViewRow? first = null;
        int column = 1;
        restoring = true;
        try
        {
            for (int i = 0; i < table.Rows.Count; i++)
            {
                if (now[i].SequenceEqual(next[i])) continue;
                if (first == null)
                {
                    first = table.Rows[i];
                    column = Enumerable.Range(1, next[i].Length - 1).FirstOrDefault(c => now[i][c] != next[i][c], 1);
                }
                table.Rows[i].SetValues(draft.Rows[i]);
            }
        }
        finally { restoring = false; }
        // Show the changed row, switching the view or clearing Find if they hide it.
        if (first is { Tag: Source source })
        {
            if (view.SelectedIndex != source.Group) view.SelectedIndex = source.Group;
            if (!first.Visible) find.Clear();
            table.CurrentCell = first.Cells[table.Columns[column].Visible ? column : 1];
        }
        Notify();
    }

    private void Filter()
    {
        FinishCell(table);
        table.CurrentCell = null;
        bool levels = view.SelectedIndex != 0;
        table.Columns[0].HeaderText = levels ? "Level" : "Actor";
        table.Columns[4].Visible = !levels;
        table.Columns[5].HeaderText = levels ? "Total XP" : "XP";
        DataGridViewRow? first = null;
        foreach (DataGridViewRow row in table.Rows)
        {
            var src = (Source)row.Tag!;
            row.Visible = src.Group == view.SelectedIndex && src.Label.Contains(find.Text.Trim(), StringComparison.OrdinalIgnoreCase);
            if (row.Visible) first ??= row;
        }
        reset.Enabled = first != null;
        if (first != null) table.CurrentCell = first.Cells[0];
        heading.Text = levels ? "Party growth    /    " + view.Text : "Campaign actors    /    Base stats and enemy rewards";
        Status.Text = first == null ? "No matches. Clear Find to show all rows."
            : levels ? "HP and XP are totals. On gain rows, KI and BP are added at level-up. Special rows set absolute values."
            : "For party HP, KI and BP, choose Levels from the list above. Base values can be zero.";
    }

    private void ResetRow()
    {
        if (table.CurrentRow is not { Tag: Source a } row) return;
        FinishCell(table);
        batch++;
        try { row.SetValues(a.Label, a.Hp, a.Ki, a.Bp, a.Defense, a.Xp); }
        finally { batch--; }
        Record();
    }

    internal override void SaveChanges(bool validateOnly = false)
    {
        FinishCell(table);
        Record();
        var entries = new List<PcModStat>();
        var levels = new List<PcModLevel>();
        int lastGroup = 0, lastXp = 0;
        bool lastChanged = false;
        foreach (DataGridViewRow row in table.Rows)
        {
            var a = (Source)row.Tag!;
            void Error(int column, string message)
            {
                view.SelectedIndex = a.Group;
                find.Clear();
                table.CurrentCell = row.Cells[column];
                table.Focus();
                throw new InvalidDataException($"{view.Text}   /   {a.Label}   /   {table.Columns[column].HeaderText}   {message}");
            }
            int? Override(int i, long original, int min, int max)
            {
                if (!int.TryParse(row.Cells[i].Value?.ToString(), out var value)) Error(i, "Enter a whole number.");
                if (original == value) return null;
                if (value < min || value > max) Error(i, $"Enter a value from {min} to {max}.");
                return value;
            }
            var hp = Override(1, a.Hp, 1, 65535);
            var ki = Override(2, a.Ki, 0, 65535);
            var bp = Override(3, a.Bp, 1, 16777215);
            var xp = Override(5, a.Xp, 0, 16777215);
            if (a.Level is int level)
            {
                if (lastGroup == a.Group && (xp != null || lastChanged) && (xp ?? a.Xp) < lastXp)
                    Error(5, "Total XP cannot go down. Check this and the previous level.");
                lastChanged = xp != null;
                lastGroup = a.Group; lastXp = xp ?? a.Xp;
                if (hp != null || ki != null || bp != null || xp != null)
                    levels.Add(new() { Curve = a.Id, Level = level, Hp = hp, Ki = ki, Bp = bp, Experience = xp });
            }
            else
            {
                var defense = Override(4, a.Defense!.Value, 0, 255);
                if (hp != null || ki != null || bp != null || xp != null || defense != null)
                    entries.Add(new() { Id = a.Id, Hp = hp, Ki = ki, Bp = bp, Defense = defense, Experience = xp });
            }
        }
        stats.Actors = entries.ToArray(); stats.Levels = levels.ToArray();
        persist(validateOnly);
        if (!validateOnly) { history.Saved(); Notify(); }
    }
}
