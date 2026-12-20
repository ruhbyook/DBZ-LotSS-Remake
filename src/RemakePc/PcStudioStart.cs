using System.Drawing;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using DbzLotss.RemakeRuntime;
using static DbzLotss.RemakePc.StudioUi;

namespace DbzLotss.RemakePc;

// The start screen holds only a draft name. No project exists until Create.
internal sealed partial class PcStudioStart : UserControl
{
    private readonly TextBox name = Box(430), id = Box(430), search = Box(330);
    private readonly StudioPicker template = Pick(430, "Original campaign", "Starter island", "The Signal (legacy)", "Copy selected project", "The Last Relay");
    private readonly ListBox existing = Choices();
    private readonly Label explanation, validation, noResults;
    private readonly Button create, open;
    private readonly PcModLibrary.Entry[] entries;
    private readonly HashSet<string> taken;
    private readonly Action<PcModLibrary.Entry>? delete;
    private readonly Font heading = new("Segoe UI", S(21f), FontStyle.Bold, GraphicsUnit.Pixel);
    private bool automatic = true, updating;

    internal PcStudioStart(PcModLibrary.Entry[] entries, string? current,
        Action<string, string, ProjectTemplate, string?> createProject, Action<string> openProject,
        Action install, Action? back, Action<PcModLibrary.Entry>? delete = null)
    {
        this.delete = delete;
        this.entries = entries.OrderBy(e => e.Id is "story-example" or "example-mod")
            .ThenBy(e => e.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();
        taken = entries.SelectMany(e => new[] { e.Id, e.Folder }).ToHashSet(StringComparer.OrdinalIgnoreCase);
        Dock = DockStyle.Fill;
        BackColor = Ink;
        Font = Body;
        ForeColor = TextColor;
        var card = new Panel { Size = new(938, 568), BackColor = Ink };
        Controls.Add(card);
        void Center() => card.Location = new(Math.Max(0, (ClientSize.Width - card.Width) / 2),
            Math.Max(0, (ClientSize.Height - card.Height) / 2));
        Resize += (_, _) => Center();
        Center();
        var left = new Panel { Bounds = new(0, 144, 492, 424), BackColor = StudioUi.Panel };
        var right = new Panel { Bounds = new(506, 144, 432, 424), BackColor = StudioUi.Panel };
        card.Controls.AddRange([left, right, new PcLauncher.Landscape(studio: true) { Bounds = new(0, 0, 938, 132) }]);

        static void Place(Panel parent, Control c, int x, int y, int width, int height)
        {
            c.AutoSize = false;
            c.Dock = DockStyle.None;
            c.Bounds = new(x, y, width, height);
            c.TabIndex = parent.Controls.Count;
            parent.Controls.Add(c);
        }
        Label Caption(Panel parent, string text, int y, int height, Font font, Color color)
        {
            var label = new Label { Text = text, UseMnemonic = false, Font = font, ForeColor = color,
                TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true };
            Place(parent, label, 26, y, parent.Width - 52, height);
            return label;
        }

        Caption(left, "New project", 16, 36, heading, TextColor);
        Caption(left, "Project name", 63, 23, Strong, TextColor);
        name.MaxLength = 80;
        name.AccessibleName = "Project name";
        Place(left, name, 26, 90, 440, 26);
        Caption(left, "Start with", 126, 23, Strong, TextColor);
        template.AccessibleName = "Start with";
        Place(left, template, 26, 153, 440, 26);
        explanation = Caption(left, "", 183, 47, Body, Muted);
        Caption(left, "Project ID", 240, 23, Strong, TextColor);
        id.MaxLength = 64;
        id.AccessibleName = "Project ID";
        Place(left, id, 26, 267, 440, 26);
        validation = Caption(left, "", 295, 44, Body, Muted);
        create = Tool("Create project", () => createProject(name.Text.Trim(), id.Text.Trim(), Template,
            Template == ProjectTemplate.Copy ? Selected?.Folder : null), Blue, "\uE710");
        Place(left, create, 26, 355, back == null ? 440 : 300, 43);
        if (back != null) Place(left, Tool("Back", back), 340, 355, 126, 43);

        Caption(right, "Open a project", 16, 36, heading, TextColor);
        search.PlaceholderText = "Search by name or folder";
        search.AccessibleName = "Search installed projects";
        var label = Caption(right, "Search", 64, 26, Strong, Muted);
        label.Width = 58;
        Place(right, search, 88, 64, 318, 26);
        existing.AccessibleName = "Installed projects";
        existing.ItemHeight = S(48);
        existing.BackColor = Ink;
        existing.DrawItem += DrawProject;
        Place(right, existing, 26, 103, 380, 240);
        noResults = Caption(right, "", 144, 90, Body, Muted);
        noResults.TextAlign = ContentAlignment.MiddleCenter;
        noResults.BringToFront();
        open = Tool("Open project", () => { if (Selected is { } entry) openProject(entry.Folder); }, Surface, "\uE8E5");
        Place(right, open, 26, 355, 192, 43);
        Place(right, Tool("Install ZIP", install, Surface, "\uE896"), 228, 355, 178, 43);
        existing.MouseDoubleClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left && existing.IndexFromPoint(e.Location) >= 0) open.PerformClick();
        };
        if (delete != null)
        {
            var menu = new ContextMenuStrip { ShowImageMargin = false, Font = Body };
            menu.Items.Add("Open project").Click += (_, _) => open.PerformClick();
            menu.Items.Add("Delete project...").Click += (_, _) => Later(DeleteSelected);
            menu.Opening += (_, e) => e.Cancel = Selected == null;
            existing.ContextMenuStrip = menu;
            existing.MouseDown += (_, e) =>
            {
                int index = existing.IndexFromPoint(e.Location);
                if (e.Button == MouseButtons.Right && index >= 0) existing.SelectedIndex = index;
            };
            Disposed += (_, _) => menu.Dispose();
        }
        search.TextChanged += (_, _) => Filter();
        existing.SelectedIndexChanged += (_, _) => RefreshDraft();
        template.SelectedIndexChanged += (_, _) => RefreshDraft();
        name.TextChanged += (_, _) => { if (automatic) SuggestId(); RefreshDraft(); };
        id.TextChanged += (_, _) => { if (!updating) automatic = id.Text.Length == 0; RefreshDraft(); };
        Filter(current);
        string suggestion = "My story";
        for (int n = 2; entries.Any(e => e.Name.Equals(suggestion, StringComparison.OrdinalIgnoreCase)); n++)
            suggestion = "My story " + n;
        name.Text = suggestion;
    }

    private ProjectTemplate Template => (ProjectTemplate)template.SelectedIndex;
    private PcModLibrary.Entry? Selected => existing.SelectedItem as PcModLibrary.Entry;
    internal void PrepareTutorialCopy()
    {
        if (Selected?.Id is not (PcStudioTutorial.Id or PcWorkshop.Id)) return;
        template.SelectedIndex = (int)ProjectTemplate.Copy;
        name.Text = Selected.Id == PcWorkshop.Id ? "Storm Watch" : "Island Rescue";
        FocusName();
    }

    internal void FocusName() { name.Focus(); name.SelectAll(); }

    // Studio rebuilds this page after a delete, so leave the menu or key first.
    private void Later(Action action)
    {
        if (IsHandleCreated) BeginInvoke(action);
        else action();
    }
    internal void DeleteSelected()
    {
        if (Selected is { } entry) delete?.Invoke(entry);
    }

    private void Filter(string? current = null)
    {
        string query = search.Text.Trim();
        var matches = entries.Where(e => e.Name.Contains(query, StringComparison.OrdinalIgnoreCase)
            || e.Folder.Contains(query, StringComparison.OrdinalIgnoreCase)).ToArray();
        existing.Items.Clear();
        existing.Items.AddRange(matches);
        noResults.Visible = matches.Length == 0;
        noResults.Text = entries.Length == 0 ? "Create your first project or install a mod ZIP." : "No matching projects.";
        if (matches.Length > 0) existing.SelectedItem = matches.FirstOrDefault(e => e.Folder == current) ?? matches[0];
        RefreshDraft();
    }

    private void SuggestId()
    {
        string slug = Regex.Replace(name.Text.ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-');
        if (slug == "" && !string.IsNullOrWhiteSpace(name.Text)) slug = "project";
        string candidate = slug[..Math.Min(slug.Length, 64)];
        for (int n = 2; taken.Contains(candidate) || PcModLibrary.ReservedFolder(candidate); n++)
        {
            string suffix = "-" + n;
            candidate = slug[..Math.Min(slug.Length, 64 - suffix.Length)] + suffix;
        }
        updating = true;
        id.Text = candidate;
        updating = false;
    }

    private void RefreshDraft()
    {
        open.Enabled = Selected != null;
        explanation.Text = Template switch
        {
            ProjectTemplate.Island => "Start with one editable island. A pod south of Kame House takes you there and another brings you back.",
            ProjectTemplate.Relay => "A story chapter with a playable recruit, a village, optional rescue, training and a two-stage boss.",
            ProjectTemplate.Example => "Make a fresh copy of the example quest with battles, branching dialogue and cutscenes.",
            ProjectTemplate.Copy => Selected == null ? "Select a project on the right to copy." : "Copy the saved files from " + Selected.Name + ". Its saves stay separate.",
            _ => "Edit the original story, maps and NPCs or add a chapter after Namek. The base game stays unchanged."
        };
        string key = id.Text.Trim();
        string? error = string.IsNullOrWhiteSpace(name.Text) ? "Enter a project name."
            : !PcModFiles.ValidId(key) ? "Use letters A-Z, digits, dashes or underscores for the ID."
            : PcModLibrary.ReservedFolder(key) ? "Windows reserves that folder name. Choose another ID."
            : taken.Contains(key) ? "That ID is taken. Choose another to keep saves separate."
            : Template == ProjectTemplate.Copy && Selected == null ? "Choose a project to copy." : null;
        create.Enabled = error == null;
        validation.Text = error ?? "This ID names the project folder and keeps its save slots separate.";
        validation.ForeColor = error == null ? Muted : Gold;
    }

    private void DrawProject(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= existing.Items.Count) return;
        var entry = (PcModLibrary.Entry)existing.Items[e.Index];
        bool selected = e.State.HasFlag(DrawItemState.Selected);
        using var fill = new SolidBrush(selected ? Surface : Ink);
        e.Graphics.FillRectangle(fill, e.Bounds);
        using var line = new SolidBrush(selected ? Cyan : Edge);
        e.Graphics.FillRectangle(line, e.Bounds.Left, e.Bounds.Top, S(3), e.Bounds.Height);
        var r = Rectangle.Inflate(e.Bounds, -S(14), -S(4));
        r.Height /= 2;
        const TextFormatFlags flags = TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter;
        TextRenderer.DrawText(e.Graphics, entry.Name, Strong, r, TextColor, flags);
        r.Offset(0, r.Height);
        string detail = entry.Credits is { Length: > 0 } credits ? entry.Folder + "   /   " + credits : entry.Folder;
        TextRenderer.DrawText(e.Graphics, detail, Small, r, selected ? Cyan : Muted, flags);
        e.DrawFocusRectangle();
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys key)
    {
        if (key == Keys.Down && search.Focused) { existing.Focus(); return true; }
        if (key == Keys.Delete && existing.Focused && Selected != null && delete != null) { Later(DeleteSelected); return true; }
        if (key == Keys.Enter && (name.Focused || id.Focused || search.Focused || existing.Focused))
        {
            (search.Focused || existing.Focused ? open : create).PerformClick();
            return true;
        }
        return base.ProcessCmdKey(ref msg, key);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) heading.Dispose();
        base.Dispose(disposing);
    }
}
