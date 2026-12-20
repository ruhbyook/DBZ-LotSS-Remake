using System.Drawing;
using System.Text.Json;
using System.Windows.Forms;
using DbzLotss.RemakeRuntime;
using static DbzLotss.RemakePc.StudioUi;

namespace DbzLotss.RemakePc;

internal sealed partial class PcCharacterEditor : StudioPage
{
    private readonly string root, file;
    private readonly PcModLibrary library;
    private readonly List<PcModCharacter> cast;
    private readonly PcModAnimation[] moves;
    private readonly StudioPicker select = Pick(145), ai = Pick(123, "cycle", "strongest", "desperate"), pose = Pick(130);
    private readonly TextBox name = Box(101);
    private readonly NumericUpDown favorite = Number(0, 7, 0);
    private readonly StudioCanvas stage = new() { Dock = DockStyle.Fill };
    private readonly DataGridView ranks = Table("Level", "HP", "KI", "BP", "Defense", "XP", "Attack", "Other moves");
    private readonly Label info = Heading("Sprite sheet");
    private Bitmap? sheet, face;
    private int current = -1, batch;
    private bool loading;
    private EditHistory<Draft>? history;
    internal override bool Dirty => history?.Dirty == true || ranks.IsCurrentCellDirty || Typing(favorite);
    internal override bool CanUndo => history?.CanUndo == true;
    internal override bool CanRedo => history?.CanRedo == true;
    private PcModCharacter Actor => cast[current];

    // The shown fighter lives in the fields and table. Key compares every
    // fighter as text, so choosing another fighter does not count as an edit.
    private sealed record Draft(string Key, PcModCharacter[] Cast, int Current, string Name, string Ai, decimal Favorite, object?[][] Rows);
    private sealed record Entry(PcModCharacter Art, string Name, string Ai, decimal Favorite, string?[][] Rows);

