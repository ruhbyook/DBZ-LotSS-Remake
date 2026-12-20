using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace DbzLotss.RemakePc;

internal static class StudioUi
{
    // Studio layouts are written in 96-DPI pixels. Factor converts them for the
    // display; it is read once, after startup has chosen the DPI mode.
    internal static readonly float Factor = ReadFactor();
    internal static readonly Color Ink = Color.FromArgb(13, 20, 32), Panel = Color.FromArgb(23, 34, 51),
        Surface = Color.FromArgb(33, 48, 69), Edge = Color.FromArgb(53, 71, 95), TextColor = Color.FromArgb(234, 241, 251),
        Muted = Color.FromArgb(164, 184, 210), Blue = Color.FromArgb(16, 102, 209), Cyan = Color.FromArgb(104, 195, 255),
        Green = Color.FromArgb(33, 138, 99), Gold = Color.FromArgb(255, 185, 69);
    internal static readonly Font Body = new("Segoe UI", S(13f), GraphicsUnit.Pixel),
        Strong = new("Segoe UI", S(13f), FontStyle.Bold, GraphicsUnit.Pixel),
        Small = new("Segoe UI", S(12f), GraphicsUnit.Pixel), Symbol = new("Segoe MDL2 Assets", S(15f), GraphicsUnit.Pixel);
    private static readonly ConditionalWeakTable<Control, object> fitted = new();
    static StudioUi() { }

    private static float ReadFactor()
    {
        // LOTSS_STUDIO_SCALE overrides the display, e.g. 1.5 for a larger Studio or a headless check.
        if (float.TryParse(Environment.GetEnvironmentVariable("LOTSS_STUDIO_SCALE"), NumberStyles.Float,
            CultureInfo.InvariantCulture, out float chosen) && chosen > 0) return Math.Clamp(chosen, 1f, 4f);
        using var screen = Graphics.FromHwnd(IntPtr.Zero);
        return Math.Clamp(screen.DpiX / 96f, 1f, 4f);
    }
    internal static int S(int value) => (int)MathF.Round(value * Factor);
    internal static float S(float value) => value * Factor;
    internal static Size S(Size size) => new(S(size.Width), S(size.Height));
    internal static Padding S(Padding padding) => new(S(padding.Left), S(padding.Top), S(padding.Right), S(padding.Bottom));
    /// <summary>A bound for a control set while it runs: Fit scales controls that it has not reached yet.</summary>
    internal static int S(Control target, int value) => fitted.TryGetValue(target, out _) ? S(value) : value;

    // Scale a control tree built in 96-DPI pixels once, including controls added
    // to it later. Values that are not bounds (item heights, painting) use S().
    internal static T Fit<T>(T root) where T : Control
    {
        StudioTheme.Attach(root);
        if (Factor != 1f) FitTree(root);
        return root;
    }
    private static void FitTree(Control control)
    {
        if (fitted.TryGetValue(control, out _)) return;
        fitted.Add(control, Factor);
        // These lay out their own child controls.
        bool owner = control is not (UpDownBase or DataGridView or ToolStrip or PropertyGrid);
        control.SuspendLayout();
        if (control is Form form) FitWindow(form);
        else FitBounds(control);
        if (owner)
        {
            foreach (Control child in control.Controls) FitTree(child);
            control.ControlAdded += (_, e) => { if (e.Control != null) FitTree(e.Control); };
        }
        control.ResumeLayout(true);
    }
    private static void FitBounds(Control control)
    {
        var bounds = control.Bounds;
        if (!control.MaximumSize.IsEmpty) control.MaximumSize = S(control.MaximumSize);
        if (!control.MinimumSize.IsEmpty) control.MinimumSize = S(control.MinimumSize);
        control.Padding = S(control.Padding);
        control.Margin = S(control.Margin);
        control.Bounds = control.Dock switch
        {
            DockStyle.Fill => bounds,
            DockStyle.Top or DockStyle.Bottom => bounds with { Height = S(bounds.Height) },
            DockStyle.Left or DockStyle.Right => bounds with { Width = S(bounds.Width) },
            _ => new(S(bounds.X), S(bounds.Y), S(bounds.Width), S(bounds.Height))
        };
    }
    private static void FitWindow(Form form)
    {
        var area = Screen.FromPoint(Cursor.Position).WorkingArea;
        // Read the size first: a larger minimum grows the window immediately.
        var inside = form.ClientSize;
        if (form.AutoScroll && form.VerticalScroll.Visible) inside.Width += SystemInformation.VerticalScrollBarWidth;
        if (form.AutoScroll && form.HorizontalScroll.Visible) inside.Height += SystemInformation.HorizontalScrollBarHeight;
        var frame = form.Size - inside;
        var client = S(inside);
        if (!form.MaximumSize.IsEmpty) form.MaximumSize = S(form.MaximumSize);
        if (!form.MinimumSize.IsEmpty)
            form.MinimumSize = new(Math.Min(S(form.MinimumSize.Width), area.Width), Math.Min(S(form.MinimumSize.Height), area.Height));
        form.Padding = S(form.Padding);
        form.ClientSize = new(Math.Min(client.Width, area.Width - frame.Width), Math.Min(client.Height, area.Height - frame.Height));
    }
    /// <summary>Screen work area in 96-DPI pixels, for sizing windows before Fit.</summary>
    internal static Size LogicalArea(Rectangle area) => new((int)(area.Width / Factor), (int)(area.Height / Factor));

