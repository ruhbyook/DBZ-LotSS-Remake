using System.Drawing;
using System.Drawing.Imaging;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace DbzLotss.RemakePc;

internal sealed partial class PcModStudio
{
    private string? automationPlaytest;
    private readonly Dictionary<Control, int> automationIds = [];
    private int nextControl;
    private Form Front => Application.OpenForms.Cast<Form>().LastOrDefault(f => f.Visible) ?? this;

    internal void RunAutomation()
    {
        library.EnableHistory = true;
        library.HistoryFolder = Path.Combine(Worker.Root, "history");
        PrepareStart();
        ShowInTaskbar = false;
        Opacity = 0;
        WindowState = FormWindowState.Normal;
        ClientSize = new(1366, 720);
        Shown += (_, _) => Task.Run(() =>
        {
            foreach (var request in Worker.Requests.GetConsumingEnumerable())
                BeginInvoke(new Action(() => Dispatch(request)));
        });
        Application.Run(this);
    }

    private void Dispatch(JsonElement request)
    {
        bool answered = false;
        void Reply()
        {
            if (answered) return;
            answered = true;
            Worker.Send(Summary());
            automationPlaytest = null;
        }
        try
        {
            var form = Front;
            var cmd = request.GetProperty("cmd").GetString();
            if (cmd == "capture")
            {
                form.Refresh();
                using var bitmap = new Bitmap(form.Width, form.Height);
                form.DrawToBitmap(bitmap, new Rectangle(Point.Empty, form.Size));
                using var stream = new MemoryStream();
                bitmap.Save(stream, ImageFormat.Png);
                Worker.Send(new { png = stream.ToArray() });
                return;
            }
            if (cmd == "state") { Worker.Send(Summary()); return; }
            if (cmd == "controls")
            {
                foreach (var dead in automationIds.Keys.Where(c => c.IsDisposed).ToList()) automationIds.Remove(dead);
                Worker.Send(new { view = Summary(), controls = Interactive(form).Select(Describe).ToArray() });
                return;
            }
            // ShowDialog pumps its own message loop. It must remain interactive
            // while the click that opened the dialog is still on the stack.
            BeginInvoke(new Action(() => { if (!answered && Front != form) Reply(); }));
            if (cmd == "control")
            {
                int id = request.GetProperty("id").GetInt32();
                var control = Interactive(form).SingleOrDefault(c => automationIds.GetValueOrDefault(c) == id)
                    ?? throw new ArgumentException("Control not on active form. Inspect controls again.");
                if (!control.Enabled) throw new InvalidOperationException("Control is disabled.");
                Operate(control, request.GetProperty("value").GetString()!);
            }
            else
            {
                if (form != this) throw new InvalidOperationException("Finish the open dialog first.");
                switch (cmd)
                {
                    case "resize":
                        ClientSize = new(Math.Clamp(request.GetProperty("width").GetInt32(), 1014, 2560),
                            Math.Clamp(request.GetProperty("height").GetInt32(), 640, 1440));
                        break;
                    case "open":
                        if (selected == null || start != null) throw new InvalidOperationException("Open a project first.");
                        string tab = request.GetProperty("tab").GetString()!;
                        if (page?.Dirty == true && section != tab) throw new InvalidOperationException("Save or undo before switching pages.");
                        if (tab is "Characters" or "Attacks" && package?.Manifest.Characters == null)
                            throw new InvalidOperationException("This template has no custom fighters. Try The Last Relay.");
                        OpenPage(tab, request.GetProperty("target").GetString()!);
                        break;
                    case "trial" when page is PcMapEditor trialMap && start == null:
                        var trial = trialMap.MakeTrial(request);
                        if (!play.Enabled) throw new InvalidOperationException("Playtest unavailable.");
                        Play();
                        Worker.Send(new { trial, project = automationPlaytest });
                        answered = true;
                        automationPlaytest = null;
                        return;
                    case "map" when page is PcMapEditor map:
                        map.AutomationTile(request);
                        break;
                    case "action" when page != null && start == null:
                        switch (request.GetProperty("action").GetString())
                        {
                            case "save": SavePage(); break;
                            case "export":
                                if (page.Dirty) throw new InvalidOperationException("Save before exporting.");
                                var dest = Path.Combine(Worker.Root, selected!.Folder + ".zip");
                                library.Export(Root, dest, overwrite: true);
                                var fresh = new PcModLibrary(Path.Combine(Worker.Root, "install-" + Guid.NewGuid().ToString("N")), content.CampaignData);
                                var copy = fresh.DirectoryFor(fresh.Install(dest));
                                if (fresh.Validate(copy).Revision != library.Validate(Root).Revision)
                                    throw new InvalidDataException("Reinstalled ZIP differs from the original.");
                                status.Text = "Exported and verified " + Path.GetFileName(dest);
                                break;
                            case "check": Check(); break;
                            case "playtest":
                                if (!play.Enabled) throw new InvalidOperationException("Playtest unavailable.");
                                Play(); break;
                            case "undo" or "redo":
                                var msg = new Message();
                                if (!ProcessCmdKey(ref msg, Keys.Control | (request.GetProperty("action").GetString() == "undo" ? Keys.Z : Keys.Y)))
                                    throw new InvalidOperationException("Shortcut not handled.");
                                break;
                            default: throw new ArgumentException("Unknown action.");
                        }
                        break;
                    default: throw new InvalidOperationException("Action unavailable on current page.");
                }
            }
            if (form != this && form.DialogResult != DialogResult.None)
            {
                // Let the modal loop unwind so Apply returns the edited document.
                var completion = new Timer { Interval = 20 };
                completion.Tick += (_, _) =>
                {
                    completion.Dispose();
                    Reply();
                };
                completion.Start();
            }
            else if (!answered) Reply();
        }
        catch (Exception e) { if (!answered) { answered = true; Worker.Fail(e); } else Console.Error.WriteLine(e); }
    }

