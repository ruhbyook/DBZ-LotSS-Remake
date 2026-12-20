using System.Drawing;
using System.Text.Json;
using static DbzLotss.RemakePc.StudioUi;
using System.Windows.Forms;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakePc;

internal sealed partial class PcAttackEditor : StudioPage
{
    private readonly DataGridView grid = new()
    {
        Dock = DockStyle.Fill,
        RowHeadersVisible = false,
        BackgroundColor = Color.FromArgb(29, 43, 44),
        ForeColor = Color.Black,
        AllowUserToAddRows = false,
        AllowUserToDeleteRows = false,
        MultiSelect = false,
        SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
    };
    private readonly TextBox label = Box(145);
    private readonly NumericUpDown damage = Number(1, 500, 100), ki = Number(0, 999, 0);
    private readonly StudioPreview canvas = new() { Dock = DockStyle.Top, Height = 275, SizeMode = PictureBoxSizeMode.Zoom };
    private readonly TrackBar time = new() { Dock = DockStyle.Top, TickStyle = TickStyle.None, Height = 32 };
    private readonly System.Windows.Forms.Timer timer = new() { Interval = 16 };
    private readonly StudioPicker selector = Pick(155);
    private readonly PcModLibrary library;
    private readonly PcModCharacter[] cast;
    private readonly HashSet<string> heroes;
    private PcModAnimation[] moves;
    private readonly string root, file;
    private readonly PcContent content;
    private PcModPreview? preview;
    private int current = -1, batch, drag;
    private bool switching;
    private EditHistory<Draft>? history;

    // The shown move lives in the fields and key table. Key compares every
    // move as text, so choosing another move does not count as an edit.
    private sealed record Draft(string Key, PcModAnimation[] Moves, int Current, string Label, decimal Damage, decimal Ki, object?[][] Rows);
    private sealed record Entry(string Id, string Name, decimal Damage, decimal Ki, string?[][] Rows);

