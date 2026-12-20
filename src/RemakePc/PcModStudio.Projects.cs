using System.Drawing;
using System.Windows.Forms;
using DbzLotss.RemakeRuntime;
using static DbzLotss.RemakePc.StudioUi;

namespace DbzLotss.RemakePc;

// Rename, update and delete projects. Saves follow the mod ID, which none of
// these change, so an update or a reinstall continues them.
internal sealed partial class PcModStudio
{
    // Studio checks answer these instead of showing dialogs and file pickers.
    private Func<string, bool>? answer = null;
    private Func<Form, DialogResult>? present = null;
    private Func<string?>? pickZip = null;

    private Button ProjectMenu()
    {
        var menu = new ContextMenuStrip { ShowImageMargin = false, Font = Body };
        Button button = null!;
        button = Tool("", () => menu.Show(button, 0, button.Height), null, "\uE712");
        button.Text = "";
        button.AutoSize = false;
        button.Size = new(30, 30);
        button.Padding = new(0);
        button.TextImageRelation = TextImageRelation.Overlay;
        button.ImageAlign = ContentAlignment.MiddleCenter;
        button.AccessibleName = "Project actions";
        button.Disposed += (_, _) => menu.Dispose();
        menu.Items.Add("Details and rename...").Click += (_, _) => Guard(this, ProjectDetails);
        menu.Items.Add("Update from ZIP...").Click += (_, _) => Guard(this, UpdateProject);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Delete project...").Click += (_, _) => Guard(this, () => DeleteProject(selected!));
        return button;
    }

    private bool Ask(string question, string title) => answer?.Invoke(question) ??
        MessageBox.Show(this, question, title, MessageBoxButtons.OKCancel, MessageBoxIcon.Question) == DialogResult.OK;
    private DialogResult Present(Form dialog) => present?.Invoke(dialog) ?? dialog.ShowDialog(this);
    private string? PickZip()
    {
        if (pickZip != null) return pickZip();
        using var picker = new OpenFileDialog { Filter = "Mod ZIP|*.zip", RestoreDirectory = true };
        return picker.ShowDialog(this) == DialogResult.OK ? picker.FileName : null;
    }

    private void ProjectDetails()
    {
        var entry = selected ?? throw new InvalidOperationException("Choose a project first.");
        var dir = Root;
        var manifest = PcModFiles.Read<PcModManifest>(dir, "mod.json");
        TextBox Field(string text, int limit, string hint)
        {
            var box = Box(292);
            box.MaxLength = limit;
            box.Text = text;
            box.PlaceholderText = hint;
            return box;
        }
        var name = Field(manifest.Name, 80, "");
        var version = Field(manifest.Version ?? "", 32, "For example 1.0");
        var author = Field(manifest.Author ?? "", 80, "Optional");
        var about = Field(manifest.Description?.ReplaceLineEndings("\r\n") ?? "", 500, "Shown in the launcher");
        about.Multiline = true;
        about.AcceptsReturn = true;
        about.ScrollBars = ScrollBars.Vertical;
        about.Height = 88;
        var id = Line(manifest.Id + "   (fixed, keeps saves)");
        using var dialog = Prompt("Project details", ("Name", name), ("Version", version), ("Author", author),
            ("Description", about), ("Project ID", id));
        BeforeApply(dialog, name, () => library.Describe(dir, name.Text, version.Text, author.Text, about.Text));
        if (Present(dialog) != DialogResult.OK) return;
        // Pages keep their unsaved edits. Only the project list shows the new name.
        var updated = library.List().First(e => e.Folder == entry.Folder);
        int index = projects.Items.IndexOf(entry);
        if (index >= 0) projects.Items[index] = updated;
        projects.SelectedItem = selected = updated;
        Text = updated.Name + "    /    LotSS Studio";
        status.Text = "Saved the details of " + updated.Name + "    /    Its ID and saves are unchanged.";
    }

    private void Install()
    {
        if (start == null && !CanLeave()) return;
        if (PickZip() is { } zip) InstallZip(zip);
    }

    private void UpdateProject()
    {
        var entry = selected ?? throw new InvalidOperationException("Choose a project first.");
        if (!CanLeave()) return;
        if (PickZip() is { } zip) InstallZip(zip, entry.Folder);
    }

    // A ZIP whose mod is installed asks to replace it, and then keeps its saves.
    private void InstallZip(string zip, string? update = null)
    {
        string? reopen = selected?.Folder, folder = null;
        bool released = false, replaced = false;
        try
        {
            folder = library.Install(zip, (installed, incoming) =>
            {
                if (!Ask(UpdateQuestion(installed, incoming), "Update mod")) return false;
                // Release the open project's files before they move.
                if (installed.Folder == selected?.Folder) { LoadProject(null); released = true; }
                return replaced = true;
            }, update);
        }
        finally { if (released && folder == null) RefreshList(reopen); }
        if (folder == null) return;
        RefreshList(folder);
        if (!replaced || selected is not { } entry) return;
        status.Text = "Updated " + entry.Name + (entry.Version is { } version ? " to version " + version : "") +
            "    /    Saves are kept. The old files are in the Recycle Bin." +
            (inGame && content.Mod?.Id == entry.Id ? " Restart the game to play the update." : "");
    }

    internal static string UpdateQuestion(PcModLibrary.Entry installed, PcModManifest incoming)
    {
        static string Named(string name, string? version) => version == null ? name : name + " (version " + version + ")";
        static System.Version? Number(string? text)
        {
            text = text?.TrimStart('v', 'V');
            if (text != null && !text.Contains('.')) text += ".0";
            return System.Version.TryParse(text, out var number) ? number : null;
        }
        bool older = Number(incoming.Version) is { } next && Number(installed.Version) is { } current && next < current;
        return (older ? "This ZIP holds an older version.\n\n" : "") +
            $"Replace {Named(installed.Name, installed.Version)} with {Named(incoming.Name, incoming.Version)} from this ZIP?\n\n" +
            "Saves stay. The current files, including any Studio edits, go to the Recycle Bin.";
    }

    private void DeleteProject(PcModLibrary.Entry entry)
    {
        if (inGame && content.Mod?.Id == entry.Id)
            throw new InvalidOperationException("The game is running this mod. Choose Disable and restart before deleting it.");
        var saves = new StudioCheck { Text = "Move them to the Recycle Bin too", AutoSize = true, ForeColor = TextColor };
        using var dialog = Prompt("Delete " + entry.Name, ("Project", Line(entry.Name)),
            ("Files", Line("Move to the Recycle Bin")), ("Saves", Line("Kept, so reinstalling continues them")), ("", saves));
        if (dialog.AcceptButton is Button confirm) confirm.Text = "Delete";
        if (Present(dialog) != DialogResult.OK) return;
        var dir = library.DirectoryFor(entry.Folder);
        bool open = entry.Folder == selected?.Folder;
        // Release the open project's files before they move.
        if (open) LoadProject(null);
        try { library.Delete(entry.Folder, saves.Checked); }
        // The shell asks before deleting what the Recycle Bin cannot take.
        catch (OperationCanceledException) { }
        finally { if (open && Path.Exists(dir)) RefreshList(entry.Folder); }
        if (Path.Exists(dir)) return;
        var entries = library.List().ToArray();
        projects.Items.Clear();
        projects.Items.AddRange(entries);
        projects.SelectedItem = selected;
        ShowStart(entries);
    }

    private static Label Line(string text)
    {
        var label = Note(text);
        label.AutoSize = false;
        label.AutoEllipsis = true;
        label.Size = new(292, 24);
        return label;
    }
}