    private object Summary() => new {
        project = selected?.Folder, editor = start == null ? section : "New project",
        dirty = page?.Dirty ?? false, status = status.Text, form = Front.Text,
        dialog = Front != this, Front.Width, Front.Height, playtest = automationPlaytest,
        map = start == null && page is PcMapEditor map ? map.AutomationInfo() : null
    };

    private static IEnumerable<Control> Interactive(Control parent)
    {
        foreach (Control c in parent.Controls)
        {
            if (!c.Visible) continue;
            if (c is Button or TextBox or CheckBox or ListBox or ComboBox or NumericUpDown or DataGridView)
                yield return c;
            else foreach (var nested in Interactive(c)) yield return nested;
        }
    }

    private object Describe(Control c)
    {
        if (!automationIds.TryGetValue(c, out int id)) automationIds.Add(c, id = ++nextControl);
        var bounds = Front.RectangleToClient(c.RectangleToScreen(c.ClientRectangle));
        var options = c is ListControl list ? Enumerable.Range(0, c is ListBox l ? l.Items.Count : ((ComboBox)c).Items.Count)
            .Take(128).Select(i => list.GetItemText(c is ListBox box ? box.Items[i] : ((ComboBox)c).Items[i])).ToArray() : null;
        var grid = c as DataGridView;
        return new { id, type = c.GetType().Name, label = c.AccessibleName ?? c.Parent?.AccessibleName,
            text = c.Text[..Math.Min(c.Text.Length, 200)].Trim(), c.Enabled, bounds.X, bounds.Y,
            options, selectedIndex = (c as ListControl)?.SelectedIndex, check = (c as CheckBox)?.Checked,
            columns = grid?.Columns.Cast<DataGridViewColumn>().Select(col => col.HeaderText), rows = grid?.RowCount,
            canClick = c is Button && Allowed(c.Text.Trim()) };
    }

    // Only application-local operations. Do not send clicks to native dialogs,
    // shell launchers, external files or arbitrary window handles.
    private static bool Allowed(string text) => text is "Create project" or "Open project" or "Open"
        or "Edit step" or "Edit event" or "Edit NPC" or "Edit line" or "+ Step"
        or "Confirm" or "Team / ending" or "Team / ending *" or "Rewards" or "Rewards *"
        or "Apply step" or "Apply" or "OK" or "Cancel" or "Close" or "Next" or "Previous"
        or "Undo" or "Redo" or "Save" or "Check" or "Hide panel" or "Show panel";