    internal static void Guard(Control owner, Action action)
    {
        try { action(); }
        catch (Exception ex) when (ex is IOException or InvalidDataException or ArgumentException or
            InvalidOperationException or UnauthorizedAccessException or System.Text.Json.JsonException or
            System.ComponentModel.Win32Exception or NotSupportedException or ExternalException or OverflowException)
        {
#if LOTSS_MCP
            throw;
#else
            if (owner.FindForm()?.Visible != true) throw;
            MessageBox.Show(owner, ex.Message, "LotSS Studio", MessageBoxButtons.OK, MessageBoxIcon.Warning);
#endif
        }
    }

    internal static Button Tool(string label, Action action, Color? color = null, string? icon = null)
    {
        var b = new StudioButton
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Text = label,
            Font = Body,
            MinimumSize = new(30, 30),
            Padding = new(7, 1, 7, 1),
            Margin = new(2),
            FlatStyle = FlatStyle.Flat,
            BackColor = color ?? Surface,
            ForeColor = TextColor,
            Cursor = Cursors.Hand,
            UseVisualStyleBackColor = false
        };
        if (icon != null)
        {
            b.Image = Glyph(icon, TextColor);
            b.TextImageRelation = TextImageRelation.ImageBeforeText;
            b.Text = " " + label;
            b.Disposed += (_, _) => b.Image?.Dispose();
        }
        b.FlatAppearance.BorderSize = 0;
        b.FlatAppearance.MouseOverBackColor = color == Blue ? Color.RoyalBlue : Edge;
        b.Click += (_, _) => Guard(b, action);
        return b;
    }

    internal static Bitmap Glyph(string icon, Color color)
    {
        var image = new Bitmap(S(20), S(20));
        using var g = Graphics.FromImage(image);
        using var b = new SolidBrush(color);
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        g.DrawString(icon, Symbol, b, 0, S(2f));
        return image;
    }
    internal static Label Note(string text) => new()
    {
        AutoSize = true,
        Text = text,
        Margin = new(5, 8, 4, 4),
        ForeColor = Muted,
        Font = Body,
        UseMnemonic = false
    };
    internal static Label Heading(string text) => new()
    {
        Text = text,
        Font = Strong,
        Height = 34,
        Dock = DockStyle.Top,
        ForeColor = TextColor,
        BackColor = Surface,
        Padding = new(11, 0, 0, 0),
        TextAlign = ContentAlignment.MiddleLeft,
        AutoEllipsis = true,
        UseMnemonic = false
    };
    internal static Button MenuButton(string title, params (string Name, Action Run)[] commands)
    {
        var menu = new ContextMenuStrip { ShowImageMargin=false, Font=Body };
        Button button = null!;
        button = Tool(title+"  ▾", () => menu.Show(button, 0, button.Height));
        button.ContextMenuStrip=menu;
        button.Disposed += (_,_) => menu.Dispose();
        foreach (var command in commands)
        {
            var item = menu.Items.Add(command.Name);
            item.Click += (_,_) => Guard(button,command.Run);
        }
        return button;
    }

    internal static FlowLayoutPanel Bar(params Control[] controls)
    {
        var bar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new(5, 3, 5, 3), BackColor = Panel };
        bar.Controls.AddRange(controls);
        return bar;
    }
    internal static StudioPicker Pick(int width, params string[] choices)
    {
        var box = new StudioPicker(width);
        if (choices.Length > 0) { box.Items.AddRange(choices); box.SelectedIndex = 0; }
        return box;
    }
    internal static NumericUpDown Number(int min, int max, int value, int width = 66) =>
        new StudioNumber
        {
            Minimum = min,
            Maximum = max,
            Value = value,
            Width = width,
            Margin = new(3, 5, 3, 3),
            Font = Body,
            ForeColor = TextColor,
            BackColor = Surface,
            BorderStyle = BorderStyle.FixedSingle
        };
    internal static TextBox Box(int width = 180, string text = "", int height = 0) =>
        new()
        {
            Width = width,
            Height = height,
            Multiline = height > 0,
            AcceptsReturn = height > 0,
            Text = text,
            ScrollBars = height > 0 ? ScrollBars.Vertical : ScrollBars.None,
            Font = Body,
            Margin = new(3, 5, 3, 3),
            ForeColor = TextColor,
            BackColor = Surface,
            BorderStyle = BorderStyle.FixedSingle
        };
    internal static CheckBox Toggle(string text, bool value = false) =>
        new StudioCheck { Text = text, Checked = value, AutoSize = true, ForeColor = TextColor, Margin = new(6, 7, 6, 2) };
    internal static ListBox Choices() => new()
    {
        Dock = DockStyle.Fill,
        IntegralHeight = false,
        Font = Body,
        BorderStyle = BorderStyle.None,
        BackColor = Panel,
        ForeColor = TextColor,
        ItemHeight = S(26),
        DrawMode = DrawMode.OwnerDrawFixed
    };
    internal static void StyleList(ListBox list)
    {
        list.DrawItem += (_, e) =>
        {
            if (e.Index < 0 || e.Index >= list.Items.Count) return;
            bool selected = (e.State & DrawItemState.Selected) != 0;
            using var brush = new SolidBrush(selected ? Blue : list.BackColor);
            e.Graphics.FillRectangle(brush, e.Bounds);
            var r = e.Bounds; r.X += S(9); r.Width -= S(16);
            TextRenderer.DrawText(e.Graphics, list.GetItemText(list.Items[e.Index]), Body, r, TextColor,
                TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
        };
    }
    internal static void StyleGrid(DataGridView grid)
    {
        grid.BackgroundColor = Ink; grid.ForeColor = TextColor; grid.BorderStyle = BorderStyle.None; grid.GridColor = Edge;
        grid.EnableHeadersVisualStyles = false; grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        grid.ColumnHeadersHeight = S(34); grid.RowTemplate.Height = S(31); grid.AllowUserToResizeRows = false;
        grid.ColumnHeadersDefaultCellStyle = new() { BackColor = Surface, ForeColor = Muted, Font = Strong };
        grid.DefaultCellStyle = new() { BackColor = Panel, ForeColor = TextColor, SelectionBackColor = Blue, SelectionForeColor = Color.White, Font = Body, Padding = new(S(4), 0, 0, 0) };
        grid.AlternatingRowsDefaultCellStyle.BackColor = Surface;
        grid.DataError += (_, e) => { e.ThrowException = false; e.Cancel = true; };
    }
    internal static bool Typing(NumericUpDown box) => box is StudioNumber { Typing: true };
    // Raw cell values for an undo snapshot, and the same values as trimmed text for comparing.
    internal static object?[][] Cells(DataGridView grid) =>
        grid.Rows.Cast<DataGridViewRow>().Select(r => r.Cells.Cast<DataGridViewCell>().Select(c => c.Value).ToArray()).ToArray();
    internal static string?[][] CellText(IEnumerable<object?[]> rows) =>
        rows.Select(r => r.Select(v => v?.ToString()?.Trim() is { Length: > 0 } text ? text : null).ToArray()).ToArray();
    internal static void FinishCell(DataGridView grid)
    {
        if (!grid.EndEdit()) throw new InvalidDataException("Correct the selected cell before continuing.");
    }
    internal static DataGridView Table(params string[] labels)
    {
        var grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            RowHeadersVisible = false,
            MultiSelect = false,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
        };
        StyleGrid(grid);
        foreach (var name in labels) grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = name,
            HeaderText = name,
            MinimumWidth = S(54),
            SortMode = DataGridViewColumnSortMode.NotSortable
        });
        return grid;
    }
    internal static void Pixels(Graphics g)
    {
        g.InterpolationMode = InterpolationMode.NearestNeighbor;
        g.PixelOffsetMode = PixelOffsetMode.Half;
    }
    internal static Bitmap BitmapOf(byte[] pixels, int width, int height)
    {
        var image = new Bitmap(width, height, PixelFormat.Format32bppArgb);
        var data = image.LockBits(new(0, 0, width, height), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
        var copy = (byte[])pixels.Clone();
        for (int i = 0; i < copy.Length; i += 4) (copy[i], copy[i + 2]) = (copy[i + 2], copy[i]);
        try { Marshal.Copy(copy, 0, data.Scan0, checked(width * height * 4)); }
        finally { image.UnlockBits(data); }
        return image;
    }

    // Check the working copy before the modal editor discards its controls.
    internal static void BeforeApply(Form dialog, Control field, Action validate)
    {
        var errors = new ErrorProvider(dialog) { BlinkStyle = ErrorBlinkStyle.NeverBlink };
        dialog.Disposed += (_, _) => errors.Dispose();
        dialog.FormClosing += (_, e) =>
        {
            if (e.Cancel || dialog.DialogResult != DialogResult.OK) return;
            errors.SetError(field, "");
            try { validate(); }
            catch (Exception ex) when (ex is InvalidDataException or ArgumentException or IOException or InvalidOperationException)
            {
                e.Cancel = true;
                dialog.DialogResult = DialogResult.None;
                errors.SetError(field, ex.Message);
                field.Focus();
                if (field is TextBox box) box.SelectAll();
#if LOTSS_MCP
                dialog.Text = ex.Message;
#else
                if (dialog.Visible) MessageBox.Show(dialog, ex.Message, dialog.Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
#endif
            }
        };
    }

    internal static Form Prompt(string title, params (string Title, Control Field)[] fields)
    {
        var dialog = new StudioForm
        {
            Text = title,
            Font = Body,
            BackColor = Panel,
            ForeColor = TextColor,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            StartPosition = FormStartPosition.CenterParent,
            MinimizeBox = false,
            MaximizeBox = false,
            ShowInTaskbar = false
        };
        int y = 12;
        foreach (var (name, field) in fields)
        {
            if (field is TextBox or NumericUpDown or StudioPicker or ComboBox)
                field.AccessibleName ??= name;
            var label = Note(name); label.Location = new(18, y + 4); dialog.Controls.Add(label);
            field.Location = new(158, y); field.Width = 292; dialog.Controls.Add(field);
            // Single-line fields take their height from the already scaled font.
            int tall = field is TextBox { Multiline: false } or NumericUpDown or ComboBox or CheckBox
                ? (int)Math.Ceiling(field.Height / Factor) : field.Height;
            y += Math.Max(36, tall + 12);
        }
        var cancel = Tool("Cancel", () => dialog.DialogResult = DialogResult.Cancel);
        var ok = Tool("Confirm", () => dialog.DialogResult = DialogResult.OK, Blue);
        cancel.Location = new(274, y + 6); ok.Location = new(362, y + 6);
        dialog.Controls.AddRange([ok, cancel]); dialog.AcceptButton = ok; dialog.CancelButton = cancel;
        int height=Math.Min(y+54,Math.Max(360,LogicalArea(Screen.FromPoint(Cursor.Position).WorkingArea).Height-95));
        dialog.AutoScroll=true;
        dialog.ClientSize = new(height<y+54?496:472,height);
        return dialog;
    }
}

// Studio dialogs are laid out in 96-DPI pixels and scaled once before they first
// appear (or are captured), so modal centering already uses the final size.
// Shows typed digits that are not confirmed yet, so a page can count them as an edit.
internal sealed class StudioNumber : NumericUpDown
{
    internal bool Typing => UserEdit;
}

internal class StudioForm : Form
{
    protected override void OnHandleCreated(EventArgs e)
    {
        StudioUi.Fit(this);
        base.OnHandleCreated(e);
    }
}

internal abstract class StudioPage : UserControl
{
    protected readonly Label Status = new()
    {
        Dock = DockStyle.Bottom,
        Height = 30,
        ForeColor = StudioUi.Muted,
        BackColor = StudioUi.Panel,
        Padding = new(10, 0, 6, 0),
        TextAlign = ContentAlignment.MiddleLeft,
        AutoEllipsis = true,
        UseMnemonic = false
    };
    protected StudioPage()
    {
        Font = StudioUi.Body;
        Dock = DockStyle.Fill;
        ForeColor = StudioUi.TextColor;
        BackColor = StudioUi.Ink;
        Size = new(1100, 680);
    }
    internal void Mount()
    {
        Controls.Add(Status);
        Status.SendToBack();
    }
    protected void Guard(Action action) => StudioUi.Guard(this, action);
    internal virtual bool Dirty => false;
    internal abstract void SaveChanges(bool validateOnly = false);
    internal virtual void Navigate(string id) { }
    internal virtual void Undo(bool redo) { }
    internal virtual bool CanUndo => false;
    internal virtual bool CanRedo => false;
    // A search box keeps its own Ctrl+Z, so typing a filter never undoes an edit.
    internal virtual bool Searching => false;
    // Ctrl+C and Ctrl+V outside text boxes. False lets the key through.
    internal virtual bool Copy() => false;
    internal virtual bool Paste() => false;
    internal event Action? Changed;
    private Button? undoTool, redoTool;
    protected void Notify()
    {
        if (undoTool != null) { undoTool.Enabled = CanUndo; redoTool!.Enabled = CanRedo; }
        Changed?.Invoke();
    }
    // Undo and Redo for the page toolbar, kept on one row when the toolbar wraps.
    // Studio also sends Ctrl+Z and Ctrl+Y here.
    protected Control HistoryTools()
    {
        undoTool = StudioUi.Tool("Undo", () => Undo(false));
        redoTool = StudioUi.Tool("Redo", () => Undo(true));
        undoTool.Enabled = redoTool.Enabled = false;
        var pair = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new(0), Padding = new(0) };
        pair.Controls.AddRange([undoTool, redoTool]);
        return pair;
    }
    internal void UseTool(Button button) => InvokeOnClick(button,EventArgs.Empty);
    internal PcWorkshop? Workshop { get; set; }
    protected DialogResult ShowTool(Form form, Form? owner = null)
    {
        if (Workshop is { } guide) return guide.Show(form, owner ?? (IWin32Window)this);
        return form.ShowDialog(owner ?? (IWin32Window)this);
    }
}

