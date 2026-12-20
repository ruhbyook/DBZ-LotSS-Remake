using System.Drawing;
using System.Windows.Forms;
using DbzLotss.RemakeRuntime;
using static DbzLotss.RemakePc.StudioUi;

namespace DbzLotss.RemakePc;

// Brush, Rectangle and Fill for Paint, Block and Walkable, the copied-block stamp, and wheel zoom and panning.
internal sealed partial class PcMapEditor
{
    private const int BrushShape = 0, RectangleShape = 1, FillShape = 2, RailModes = 7, ShapeGap = 8;
    private int shapeTool, shapeStart = -1, shapeEnd = -1, copyFrom = -1, copyEnd = -1;
    private (int Width, int Height, int[] Tiles)? stamp;
    private readonly HashSet<(int, int)> stamped = [];
    private readonly List<Button> shapeButtons = [];
    private Point? panFrom;
    private Point panScroll;
    private (Point At, int X, int Y)? zoomAnchor;

    // Brush, Rectangle and Fill sit below the map tools in the rail.
    private void WireBrushes()
    {
        var tips = new ToolTip { InitialDelay = 200 };
        rail.Disposed += (_, _) => tips.Dispose();
        (string Symbol, string Name, string Help)[] shapes =
        [
            ("\uE70F", "Brush", "Brush: drag to paint tile by tile. Right-drag copies a block to stamp."),
            ("\uE739", "Rectangle", "Rectangle: drag a box to fill it"),
            ("\uE73B", "Fill", "Fill: click to fill the connected area of matching tiles"),
        ];
        foreach (var (symbol, name, help) in shapes)
        {
            int tool = shapeButtons.Count;
            var b = Tool("", () => SetShape(tool), Surface, symbol);
            b.AutoSize = false; b.Padding = Padding.Empty; b.Text = ""; b.Size = new(36, 28); b.MinimumSize = new(34, 28);
            if (tool == 0) b.Margin = new(b.Margin.Left, b.Margin.Top + ShapeGap, b.Margin.Right, b.Margin.Bottom);
            b.AccessibleName = name;
            tips.SetToolTip(b, help);
            shapeButtons.Add(b);
            rail.Controls.Add(b);
        }
        mode.SelectedIndexChanged += (_, _) => ShowShape();
        ShowShape();
        canvas.ZoomWheel += ZoomAt;
        canvas.MouseDown += (_, e) =>
        {
            if (e.Button != MouseButtons.Middle) return;
            panFrom = e.Location;
            panScroll = new(-canvas.AutoScrollPosition.X, -canvas.AutoScrollPosition.Y);
            canvas.Cursor = Cursors.SizeAll;
        };
        canvas.MouseMove += (_, e) =>
        {
            if (panFrom is { } from && e.Button == MouseButtons.Middle)
                canvas.PanTo(new(panScroll.X - (e.X - from.X), panScroll.Y - (e.Y - from.Y)));
            else if (e.Button == MouseButtons.Right && copyFrom >= 0) Guard(() => PaintAt(e));
        };
        canvas.MouseUp += (_, e) =>
        {
            if (e.Button != MouseButtons.Middle) return;
            panFrom = null;
            canvas.Cursor = Cursors.Default;
        };
    }

    private bool Painting => mode.SelectedIndex is >= 1 and <= 3;

    // Choosing a shape outside Paint, Block and Walkable starts painting.
    private void SetShape(int tool)
    {
        shapeTool = tool;
        shapeStart = -1;
        if (!Painting) mode.SelectedIndex = 1;
        ShowShape();
        Hint();
        canvas.Invalidate();
    }

    private void ShowShape()
    {
        for (int i = 0; i < shapeButtons.Count; i++)
            shapeButtons[i].BackColor = Painting && i == shapeTool ? Blue : Surface;
    }

    private void ResetShape()
    {
        shapeStart = shapeEnd = copyFrom = copyEnd = -1;
        stamped.Clear();
    }

    private int TileAt(int cell) => Field == null ? Area.Tiles[cell] : Patch?.Tiles.GetValueOrDefault(cell, cell) ?? cell;