    internal PcCharacterEditor(string root, PcModLibrary library, PcModPackage plan)
    {
        this.root = root; this.library = library; file = plan.Manifest.Characters!;
        cast = PcModFiles.Read<PcModCharacter[]>(root, file).ToList();
        moves = PcModFiles.Read<PcModAnimation[]>(root, plan.Manifest.Animations!);
        ranks.Columns.RemoveAt(6);
        var attack = new DataGridViewComboBoxColumn { Name = "Attack", HeaderText = "Attack", FlatStyle = FlatStyle.Flat, FillWeight = 135 };
        attack.Items.AddRange(moves.Select(x => x.Id).ToArray()); ranks.Columns.Insert(6, attack);
        ranks.Columns[7].FillWeight = 190;
        var top = new Panel { Dock = DockStyle.Top, Height = 269 };
        stage.Paint += (_, e) => Draw(e.Graphics);
        var bar = Bar(Tool("Edit frames",Frames,Blue), pose, Tool("Recolor", Recolor), Tool("Import sheet", () => Import(false)), Tool("Import portrait", () => Import(true)),
            Tool("Export sheet", () => Export(false)), Tool("Export portrait", () => Export(true)));
        bar.Dock = DockStyle.Bottom;
        top.Controls.AddRange([stage, info, bar]);
        var actions = Bar(Tool("Add level", () => Level(true)), Tool("Remove level", () => Level(false)),
            Tool("Choose moves", Assign, Blue), Note("Every level needs a free attack."));
        Controls.AddRange([ranks, actions, top, Bar([select, Tool("Duplicate", Duplicate), Note("Name"), name, Note("AI"), ai, Note("Card"), favorite, HistoryTools()])]);
        select.Items.AddRange(cast.Select(c => c.Id).ToArray());
        select.SelectedIndexChanged += (_, _) => Guard(Switch);
        pose.SelectedIndexChanged += (_, _) => stage.Invalidate();
        ranks.CellValueChanged += (_, _) => Record();
        ranks.CurrentCellDirtyStateChanged += (_, _) => { if (!loading) Notify(); };
        name.TextChanged += (_, _) => Record("name"); ai.SelectedIndexChanged += (_, _) => Record();
        favorite.ValueChanged += (_, _) => Record("card");
        favorite.TextChanged += (_, _) => { if (!loading) Notify(); };
        name.MaxLength = 7;
        select.SelectedIndex = 0;
        history = new(Snapshot(), (a, b) => a.Key == b.Key);
        Resize += (_, _) => top.Height = Math.Clamp(Height / 2 - S(top, 30), S(top, 180), S(top, 330));
        Status.Text = "Edit battle stats here. Duplicate a fighter, import its PNGs and add it to a battle in Maps.";
    }
    private void Record(string? merge = null)
    {
        if (loading || batch > 0 || history == null) return;
        history.Record(Snapshot(), merge);
        Notify();
    }
    // Several cell changes from one command are one undo step.
    private void Batch(Action change)
    {
        batch++;
        try { change(); }
        finally { if (--batch == 0) Record(); }
    }
    private static object?[] Row(PcModRank r) =>
        [r.Level, r.Hp, r.Ki, r.Bp, r.Defense, r.Experience, r.Attack, string.Join(", ", r.OtherAttacks ?? [])];
    private Draft Snapshot()
    {
        decimal card = favorite.Value;
        var rows = Cells(ranks);
        static PcModCharacter Art(PcModCharacter c) => c with { Name = "", Ai = "", Favorite = 0, Levels = [] };
        var entries = cast.Select((c, i) => i == current
            ? new Entry(Art(c), name.Text, ai.Text, card, CellText(rows))
            : new Entry(Art(c), c.Name, c.Ai, c.Favorite, CellText(c.Levels.Select(Row))));
        return new(JsonSerializer.Serialize(entries), cast.ToArray(), current, name.Text, ai.Text, card, rows);
    }
    internal override void Undo(bool redo)
    {
        if (history == null) return;
        // Commit a half-typed cell or number first, so undo reverts it.
        FinishCell(ranks);
        _ = favorite.Value;
        Record();
        if (history.Step(redo) is { } draft) Restore(draft);
        Notify();
    }
    private void Restore(Draft draft)
    {
        loading = true;
        try
        {
            cast.Clear(); cast.AddRange(draft.Cast);
            var ids = cast.Select(c => c.Id).ToArray();
            if (!select.Items.Cast<object>().Select(x => x.ToString()).SequenceEqual(ids))
            {
                select.Items.Clear(); select.Items.AddRange(ids);
            }
            current = draft.Current; select.SelectedIndex = current;
            name.Text = draft.Name; ai.SelectedItem = draft.Ai; favorite.Value = draft.Favorite;
            int shown = pose.SelectedIndex;
            pose.Items.Clear(); pose.Items.AddRange(Actor.Poses);
            pose.SelectedIndex = Math.Clamp(shown, 0, Actor.Poses.Length - 1);
            ranks.Rows.Clear();
            foreach (var row in draft.Rows) ranks.Rows.Add(row);
            RefreshArt();
        }
        finally { loading = false; }
    }
    internal override void Navigate(string id) => select.SelectedItem = id;
    private void Switch()
    {
        if (loading) return;
        loading = true;
        try
        {
            if (current >= 0) CaptureRows();
            current = select.SelectedIndex;
            name.Text = Actor.Name; ai.SelectedItem = Actor.Ai; favorite.Value = Actor.Favorite;
            pose.Items.Clear(); pose.Items.AddRange(Actor.Poses); pose.SelectedIndex = 0;
            ranks.Rows.Clear();
            foreach (var r in Actor.Levels) ranks.Rows.Add(Row(r));
            RefreshArt();
        }
        catch { select.SelectedIndex = current; throw; }
        finally { loading = false; }
        // Usually only the view changes. A new fighter from Duplicate is a step.
        Record();
    }
    private void RefreshArt()
    {
        // Clone before closing the file so an external paint tool can save it.
        static Bitmap LoadArt(string path)
        {
            using var png = new Bitmap(path);
            return new Bitmap(png);
        }
        sheet?.Dispose(); face?.Dispose();
        sheet = LoadArt(PcModFiles.FileIn(root, Actor.Sheet));
        face = Actor.Portrait == null ? null : LoadArt(PcModFiles.FileIn(root, Actor.Portrait));
        info.Text = $"{Actor.Id}    /    {Actor.Poses.Length} poses    /    Sheet {sheet.Width} x 64 px    /    Portrait 32 x 32 px";
        stage.Invalidate();
    }
    private void Draw(Graphics g)
    {
        if (sheet == null || pose.SelectedIndex < 0) return;
        Pixels(g);
        int size = Math.Min(S(192), stage.Height - S(12)), x = stage.Width / 2 - size / 2, y = (stage.Height - size) / 2;
        if (size < 1) return;
        using var tile = new SolidBrush(Surface);
        g.FillRectangle(tile, x, y, size, size);
        g.DrawImage(sheet, new Rectangle(x, y, size, size), new Rectangle(64 * pose.SelectedIndex, 0, 64, 64), GraphicsUnit.Pixel);
        if (face != null) g.DrawImage(face, x - S(108), (stage.Height - S(80)) / 2, S(80), S(80));
        int w = Math.Min(S(sheet.Width), stage.Width - x - size - S(44));
        if (w > 0) g.DrawImage(sheet, x + S(22) + size, (stage.Height - 64 * w / sheet.Width) / 2, w, 64 * w / sheet.Width);
    }
    private void Import(bool portrait)
    {
        using var dialog = new OpenFileDialog { Filter = "PNG image|*.png", RestoreDirectory = true };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        _ = PcModTools.ReadPng(dialog.FileName, portrait ? 32 : Actor.Poses.Length * 64, portrait ? 32 : 64);
        string relative = Actor.Id + (portrait ? "-face-" : "-sheet-") + Guid.NewGuid().ToString("N")[..8] + ".png";
        File.Copy(dialog.FileName, Path.Combine(root, relative));
        cast[current] = portrait ? Actor with { Portrait = relative } : Actor with { Sheet = relative };
        RefreshArt(); Record();
    }
    private void Export(bool portrait)
    {
        var path = (portrait ? Actor.Portrait : Actor.Sheet) ?? throw new InvalidOperationException("Import a portrait first.");
        using var dialog = new SaveFileDialog { Filter = "PNG image|*.png", FileName = Path.GetFileName(path), RestoreDirectory = true };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        if (!dialog.FileName.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Choose a PNG file.");
        string source = PcModFiles.FileIn(root, path);
        if (!source.Equals(dialog.FileName, StringComparison.OrdinalIgnoreCase)) File.Copy(source, dialog.FileName, overwrite: true);
    }
    private void Duplicate()
    {
        var id = Box(200, "new-fighter"); var text = Box(200, "New");
        using var prompt = Prompt("Duplicate fighter", ("Fighter ID", id), ("Name (7 letters)", text));
        if (ShowTool(prompt) != DialogResult.OK) return;
        if (!PcModFiles.ValidId(id.Text) || cast.Any(c => c.Id == id.Text)) throw new InvalidOperationException("Choose a unique fighter ID.");
        CaptureRows(); cast.Add(Actor with { Id = id.Text, Name = text.Text });
        select.Items.Add(id.Text); select.SelectedItem = id.Text; Record();
    }
    private void Assign()
    {
        if (ranks.CurrentRow == null && ranks.Rows.Count == 1) ranks.CurrentCell = ranks.Rows[0].Cells[0];
        if (ranks.CurrentRow is not { } row) throw new InvalidOperationException("Select a level to assign its moves.");
        FinishCell(ranks);
        var primary = Pick(220, moves.Select(m => m.Id).ToArray()); primary.SelectedItem = row.Cells[6].Value;
        var extra = new CheckedListBox { Height = 154, CheckOnClick = true, BackColor = Surface, ForeColor = TextColor, BorderStyle = BorderStyle.None };
        var chosen = Extra(row);
        foreach (var m in moves) extra.Items.Add(m.Id, chosen.Contains(m.Id));
        using var prompt = Prompt("Level attacks", ("Primary", primary), ("Other moves", extra));
        if (ShowTool(prompt) != DialogResult.OK) return;
        Batch(() =>
        {
            row.Cells[6].Value = primary.Text;
            row.Cells[7].Value = string.Join(", ", extra.CheckedItems.Cast<string>().Where(x => x != primary.Text));
        });
    }
    private void Level(bool add)
    {
        if (ranks.CurrentRow is not { } row) return;
        FinishCell(ranks);
        if (add)
        {
            var values = row.Cells.Cast<DataGridViewCell>().Select(c => c.Value).ToArray();
            values[0] = ranks.Rows.Cast<DataGridViewRow>().Max(r => ReadInt(r, 0)) + 1;
            ranks.CurrentCell = ranks.Rows[ranks.Rows.Add(values)].Cells[0];
        }
        else if (ranks.Rows.Count > 1) ranks.Rows.Remove(row);
        Record();
    }
    private static int ReadInt(DataGridViewRow row, int i) => int.TryParse(row.Cells[i].Value?.ToString(), out var n) ? n :
        throw new InvalidDataException("Enter a number in " + row.Cells[i].OwningColumn!.Name + ", row " + (row.Index + 1) + ".");
    private static string[] Extra(DataGridViewRow row) => (row.Cells[7].Value?.ToString() ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    private void CaptureRows()
    {
        FinishCell(ranks);
        var levels = ranks.Rows.Cast<DataGridViewRow>().Select(r => new PcModRank(ReadInt(r, 0), ReadInt(r, 1), ReadInt(r, 2), ReadInt(r, 3),
            ReadInt(r, 4), ReadInt(r, 5), r.Cells[6].Value?.ToString() ?? "", Extra(r))).ToArray();
        cast[current] = Actor with { Name = name.Text, Ai = ai.Text, Favorite = (int)favorite.Value, Levels = levels };
    }
    internal override void SaveChanges(bool validateOnly = false)
    {
        CaptureRows();
        Record();
        library.SaveFile(root, file, cast.ToArray(), validateOnly);
        if (!validateOnly) { history?.Saved(); Notify(); }
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing) { sheet?.Dispose(); face?.Dispose(); }
        base.Dispose(disposing);
    }
}