// Use a normal drop-down for keyboard navigation and native popups, with a
// separate face so Windows themes cannot force a white selection field.
internal sealed class StudioPicker : UserControl
{
    private readonly ComboBox popup = new()
    {
        FlatStyle = FlatStyle.Flat,
        DropDownStyle = ComboBoxStyle.DropDownList,
        DrawMode = DrawMode.OwnerDrawFixed,
        Font = StudioUi.Body,
        MaxDropDownItems = 16,
        ItemHeight = StudioUi.S(21),
        ForeColor = StudioUi.TextColor,
        BackColor = StudioUi.Surface
    };
    private readonly StudioCanvas face = new() { Dock = DockStyle.Fill, Cursor = Cursors.Hand };
    internal StudioPicker(int width)
    {
        Size = new(width, 27); Margin = new(3, 4, 3, 3); Font = StudioUi.Body;
        Controls.AddRange([face, popup]);
        popup.Width = Width; popup.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top;
        popup.SelectedIndexChanged += (_, _) =>
        {
            Text = popup.GetItemText(popup.SelectedItem) ?? "";
            face.Invalidate();
            SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
        };
        popup.SelectionChangeCommitted += (_, _) => SelectionChangeCommitted?.Invoke(this, EventArgs.Empty);
        popup.GotFocus += (_, _) => face.Invalidate();
        popup.LostFocus += (_, _) => face.Invalidate();
        popup.DrawItem += (_, e) =>
        {
            if (e.Index < 0 || e.Index >= Items.Count) return;
            using var brush = new SolidBrush((e.State & DrawItemState.Selected) != 0 ? StudioUi.Blue : StudioUi.Surface);
            e.Graphics.FillRectangle(brush, e.Bounds);
            var r = e.Bounds; r.X += StudioUi.S(4); r.Width -= StudioUi.S(6);
            if (thumbnail != null && Picture(e.Index) is { } picture)
            {
                var g = e.Graphics;
                var mode = g.InterpolationMode; var offset = g.PixelOffsetMode;
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
                g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
                int side = r.Height - StudioUi.S(4);
                g.DrawImage(picture, new Rectangle(r.X, r.Y + StudioUi.S(2), side, side));
                g.InterpolationMode = mode; g.PixelOffsetMode = offset;
                r.X += side + StudioUi.S(8); r.Width -= side + StudioUi.S(8);
            }
            TextRenderer.DrawText(e.Graphics, popup.GetItemText(Items[e.Index]), Font, r, StudioUi.TextColor,
                TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
        };
        face.Paint += (_, e) => DrawField(e.Graphics);
        face.MouseDown += (_, e) => {
            if(e.Button==MouseButtons.Right || Searchable && e.X>=Width-StudioUi.S(54) && e.X<Width-StudioUi.S(24))
                Search();
            else {popup.Focus();popup.DroppedDown=true;}
        };
        popup.KeyDown+=(_,e)=>{if(e.Control && e.KeyCode==Keys.F){e.SuppressKeyPress=true;popup.DroppedDown=false;Search();}};
    }
    private Func<string, Bitmap?>? thumbnail;
    private readonly Dictionary<string, Bitmap?> pictures = new(StringComparer.Ordinal);
    private Bitmap? Picture(int index)
    {
        string key = popup.GetItemText(Items[index]) ?? "";
        if (!pictures.TryGetValue(key, out var picture)) pictures[key] = picture = thumbnail!(key);
        return picture;
    }
    // Draw a small picture beside each entry. Thumbnails render on first view.
    internal void UseThumbnails(Func<string, Bitmap?> render, int height)
    {
        thumbnail = render;
        popup.DrawMode = DrawMode.OwnerDrawVariable;
        popup.MaxDropDownItems = 10;
        int row = StudioUi.S(height);
        popup.MeasureItem += (_, e) => e.ItemHeight = e.Index < 0 ? popup.ItemHeight : row;
        Disposed += (_, _) => { foreach (var p in pictures.Values) p?.Dispose(); pictures.Clear(); };
    }
    internal bool HasThumbnail(int index) => thumbnail != null && Picture(index) != null;
    private void Search()
    {
        if(Items.Count==0)return;
        using var form=new StudioForm{Text="Search choices",ClientSize=new(522,430),Font=StudioUi.Body,
            BackColor=StudioUi.Ink,ForeColor=StudioUi.TextColor,StartPosition=FormStartPosition.CenterParent};
        var entry=StudioUi.Box(300);entry.Dock=DockStyle.Top;entry.PlaceholderText="Type part of a name or ID";
        var hits=new ListBox{Dock=DockStyle.Fill,BackColor=StudioUi.Panel,ForeColor=StudioUi.TextColor,BorderStyle=BorderStyle.None,HorizontalScrollbar=true};
        int[] indexes=[];
        void RefreshHits()
        {
            hits.BeginUpdate();hits.Items.Clear();
            indexes=Enumerable.Range(0,Items.Count).Where(i=>(popup.GetItemText(Items[i])??"").Contains(entry.Text.Trim(),StringComparison.OrdinalIgnoreCase)).ToArray();
            foreach(int i in indexes)hits.Items.Add(popup.GetItemText(Items[i])??"");
            if(indexes.Length>0)hits.SelectedIndex=0;
            hits.EndUpdate();
        }
        var choose=StudioUi.Tool("Select",()=>{if(hits.SelectedIndex>=0)form.DialogResult=DialogResult.OK;},StudioUi.Blue);
        var cancel=StudioUi.Tool("Cancel",()=>form.DialogResult=DialogResult.Cancel);
        var bar=StudioUi.Bar(choose,cancel);bar.Dock=DockStyle.Bottom;
        form.Controls.AddRange([hits,entry,bar]);form.AcceptButton=choose;form.CancelButton=cancel;
        entry.TextChanged+=(_,_)=>RefreshHits();
        entry.KeyDown+=(_,e)=>{
            if(e.KeyCode is Keys.Up or Keys.Down && indexes.Length>0){
                hits.SelectedIndex=Math.Clamp(hits.SelectedIndex+(e.KeyCode==Keys.Down?1:-1),0,indexes.Length-1);
                e.SuppressKeyPress=true;
            }
        };
        hits.DoubleClick+=(_,_)=>choose.PerformClick();
        form.Shown+=(_,_)=>entry.Focus();RefreshHits();
        if(form.ShowDialog(FindForm())==DialogResult.OK)
        {
            SelectedIndex=indexes[hits.SelectedIndex];
            SelectionChangeCommitted?.Invoke(this,EventArgs.Empty);
        }
    }
    internal event EventHandler? SelectedIndexChanged;
    internal event EventHandler? SelectionChangeCommitted;
    internal ComboBox.ObjectCollection Items => popup.Items;
    internal int DropDownWidth { set => popup.DropDownWidth = StudioUi.S(value); }
    private bool Searchable => Items.Count >= 6 && Width >= StudioUi.S(105);
#if LOTSS_MCP
    internal void CommitAutomationSelection() => SelectionChangeCommitted?.Invoke(this, EventArgs.Empty);
#endif
    internal int SelectedIndex { get => popup.SelectedIndex; set => popup.SelectedIndex = value; }
    internal object? SelectedItem { get => popup.SelectedItem; set => popup.SelectedItem = value; }
    private void DrawField(Graphics g)
    {
        static int S(int value) => StudioUi.S(value);
        g.Clear(StudioUi.Surface);
        using var edge = new Pen(ContainsFocus ? StudioUi.Cyan : StudioUi.Edge);
        g.DrawRectangle(edge, 0, 0, Width - 1, Height - 1);
        var bounds = new Rectangle(S(7), 0, Math.Max(1, Width - S(Searchable ? 54 : 29)), Height);
        int middle = Height / 2;
        if(Searchable)
        {
            using var search=new Pen(StudioUi.Cyan,StudioUi.S(1.5f));
            g.DrawEllipse(search,Width-S(43),middle-S(5),S(8),S(8));
            g.DrawLine(search,Width-S(36),middle+S(2),Width-S(32),middle+S(6));
        }
        TextRenderer.DrawText(g, Text, Font, bounds, Enabled ? StudioUi.TextColor : StudioUi.Muted,
            TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
        using var line = new Pen(StudioUi.Muted, StudioUi.S(1.5f));
        g.DrawLines(line, new Point[] { new(Width - S(17), middle - S(2)), new(Width - S(13), middle + S(2)), new(Width - S(9), middle - S(2)) });
    }
}
// The system disabled caption is nearly black on this dark theme.
internal sealed class StudioButton : Button
{
    protected override void OnPaint(PaintEventArgs e)
    {
        if (Enabled) { base.OnPaint(e); return; }
        e.Graphics.Clear(StudioUi.Surface);
        TextRenderer.DrawText(e.Graphics, Text.Trim(), Font, ClientRectangle, StudioUi.Muted,
            TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix);
    }
}

internal sealed class StudioPreview : PictureBox
{
    protected override void OnPaint(PaintEventArgs e)
    {
        StudioUi.Pixels(e.Graphics);
        base.OnPaint(e);
    }
}
internal sealed class StudioCanvas : Panel
{
    internal StudioCanvas() { DoubleBuffered = true; ResizeRedraw = true; BackColor = StudioUi.Ink; }
    // Ctrl+wheel goes to ZoomWheel when a page listens for it.
    internal event Action<MouseEventArgs>? ZoomWheel;
    protected override void OnMouseWheel(MouseEventArgs e)
    {
        if ((ModifierKeys & Keys.Control) != 0 && ZoomWheel != null) { ZoomWheel(e); return; }
        if ((ModifierKeys & Keys.Shift) != 0 && HorizontalScroll.Visible)
        {
            PanTo(new(-AutoScrollPosition.X - e.Delta, -AutoScrollPosition.Y));
            return;
        }
        // AutoScroll shifts the old pixels and only paints the exposed strip.
        // Region labels are anchored to the viewport, so redraw after the shift.
        var before = AutoScrollPosition;
        base.OnMouseWheel(e);
        if (AutoScrollPosition != before) Invalidate();
    }
    internal void PanTo(Point offset)
    {
        offset = new(Math.Max(0, offset.X), Math.Max(0, offset.Y));
        if (Created) AutoScrollPosition = offset;
        else SetDisplayRectLocation(-offset.X, -offset.Y);
        Invalidate();
    }
}