    // The tile a copied block puts on this cell when the pattern starts at origin.
    private int TileFor(int cell, int origin)
    {
        if (mode.SelectedIndex != 1 || stamp is not { } s) return brush;
        int dx = cell % Columns - origin % Columns, dy = cell / Columns - origin / Columns;
        return s.Tiles[(dy % s.Height + s.Height) % s.Height * s.Width + (dx % s.Width + s.Width) % s.Width];
    }

    private void PaintTile(int cell, int tile)
    {
        if (Field is { } source) { PaintCampaignTile(source, cell, tile); return; }
        if (!stroke)
        {
            SetArea(Area with { Tiles = [.. Area.Tiles], Blocked = [.. Area.Blocked] });
            stroke = true;
        }
        if (mode.SelectedIndex == 1) { Area.Tiles[cell] = tile; cache = null; }
        else { walls.Checked = true; Area.Blocked[cell] = mode.SelectedIndex == 2; }
    }

    // Handles a left press or drag for the Rectangle and Fill shapes and the stamp.
    // Returns false when a plain one-tile brush should paint instead.
    private bool ApplyShape(int cell)
    {
        switch (shapeTool)
        {
            case RectangleShape:
                if (shapeStart < 0) shapeStart = cell;
                shapeEnd = cell;
                return true;
            case FillShape:
                if (shapeStart >= 0) return true;
                shapeStart = cell;
                Flood(cell);
                return true;
        }
        if (mode.SelectedIndex != 1 || stamp is not { } s) return false;
        if (shapeStart < 0) shapeStart = cell;
        // Dragging repeats the block on a grid that starts where the press began.
        int dx = cell % Columns - shapeStart % Columns, dy = cell / Columns - shapeStart / Columns;
        int left = shapeStart % Columns + (int)Math.Floor(dx / (double)s.Width) * s.Width;
        int top = shapeStart / Columns + (int)Math.Floor(dy / (double)s.Height) * s.Height;
        if (!stamped.Add((left, top))) return true;
        for (int y = Math.Max(0, top); y < Math.Min(Rows, top + s.Height); y++)
            for (int x = Math.Max(0, left); x < Math.Min(Columns, left + s.Width); x++)
                PaintTile(y * Columns + x, TileFor(y * Columns + x, shapeStart));
        return true;
    }