    private void Operate(Control control, string value)
    {
        switch (control)
        {
            case Button button when Allowed(button.Text.Trim()):
                button.PerformClick(); break;
            case TextBox text when !text.ReadOnly && value.Length <= text.MaxLength:
                text.Text = value; break;
            case NumericUpDown number: number.Value = int.Parse(value); break;
            case CheckBox toggle: toggle.Checked = bool.Parse(value); break;
            case ListControl list:
                int index = int.Parse(value);
                if (index < 0) throw new ArgumentException("Use a zero-based option index.");
                if (list.Parent == projects && page?.Dirty == true) throw new InvalidOperationException("Save the project before switching.");
                list.SelectedIndex = index;
                if (list.Parent is StudioPicker picker) picker.CommitAutomationSelection();
                break;
            case DataGridView grid:
                var parts = value.Split(',', 3);
                var cell = grid[int.Parse(parts[1]), int.Parse(parts[0])];
                if (cell.ReadOnly) throw new InvalidOperationException("Read-only cell.");
                grid.CurrentCell = cell;
                cell.Value = Convert.ChangeType(parts[2], cell.ValueType ?? typeof(string));
                grid.EndEdit(); break;
            default: throw new InvalidOperationException("Unsupported or restricted control.");
        }
    }
}

internal sealed partial class PcMapEditor
{
    internal object AutomationInfo() => new { map = maps.Text, columns = Columns, rows = Rows, mode = mode.Text,
        EventId, brush, paletteCount = tiles.Count, sampleTiles = tiles.Take(24), events = story.Field.Where(OnMap).Take(50).Select(e => e.Id),
        steps = CurrentEvent?.Steps.Select((s, i) => new { index = i, s.Encounter, s.Opponent, boss = s.Boss != null }) };

    internal DbzLotss.RemakeRuntime.PcModTrial MakeTrial(JsonElement request)
    {
        var ev = CurrentEvent ?? throw new InvalidOperationException("Select a field event in Maps.");
        int step = request.GetProperty("step").GetInt32();
        bool battle = request.GetProperty("battle").GetBoolean();
        int level = request.GetProperty("level").GetInt32();
        var flags = request.GetProperty("flags").EnumerateArray().Select(f => f.GetString()!).ToArray();
        if (level is < 1 or > 48 || step < 0 || step >= ev.Steps.Length)
            throw new ArgumentException("Choose a valid event step and level.");
        var row = ev.Steps[step];
        if (battle && row.Encounter == null && row.Opponent == null && row.Boss == null)
            throw new ArgumentException("This step does not contain a battle.");
        var origin = TrialOrigin(true);
        return new(Field?.Id ?? content.CampaignData.InitialSpawn.Map, Door, ev.Location, origin.X, origin.Y, ev.Id, step,
            battle, [new(0, 0, level), new(1, 2, level)], flags, [], 0);
    }

    internal void AutomationTile(JsonElement request)
    {
        int col = request.GetProperty("column").GetInt32(), row = request.GetProperty("row").GetInt32();
        if (col < 0 || col >= Columns || row < 0 || row >= Rows) throw new ArgumentException("Outside map.");
        int index = request.GetProperty("palette").GetInt32();
        if (index >= tiles.Count || index < -2) throw new ArgumentException("Unknown palette index.");
        if (index == -2 && mode.SelectedIndex is not (0 or 1 or 2 or 3 or 4 or 5 or 6))
            throw new InvalidOperationException("Choose Select, Paint, Block, Walkable, Start, Add event or Move event.");
        if (index >= 0) SetBrush(tiles[index]);
        CenterOn(col * 16 + 8, row * 16 + 8);
        var point = Origin;
        previous = -1;
        stroke = false;
        draggingZone = false;
        PaintAt(new MouseEventArgs(index == -1 ? MouseButtons.Right : MouseButtons.Left, 1,
            point.X + col * Unit + Unit / 2, point.Y + row * Unit + Unit / 2, 0));
    }
}
