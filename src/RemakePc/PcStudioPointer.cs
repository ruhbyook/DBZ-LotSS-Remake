using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using static DbzLotss.RemakePc.StudioUi;

namespace DbzLotss.RemakePc;

// The window region contains only the outline and callout. The real control
// inside the outline still handles mouse, keyboard and accessibility input.
internal sealed class StudioPointer : Control
{
    internal readonly record struct Target(Control Control, string Hint, Rectangle? Part = null, bool Side = false, bool Below = false);
    private readonly Control host;
    private readonly Func<Target?> locate;
    private readonly System.Windows.Forms.Timer follow = new() { Interval = 70 };
    private Rectangle lastTarget, label;
    private Size lastSize;
    private Point[] arrow = [];
    private string hint = "";
    private bool showing;
    internal string? Hint => showing ? hint : null;

    internal StudioPointer(Control host, Func<Target?> locate)
    {
        this.host = host;
        this.locate = locate;
        TabStop = false;
        Size = Size.Empty;
        SetStyle(ControlStyles.Selectable, false);
        SetStyle(ControlStyles.Opaque, true);
        host.Controls.Add(this);
        BringToFront();
        follow.Tick += (_, _) => Track();
        follow.Start();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) follow.Dispose();
        base.Dispose(disposing);
    }

    internal void Track()
    {
        if (IsDisposed || host.IsDisposed || !host.IsHandleCreated) return;
        if (locate() is not { } target || !target.Control.IsHandleCreated ||
            target.Control.IsDisposed || !host.Contains(target.Control))
        {
            HidePointer();
            return;
        }
        var c = target.Control;
        var r = host.RectangleToClient(target.Part is { } part
            ? c.RectangleToScreen(part) : c.Parent!.RectangleToScreen(c.Bounds));
        if (r.Width < 4 || r.Height < 4 || !host.ClientRectangle.Contains(r) ||
            (host.Visible && !c.Visible))
        {
            HidePointer();
            return;
        }
        if (showing && hint == target.Hint && r == lastTarget && lastSize == host.ClientSize) return;
        lastTarget = r;
        lastSize = host.ClientSize;
        hint = AccessibleName = target.Hint;
        int w = TextRenderer.MeasureText(hint, Strong).Width + S(24);
        bool compact = host is Form || r.Top < S(48);
        int h = S(compact ? 20 : 30), gap = S(compact ? 13 : 18), wing = S(8), edgeGap = S(4);
        int x = r.Left + r.Width / 2, y = r.Top + r.Height / 2;
        if (target.Side && (r.Right + gap + w < host.Width || r.Left > gap + w))
        {
            bool right = r.Right + gap + w < host.Width;
            label = new(right ? r.Right + gap : r.Left - gap - w, y - h/2, w, h);
            int edge = right ? label.Left : label.Right;
            arrow = [new(edge,y-wing), new(edge + (right ? -S(12) : S(12)),y), new(edge,y+wing)];
        }
        else
        {
            bool above = r.Top > h + gap && (!target.Below || r.Bottom + gap + h > host.Height);
            label = new(Math.Clamp(x - w/2, edgeGap, Math.Max(edgeGap, host.ClientSize.Width - w - edgeGap)),
                above ? r.Top - h - gap : r.Bottom + gap, w, h);
            int edge = above ? label.Bottom : label.Top;
            int tip = gap - S(6);
            arrow = [new(x-wing,edge), new(x,edge + (above ? tip : -tip)), new(x+wing,edge)];
        }
        var outer = Rectangle.Inflate(r, edgeGap, edgeGap);
        var bounds = Rectangle.Union(outer, label);
        outer.Offset(-bounds.X,-bounds.Y);
        label.Offset(-bounds.X,-bounds.Y);
        for (int i=0; i<arrow.Length; i++) arrow[i].Offset(-bounds.X,-bounds.Y);
        using var shape = new GraphicsPath(FillMode.Winding);
        shape.AddRectangle(label);
        shape.AddPolygon(arrow);
        var region = new Region(outer);
        region.Exclude(Rectangle.Inflate(outer,-S(3),-S(3)));
        region.Union(shape);
        Region = region;
        Bounds = bounds;
        showing = Visible = true;
        BringToFront();
        Invalidate();
    }

    internal bool TargetUncovered() => Region != null &&
        !Region.IsVisible(lastTarget.X - Left + lastTarget.Width / 2, lastTarget.Y - Top + lastTarget.Height / 2);

    internal void HidePointer() => showing = Visible = false;

    protected override void WndProc(ref Message m)
    {
        // Leave the rest of the interface usable even where the tag overlaps it.
        const int MouseHitTest = 0x84;
        if (m.Msg == MouseHitTest) { m.Result = new IntPtr(-1); return; }
        base.WndProc(ref m);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (!showing || Region == null) return;
        using var brush = new SolidBrush(Gold);
        e.Graphics.FillRegion(brush, Region);
        TextRenderer.DrawText(e.Graphics, hint, Strong, label, Ink,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
    }
}
