using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using static DbzLotss.RemakePc.StudioUi;

namespace DbzLotss.RemakePc;

// Windows draws title bars, scrollbars, spin buttons and check boxes in its
// light theme unless asked. Studio windows switch them to dark versions as
// their handles appear. Unsupported Windows versions keep the light parts.
internal static class StudioTheme
{
    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
    private static extern int SetWindowTheme(IntPtr window, string? application, string? ids);
    [StructLayout(LayoutKind.Sequential)]
    internal struct PaintStruct
    {
        public IntPtr Dc;
        public int Erase, Left, Top, Right, Bottom, Restore, IncUpdate;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)] public byte[] Reserved;
    }
    [DllImport("user32.dll")]
    internal static extern IntPtr BeginPaint(IntPtr window, out PaintStruct paint);
    [DllImport("user32.dll")]
    internal static extern bool EndPaint(IntPtr window, ref PaintStruct paint);

    private const int DarkTitle = 20, DarkTitleBefore20H1 = 19, CaptionColor = 35, CaptionText = 36;
    private static readonly ConditionalWeakTable<Control, string> applied = new();
    private static readonly ConditionalWeakTable<Control, object> attached = new();
    private static readonly ConditionalWeakTable<Control, SpinSkin> spins = new();

    // For checks: the dark style a control received, if any.
    internal static string? Applied(Control control) => applied.TryGetValue(control, out var theme) ? theme : null;
    internal static bool Skinned(NumericUpDown number) => number.Controls.Count > 0 && spins.TryGetValue(number.Controls[0], out _);

    internal static void Attach(Control control)
    {
        if (attached.TryGetValue(control, out _)) return;
        attached.Add(control, true);
        if (control is DataGridView grid) grid.CellPainting += PaintCell;
        control.HandleCreated += (_, _) => Apply(control);
        if (control.IsHandleCreated) Apply(control);
        control.ControlAdded += (_, e) => { if (e.Control != null) Attach(e.Control); };
        foreach (Control child in control.Controls) Attach(child);
    }

    private static void Apply(Control control)
    {
        string? theme = control switch
        {
            ComboBox => "DarkMode_CFD",
            TreeView or ListBox or ScrollBar or ListView => "DarkMode_Explorer",
            TextBoxBase { Multiline: true } => "DarkMode_Explorer",
            ScrollableControl => "DarkMode_Explorer",
            _ => null
        };
        // The spin buttons paint themselves with the light theme and raise no Paint event.
        if (control.GetType().Name == "UpDownButtons") spins.AddOrUpdate(control, new SpinSkin(control));
        bool themed = theme != null && SetWindowTheme(control.Handle, theme, null) == 0;
        if (control is Form form) DarkenTitle(form);
        else if (themed) applied.AddOrUpdate(control, theme!);
    }

    private static void DarkenTitle(Form form)
    {
        int on = 1;
        if (DwmSetWindowAttribute(form.Handle, DarkTitle, ref on, sizeof(int)) != 0 &&
            DwmSetWindowAttribute(form.Handle, DarkTitleBefore20H1, ref on, sizeof(int)) != 0) return;
        applied.AddOrUpdate(form, "dark title");
        // Windows 11 can also match Studio's colours exactly.
        int caption = ColorTranslator.ToWin32(Ink), text = ColorTranslator.ToWin32(TextColor);
        DwmSetWindowAttribute(form.Handle, CaptionColor, ref caption, sizeof(int));
        DwmSetWindowAttribute(form.Handle, CaptionText, ref text, sizeof(int));
    }

    internal static void DrawCheck(Graphics g, Rectangle box, bool on, bool enabled)
    {
        using (var fill = new SolidBrush(on && enabled ? Blue : Ink)) g.FillRectangle(fill, box);
        using (var edge = new Pen(on && enabled ? Blue : enabled ? Muted : Edge)) g.DrawRectangle(edge, box.X, box.Y, box.Width - 1, box.Height - 1);
        if (!on) return;
        var smoothing = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var mark = new Pen(enabled ? Color.White : Muted, Math.Max(1.5f, S(2f)));
        float x = box.X, y = box.Y, w = box.Width, h = box.Height;
        g.DrawLines(mark, [new PointF(x + w * .22f, y + h * .52f), new PointF(x + w * .42f, y + h * .72f), new PointF(x + w * .78f, y + h * .30f)]);
        g.SmoothingMode = smoothing;
    }

    private static void DrawArrow(Graphics g, Rectangle area, bool up, Color color)
    {
        int w = Math.Max(5, Math.Min(S(8), area.Width - 4)), h = Math.Max(3, w / 2);
        int x = area.X + (area.Width - w) / 2, y = area.Y + (area.Height - h) / 2;
        Point[] shape = up ? [new(x, y + h), new(x + w, y + h), new(x + w / 2, y)] : [new(x, y), new(x + w, y), new(x + w / 2, y + h)];
        var smoothing = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var brush = new SolidBrush(color);
        g.FillPolygon(brush, shape);
        g.SmoothingMode = smoothing;
    }

    internal const TextFormatFlags CheckText = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
    internal static void PaintCheckBox(CheckBox box, Graphics g)
    {
        using (var back = new SolidBrush(box.BackColor)) g.FillRectangle(back, box.ClientRectangle);
        int size = S(14);
        var glyph = new Rectangle(1, (box.ClientSize.Height - size) / 2, size, size);
        DrawCheck(g, glyph, box.Checked, box.Enabled);
        var text = new Rectangle(glyph.Right + S(5), 0, Math.Max(0, box.ClientSize.Width - glyph.Right - S(5)), box.ClientSize.Height);
        TextRenderer.DrawText(g, box.Text, box.Font, text, box.Enabled ? box.ForeColor : Muted, CheckText | TextFormatFlags.EndEllipsis);
        if (box.Focused) ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(glyph, 2, 2), Muted, box.BackColor);
    }

    internal static void PaintSpinButtons(Control buttons, Graphics g)
    {
        var all = buttons.ClientRectangle;
        int half = all.Height / 2;
        bool enabled = buttons.Parent?.Enabled ?? true;
        var mouse = buttons.PointToClient(Cursor.Position);
        foreach (var (area, up) in new[] { (new Rectangle(0, 0, all.Width, half), true), (new Rectangle(0, half, all.Width, all.Height - half), false) })
        {
            bool over = enabled && area.Contains(mouse);
            var color = over && Control.MouseButtons == MouseButtons.Left ? Blue : over ? Edge : Surface;
            using (var fill = new SolidBrush(color)) g.FillRectangle(fill, area);
            DrawArrow(g, area, up, enabled ? TextColor : Muted);
        }
        using var line = new Pen(Edge);
        g.DrawLine(line, 0, half, all.Width, half);
        g.DrawLine(line, 0, 0, 0, all.Height);
    }

    // Table drop-down buttons and check boxes. The rest of the cell keeps its normal painting.
    private static void PaintCell(object? sender, DataGridViewCellPaintingEventArgs e)
    {
        if (sender is not DataGridView grid || e.RowIndex < 0 || e.ColumnIndex < 0 || e.Graphics is not { } g) return;
        var cell = grid[e.ColumnIndex, e.RowIndex];
        bool selected = (e.State & DataGridViewElementStates.Selected) != 0;
        const DataGridViewPaintParts frame = DataGridViewPaintParts.Background | DataGridViewPaintParts.Border |
            DataGridViewPaintParts.SelectionBackground | DataGridViewPaintParts.ErrorIcon | DataGridViewPaintParts.Focus;
        var style = e.CellStyle!;
        var bounds = e.CellBounds;
        if (cell is DataGridViewComboBoxCell combo)
        {
            if (cell.IsInEditMode) return;
            e.Paint(e.ClipBounds, frame);
            bool button = combo.DisplayStyle != DataGridViewComboBoxDisplayStyle.Nothing &&
                (!combo.DisplayStyleForCurrentCellOnly || grid.CurrentCell == cell);
            int width = button ? Math.Min(S(18), bounds.Width / 2) : 0;
            if (button)
            {
                var area = new Rectangle(bounds.Right - width - 2, bounds.Top + 3, width, bounds.Height - 7);
                using (var fill = new SolidBrush(selected ? Color.FromArgb(40, Color.White) : Surface)) g.FillRectangle(fill, area);
                DrawArrow(g, area, false, selected ? style.SelectionForeColor : Muted);
            }
            var text = new Rectangle(bounds.X + style.Padding.Left + S(2), bounds.Y, Math.Max(0, bounds.Width - width - style.Padding.Left - S(6)), bounds.Height - 1);
            TextRenderer.DrawText(g, e.FormattedValue as string, style.Font, text, selected ? style.SelectionForeColor : style.ForeColor,
                TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            e.Handled = true;
        }
        else if (cell is DataGridViewCheckBoxCell)
        {
            e.Paint(e.ClipBounds, frame);
            int size = S(14);
            var box = new Rectangle(bounds.X + (bounds.Width - size) / 2, bounds.Y + (bounds.Height - size) / 2, size, size);
            DrawCheck(g, box, e.FormattedValue is true or CheckState.Checked, !cell.ReadOnly);
            e.Handled = true;
        }
    }
}