    private void FinishShape(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Right && copyFrom >= 0)
        {
            var (left, top, width, height) = CellBox(copyFrom, copyEnd);
            copyFrom = copyEnd = -1;
            if (width * height > 1)
            {
                var tiles = new int[width * height];
                for (int y = 0; y < height; y++)
                    for (int x = 0; x < width; x++)
                        tiles[y * width + x] = TileAt((top + y) * Columns + left + x);
                stamp = (width, height, tiles);
                title.Text = $"Tile palette   /   Copied {width} x {height} block";
                Hint();
            }
            canvas.Invalidate();
            return;
        }
        if (e.Button != MouseButtons.Left || shapeTool != RectangleShape || shapeStart < 0) return;
        var box = CellBox(shapeStart, shapeEnd);
        int origin = box.Top * Columns + box.Left;
        shapeStart = shapeEnd = -1;
        for (int y = box.Top; y < box.Top + box.Height; y++)
            for (int x = box.Left; x < box.Left + box.Width; x++)
                PaintTile(y * Columns + x, TileFor(y * Columns + x, origin));
        canvas.Invalidate();
    }

    private (int Left, int Top, int Width, int Height) CellBox(int a, int b)
    {
        if (b < 0) b = a;
        int left = Math.Min(a % Columns, b % Columns), top = Math.Min(a / Columns, b / Columns);
        return (left, top, Math.Abs(a % Columns - b % Columns) + 1, Math.Abs(a / Columns - b / Columns) + 1);
    }

    // Fill every tile connected to the clicked one that looks the same (Paint)
    // or has the same walking state (Block and Walkable).
    private void Flood(int origin)
    {
        int count = Columns * Rows;
        var keys = new int[count];
        PcMap? preview = Field is { } source && mode.SelectedIndex != 1 ? CampaignPreview(source) : null;
        for (int i = 0; i < count; i++) keys[i] = FloodKey(i, preview);
        var seen = new bool[count];
        var queue = new Queue<int>();
        queue.Enqueue(origin); seen[origin] = true;
        var area = new List<int>();
        while (queue.Count > 0)
        {
            int cell = queue.Dequeue();
            area.Add(cell);
            int x = cell % Columns, y = cell / Columns;
            foreach (var next in new[] { x > 0 ? cell - 1 : -1, x < Columns - 1 ? cell + 1 : -1, y > 0 ? cell - Columns : -1, y < Rows - 1 ? cell + Columns : -1 })
                if (next >= 0 && !seen[next] && keys[next] == keys[origin]) { seen[next] = true; queue.Enqueue(next); }
        }
        foreach (int cell in area) PaintTile(cell, TileFor(cell, origin));
        Status.Text = $"Filled {area.Count} tile{(area.Count == 1 ? "" : "s")}.";
    }

    private int FloodKey(int cell, PcMap? preview)
    {
        if (mode.SelectedIndex == 1) return Field == null ? TileAt(cell) : canonical[TileAt(cell)];
        if (Field == null) return Area.Blocked[cell] ? 1 : 0;
        if (Patch?.Blocked.TryGetValue(cell, out bool blocked) == true) return blocked ? 1 : 0;
        return PcFieldTerrain.AllowsTerrain(preview!, cell % Columns * 16 + 8, cell / Columns * 16 + 8, false, 0) ? 0 : 1;
    }

    private string ShapeHint()
    {
        string action = mode.SelectedIndex switch { 1 => "paint", 2 => "block walking on", _ => "clear walls from" };
        string text = shapeTool switch
        {
            RectangleShape => $"Drag a box to {action} it.",
            FillShape => $"Click to {action} the connected area of matching tiles.",
            _ when mode.SelectedIndex == 1 && stamp is { } s => $"Drag to stamp the copied {s.Width} x {s.Height} block. Right-click one tile to go back to a single tile.",
            _ when mode.SelectedIndex == 1 => "Drag to paint. Right-click to copy a tile, or right-drag to copy a block.",
            _ when mode.SelectedIndex == 2 => "Drag to block walking. Choose Walkable to clear.",
            _ => "Drag to clear blocked tiles.",
        };
        return Field != null ? text + " Shift restores the original." : text;
    }

    // Outlines the box being dragged, the block being copied, and where a stamp lands.
    private void DrawBrushes(Graphics g, Point at, int u)
    {
        void Outline(int a, int b, Color color)
        {
            var (left, top, width, height) = CellBox(a, b);
            using var pen = new Pen(color, S(2f)) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash };
            g.DrawRectangle(pen, at.X + left * u, at.Y + top * u, width * u, height * u);
        }
        if (copyFrom >= 0) Outline(copyFrom, copyEnd, Cyan);
        else if (shapeTool == RectangleShape && shapeStart >= 0) Outline(shapeStart, shapeEnd, Gold);
        else if (hover >= 0 && mode.SelectedIndex == 1 && shapeTool == BrushShape && stamp is { } s)
        {
            int right = Math.Min(Columns - 1, hover % Columns + s.Width - 1), bottom = Math.Min(Rows - 1, hover / Columns + s.Height - 1);
            Outline(hover, bottom * Columns + right, Color.White);
        }
    }

    // Ctrl+wheel zooms and keeps the map point under the pointer in place.
    private void ZoomAt(MouseEventArgs e)
    {
        if (index < 0) return;
        int next = Math.Clamp(scale.SelectedIndex + Math.Sign(e.Delta), 0, scale.Items.Count - 1);
        if (next == scale.SelectedIndex) return;
        var at = Origin;
        zoomAnchor = (e.Location, (e.X - at.X) * 16 / Unit, (e.Y - at.Y) * 16 / Unit);
        scale.SelectedIndex = next;
    }
}