    internal PcAttackEditor(string root, PcModLibrary library, PcModPackage plan, PcContent content)
    {
        StyleGrid(grid);
        label.MaxLength = 16;
        label.PlaceholderText = "Optional";
        this.library = library;
        this.root = root;
        this.content = content;
        if (plan.Manifest.Animations == null || plan.Manifest.Characters == null)
            throw new InvalidDataException("This mod needs animations and characters. Try The Signal.");
        heroes = PcModFiles.Read<PcModStory>(root, plan.Manifest.Story!).Heroes
            .Select(h => h.Fighter).OfType<string>().ToHashSet();
        file = plan.Manifest.Animations;
        moves = PcModFiles.Read<PcModAnimation[]>(root, file);
        cast = PcModFiles.Read<PcModCharacter[]>(root, plan.Manifest.Characters);
        foreach (var column in new[] { "Pose", "Frames", "X", "Y", "Shake", "Sound", "Impact", "Shot", "From X", "From Y", "To X", "To Y", "Trail" })
        {
            DataGridViewColumn c = column switch
            {
                "Impact" => new DataGridViewCheckBoxColumn(),
                "Trail" or "Pose" or "Sound" or "Shot" => new DataGridViewComboBoxColumn
                {
                    FlatStyle=FlatStyle.Flat, DisplayStyle=DataGridViewComboBoxDisplayStyle.DropDownButton,
                    DropDownWidth=165
                },
                _ => new DataGridViewTextBoxColumn()
            };
            c.Name = c.HeaderText = column;
            c.SortMode = DataGridViewColumnSortMode.NotSortable;
            c.FillWeight = column is "Trail" or "Pose" or "Sound" or "Shot" ? 140 : 85;
            c.MinimumWidth = S(column switch
            {
                "X" or "Y" => 40,
                "To X" or "To Y" => 50,
                "Trail" or "Pose" or "Sound" or "Shot" => 76,
                _ => 67
            });
            if (column == "Trail") c.ToolTipText = "Optional beam. Repeats a pose from the fighter to the shot. Use a centered 32 px segment.";
            grid.Columns.Add(c);
        }
        var placement=Pick(130,"Fighter","Shot start","Shot end");
        void Place(MouseEventArgs e)
        {
            if(e.Button!=MouseButtons.Left || grid.CurrentRow is not {} row || preview==null)return;
            double scale=Math.Min(canvas.ClientSize.Width/256d,canvas.ClientSize.Height/167d);
            if(scale<=0)return;
            int x=(int)((e.X-(canvas.ClientSize.Width-256*scale)/2)/scale);
            int y=(int)((e.Y-(canvas.ClientSize.Height-167*scale)/2)/scale);
            if(x<0 || y<0 || x>255 || y>166)return;
            FinishCell(grid);timer.Stop();
            int col=placement.SelectedIndex switch{1=>8,2=>10,_=>2};
            if(col>2 && string.IsNullOrWhiteSpace(row.Cells[7].Value?.ToString()))
            {Status.Text="Pick a projectile pose in Shot, then place its start and end.";return;}
            if(preview.FromLeft)x=255-x;
            // One drag is one undo step.
            Batch(()=>{
                row.Cells[col].Value=Math.Clamp(x,8,247);row.Cells[col+1].Value=Math.Clamp(y,8,159);
                if(col>2)for(int c=8;c<=11;c++)row.Cells[c].Value??=row.Cells[col+c%2].Value;
            },"place"+drag);
            CaptureKeys();
            preview.Refresh(moves[current]);
            var keys=moves[current].Keys;
            time.Maximum=preview.Frames-1;
            int at=keys.Take(row.Index+1).Sum(k=>k.Frames)-(col==8?keys[row.Index].Frames:1);
            if(time.Value==at)DrawFrame();else time.Value=at;
            Status.Text=$"Key {row.Index+1}    /    {placement.Text}   ({row.Cells[col].Value}, {row.Cells[col+1].Value})";
        }
        canvas.Cursor=Cursors.Cross;
        canvas.MouseDown+=(_,e)=>{drag++;Guard(()=>Place(e));};
        canvas.MouseMove+=(_,e)=>{if(e.Button==MouseButtons.Left)Guard(()=>Place(e));};
        Controls.Add(grid);
        Controls.Add(Bar(Tool("Duplicate key", () => Change(0)), Tool("Remove", () => Change(2)),
            Tool("Up", () => Change(-1)), Tool("Down", () => Change(1)),
            Tool("Play", () => { Build(); timer.Start(); }), Tool("Pause", timer.Stop),
            Tool("Copy move", CopyMove),Note("Drag to place"),placement));
        Controls.Add(time);
        Controls.Add(canvas);
        Controls.Add(Bar([Note("Move"), selector, Note("Name"), label, Note("Damage %"), damage, Note("KI"), ki, HistoryTools()]));
        time.ValueChanged += (_, _) => DrawFrame();
        timer.Tick += (_, _) => time.Value = (time.Value + 1) % (time.Maximum + 1);
        selector.Items.AddRange(moves.Select(m => (object)m.Id).ToArray());
        selector.SelectedIndexChanged += (_, _) => Guard(Switch);
        selector.SelectedIndex = 0;
        history = new(Snapshot(), (a, b) => a.Key == b.Key);
        grid.CellValueChanged += (_, e) =>
        {
            if(switching || e.RowIndex<0)return;
            if(e.ColumnIndex!=7){Record();return;}
            // A new or cleared shot fills its coordinates in the same undo step.
            var cells=grid.Rows[e.RowIndex].Cells;
            Batch(()=>{
                bool clear=string.IsNullOrWhiteSpace(cells[7].Value?.ToString());
                if(clear)cells[12].Value=null;
                for(int i=8;i<=11;i++)
                    cells[i].Value=clear ? null : cells[i].Value ?? (i==10 ? 60 : cells[2+i%2].Value);
            });
        };
        grid.CurrentCellDirtyStateChanged+=(_,_)=>{
            if(!switching && grid.IsCurrentCellDirty && grid.CurrentCell is DataGridViewComboBoxCell)
                grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
        };
        grid.CurrentCellDirtyStateChanged += (_, _) => { if (!switching) Notify(); };
        label.TextChanged += (_, _) => Record("name");
        damage.TextChanged += (_, _) => { if (!switching) Notify(); };
        ki.TextChanged += (_, _) => { if (!switching) Notify(); };
        damage.ValueChanged += (_, _) => Record("damage");
        ki.ValueChanged += (_, _) => Record("ki");
        Resize += (_, _) => canvas.Height = Math.Clamp(Height / 2 - S(canvas, 48), S(canvas, 125), S(canvas, 380));
    }
    internal override bool Dirty => history?.Dirty == true || grid.IsCurrentCellDirty || Typing(damage) || Typing(ki);
    internal override bool CanUndo => history?.CanUndo == true;
    internal override bool CanRedo => history?.CanRedo == true;
    internal override void Navigate(string id) => selector.SelectedItem = id;
    private void CopyMove()
    {
        var id = Box(180, "new-move");
        using var prompt = Prompt("Duplicate move", ("New move ID", id));
        if (ShowTool(prompt) != DialogResult.OK) return;
        if (!PcModFiles.ValidId(id.Text) || moves.Any(x => x.Id == id.Text)) throw new InvalidDataException("Choose a unique move ID.");
        CaptureKeys();
        moves = [.. moves, moves[current] with { Id = id.Text }];
        selector.Items.Add(id.Text);
        selector.SelectedItem = id.Text;
        Record();
    }
    private void Record(string? merge = null)
    {
        if (switching || batch > 0 || history == null) return;
        if (history.Record(Snapshot(), merge))
        {
            timer.Stop();
            Status.Text = "Unsaved edits. Ctrl+Z undoes. Play to refresh the preview. Choose a Shot, then drag its start and end on the preview.";
        }
        Notify();
    }
    // Several cell changes from one command are one undo step.
    private void Batch(Action change, string? merge = null)
    {
        batch++;
        try { change(); }
        finally { if (--batch == 0) Record(merge); }
    }
    private static object?[] Row(PcModKey k) => [k.Pose, k.Frames, k.X, k.Y, k.Shake, k.Sound, k.Impact, k.Projectile?.Pose,
        k.Projectile?.X, k.Projectile?.Y, k.Projectile?.ToX, k.Projectile?.ToY, k.Projectile?.Trail];
    private Draft Snapshot()
    {
        decimal power = damage.Value, cost = ki.Value;
        var rows = Cells(grid);
        var entries = moves.Select((m, i) => i == current
            ? new Entry(m.Id, label.Text.Trim(), power, cost, CellText(rows))
            : new Entry(m.Id, m.Name ?? "", m.DamagePercent, m.KiCost, CellText(m.Keys.Select(Row))));
        return new(JsonSerializer.Serialize(entries), moves.ToArray(), current, label.Text, power, cost, rows);
    }
    internal override void Undo(bool redo)
    {
        if (history == null) return;
        // Commit a half-typed cell or number first, so undo reverts it.
        FinishCell(grid);
        _ = damage.Value; _ = ki.Value;
        Record();
        if (history.Step(redo) is { } draft) Restore(draft);
        Notify();
    }
    private void Restore(Draft draft)
    {
        timer.Stop();
        switching = true;
        try
        {
            moves = draft.Moves.ToArray();
            var ids = moves.Select(m => m.Id).ToArray();
            if (!selector.Items.Cast<object>().Select(x => x.ToString()).SequenceEqual(ids))
            {
                selector.Items.Clear(); selector.Items.AddRange(ids);
            }
            current = draft.Current; selector.SelectedIndex = current;
            label.Text = draft.Label; damage.Value = draft.Damage; ki.Value = draft.Ki;
            ShowKeys(moves[current], draft.Rows);
        }
        finally { switching = false; }
        try { Build(); }
        catch (InvalidDataException e) { Status.Text = e.Message; }
    }
    private void ShowKeys(PcModAnimation move, object?[][] rows)
    {
        grid.Rows.Clear();
        var users=cast.Where(c=>c.Levels.Any(l=>l.Attack==move.Id || l.OtherAttacks?.Contains(move.Id)==true)).ToArray();
        var poses=PreviewActor(move).Poses.Where(p=>users.All(c=>c.Poses.Contains(p))).ToArray();
        // Keep values already in the table selectable, as the move's own poses are.
        void Choices(int column,IEnumerable<string> options)
        {
            var cell=(DataGridViewComboBoxColumn)grid.Columns[column];
            cell.Items.Clear();
            cell.Items.AddRange(options.Concat(rows.Select(r=>r[column] as string).OfType<string>()).Distinct().Cast<object>().ToArray());
        }
        Choices(0,poses);
        Choices(5,["","click","hit","pulse"]);
        Choices(7,["",..poses]);
        Choices(12,["",..poses]);
        foreach (var row in rows) grid.Rows.Add(row);
    }
    private void Switch()
    {
        if (switching) return;
        switching = true;
        try
        {
            if (current >= 0) CaptureKeys();
            current = selector.SelectedIndex;
            var move = moves[current];
            label.Text = move.Name ?? "";
            damage.Value = move.DamagePercent;
            ki.Value = move.KiCost;
            ShowKeys(move, move.Keys.Select(Row).ToArray());
            Build();
        }
        catch { selector.SelectedIndex = current; throw; }
        finally { switching = false; }
        // Usually only the view changes. A move made by Copy move is a step.
        Record();
    }
    internal void Change(int step)
    {
        if (grid.CurrentRow is not { } row) return;
        FinishCell(grid);
        int i = row.Index;
        if (step == 2 && grid.Rows.Count == 1 || step != 2 && (uint)(i + step) >= grid.Rows.Count) return;
        var values = row.Cells.Cast<DataGridViewCell>().Select(c => c.Value).ToArray();
        if (step != 0) grid.Rows.RemoveAt(i);
        int target = step == 2 ? Math.Min(i, grid.Rows.Count - 1) : step == 0 ? i + 1 : i + step;
        if (step != 2) grid.Rows.Insert(target, values);
        grid.CurrentCell = grid.Rows[target].Cells[0];
        Record();
    }
    private void CaptureKeys()
    {
        FinishCell(grid);
        var keys = grid.Rows.Cast<DataGridViewRow>().Select(r =>
        {
            string? Str(int i) => r.Cells[i].Value?.ToString()?.Trim() is { Length: > 0 } s ? s : null;
            int N(int i) => int.TryParse(Str(i), out int n) ? n :
                throw new InvalidDataException($"Key {r.Index + 1} needs a number in {grid.Columns[i].Name}.");
            return new PcModKey(Str(0) ?? "", N(1), N(2), N(3), N(4), Str(5),
                Str(7) is { } shot ? new(shot, N(8), N(9), N(10), N(11)) { Trail = Str(12) } : null, r.Cells[6].Value is true);
        }).ToArray();
        moves[current] = new(moves[current].Id, keys, string.IsNullOrWhiteSpace(label.Text) ? null : label.Text.Trim(), (int)damage.Value, (int)ki.Value);
    }
    // A copied move has no owner yet. Preview it on a sheet with all its poses.
    private PcModCharacter PreviewActor(PcModAnimation move)
    {
        bool Owns(PcModCharacter c) => c.Levels.Any(l => l.Attack == move.Id || l.OtherAttacks?.Contains(move.Id) == true);
        return cast.FirstOrDefault(Owns) ?? cast.FirstOrDefault(c => move.Keys.All(k =>
            c.Poses.Contains(k.Pose) && (k.Projectile is not { } shot ||
            c.Poses.Contains(shot.Pose) && (shot.Trail == null || c.Poses.Contains(shot.Trail))))) ?? cast[0];
    }
    private void Build()
    {
        timer.Stop();
        CaptureKeys();
        var move = moves[current];
        var actor = PreviewActor(move);
        preview = null;
        canvas.Image?.Dispose(); canvas.Image = null;
        preview = new(root, actor, move, PcModTools.ReadPng, heroes.Contains(actor.Id));
        time.Maximum = preview.Frames - 1;
        time.Value = 0;
        DrawFrame();
        Status.Text = $"{actor.Name}   /   {preview.Frames} frames   /   Poses: {string.Join(", ", actor.Poses)}";
    }
    private void DrawFrame()
    {
        if (preview == null) return;
        var previous = canvas.Image;
        canvas.Image = BitmapOf(preview.Render(content, time.Value), 256, 167);
        previous?.Dispose();
    }
    internal override void SaveChanges(bool validateOnly = false)
    {
        Build();
        Record();
        library.SaveMoves(root, file, moves, validateOnly);
        if (validateOnly) return;
        history?.Saved(); Notify();
        Status.Text = "Saved. Assign moves in Characters and press F5 to test.";
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing) { timer.Dispose(); canvas.Image?.Dispose(); }
        base.Dispose(disposing);
    }
}