// Paints the up and down buttons of a number box in place of Windows.
internal sealed class SpinSkin : NativeWindow
{
    private const int Paint = 0x000F, EraseBackground = 0x0014, PrintClient = 0x0318;
    private readonly Control buttons;
    internal SpinSkin(Control buttons)
    {
        this.buttons = buttons;
        AssignHandle(buttons.Handle);
        buttons.HandleDestroyed += (_, _) => ReleaseHandle();
    }
    protected override void WndProc(ref Message m)
    {
        switch (m.Msg)
        {
            case Paint:
                var dc = StudioTheme.BeginPaint(Handle, out var paint);
                using (var g = Graphics.FromHdc(dc)) StudioTheme.PaintSpinButtons(buttons, g);
                StudioTheme.EndPaint(Handle, ref paint);
                return;
            case PrintClient:
                using (var g = Graphics.FromHdc(m.WParam)) StudioTheme.PaintSpinButtons(buttons, g);
                return;
            case EraseBackground:
                m.Result = 1;
                return;
        }
        base.WndProc(ref m);
    }
}

// Draws its own dark box, since Windows keeps check boxes light.
internal sealed class StudioCheck : CheckBox
{
    public override Size GetPreferredSize(Size proposedSize)
    {
        var text = TextRenderer.MeasureText(Text, Font, Size.Empty, StudioTheme.CheckText);
        return new(StudioUi.S(21) + text.Width + 2, Math.Max(text.Height, StudioUi.S(14)) + StudioUi.S(4));
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        if (Appearance == Appearance.Normal) StudioTheme.PaintCheckBox(this, e.Graphics);
        else base.OnPaint(e);
    }
}
