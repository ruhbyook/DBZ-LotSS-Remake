using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using DbzLotss.RemakeRuntime;
using static DbzLotss.RemakePc.StudioUi;

namespace DbzLotss.RemakePc;

// Rectangle, Fill and stamp painting, Ctrl+wheel zoom and middle-drag panning.
internal sealed partial class PcMapEditor
{
    internal void VerifyPainting(Action<bool, string> check, Action<string> capture)
    {
        int initial = cursor, oldScale = scale.SelectedIndex, oldMode = mode.SelectedIndex;
        const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
        void Send(string name, MouseButtons button, int cell, int clicks = 1) =>
            typeof(Control).GetMethod(name, hidden)!.Invoke(canvas,
                [new MouseEventArgs(button, clicks, Origin.X + cell % Columns * Unit + 4, Origin.Y + cell / Columns * Unit + 4, 0)]);
        void Drag(MouseButtons button, int from, params int[] path)
        {
            Send("OnMouseDown", button, from);
            foreach (int cell in path) Send("OnMouseMove", button, cell);
            Send("OnMouseUp", button, path.Length > 0 ? path[^1] : from);
        }
        int Cell(int x, int y) => y * Columns + x;

        Navigate("relay");
        canvas.PanTo(Point.Empty);
        mode.SelectedIndex = 0;
        check(shapeButtons.All(b => b.BackColor == Surface), "A shape button is lit in Select mode.");
        InvokeOnClick(shapeButtons[RectangleShape], EventArgs.Empty);
        check(mode.SelectedIndex == 1 && shapeTool == RectangleShape && shapeButtons[RectangleShape].BackColor == Blue,
            "The Rectangle button did not start painting with a rectangle.");
        var before = Area.Tiles.ToArray();
        int paint = tiles.First(t => t != before[Cell(1, 1)] && t != before[Cell(2, 1)] && t != before[Cell(3, 2)]);
        SetBrush(paint);
        check(mode.SelectedIndex == 1 && shapeButtons[RectangleShape].BackColor == Blue, "Choosing a tile lost the shape.");

        // Rectangle: one undo step for the whole box, nothing outside it.
        SetShape(RectangleShape);
        int steps = cursor;
        Send("OnMouseDown", MouseButtons.Left, Cell(1, 1));
        Send("OnMouseMove", MouseButtons.Left, Cell(3, 2));
        check(cursor == steps && Area.Tiles[Cell(1, 1)] == before[Cell(1, 1)], "Rectangle painted before the button was released.");
        capture("map-rectangle");
        Send("OnMouseUp", MouseButtons.Left, Cell(3, 2));
        bool InBox(int c) => c % Columns is >= 1 and <= 3 && c / Columns is >= 1 and <= 2;
        check(cursor == steps + 1 && Enumerable.Range(0, before.Length).All(c => Area.Tiles[c] == (InBox(c) ? paint : before[c])),
            "Rectangle did not paint exactly the dragged box as one step.");
        Undo(false);
        check(Area.Tiles.SequenceEqual(before), "Rectangle did not undo.");

        // Fill: every connected tile that matches the clicked one.
        SetShape(FillShape);
        int origin = Cell(1, 1), match = before[origin];
        var expected = new HashSet<int> { origin };
        var queue = new Queue<int>([origin]);
        while (queue.Count > 0)
        {
            int c = queue.Dequeue(), x = c % Columns, y = c / Columns;
            foreach (int n in new[] { x > 0 ? c - 1 : -1, x < Columns - 1 ? c + 1 : -1, y > 0 ? c - Columns : -1, y < Rows - 1 ? c + Columns : -1 })
                if (n >= 0 && before[n] == match && expected.Add(n)) queue.Enqueue(n);
        }
        steps = cursor;
        Drag(MouseButtons.Left, origin, Cell(5, 5));
        check(cursor == steps + 1 && Enumerable.Range(0, before.Length).All(c => Area.Tiles[c] == (expected.Contains(c) ? paint : before[c])),
            $"Fill did not paint the {expected.Count} connected matching tiles as one step.");
        Undo(false);
        check(Area.Tiles.SequenceEqual(before), "Fill did not undo.");

        // Stamp: right-drag copies a block, a left drag repeats it on a grid.
        SetShape(BrushShape);
        steps = cursor;
        Drag(MouseButtons.Right, Cell(1, 1), Cell(2, 2));
        check(stamp is { Width: 2, Height: 2 } s && s.Tiles.SequenceEqual([before[Cell(1, 1)], before[Cell(2, 1)], before[Cell(1, 2)], before[Cell(2, 2)]]),
            "Right-drag did not copy the 2 x 2 block.");
        check(cursor == steps, "Copying a block changed the map.");
        Drag(MouseButtons.Left, Cell(6, 1), Cell(7, 1), Cell(8, 1));
        bool Copy(int left) => Area.Tiles[Cell(left, 1)] == before[Cell(1, 1)] && Area.Tiles[Cell(left + 1, 1)] == before[Cell(2, 1)] &&
            Area.Tiles[Cell(left, 2)] == before[Cell(1, 2)] && Area.Tiles[Cell(left + 1, 2)] == before[Cell(2, 2)];
        check(cursor == steps + 1 && Copy(6) && Copy(8) && Area.Tiles[Cell(10, 1)] == before[Cell(10, 1)],
            "Stamp did not repeat the copied block on its grid as one step.");
        hover = Cell(Math.Min(12, Columns - 3), 1);
        capture("map-stamp");
        Undo(false);
        check(Area.Tiles.SequenceEqual(before), "Stamp did not undo.");
        Drag(MouseButtons.Right, Cell(3, 3));
        check(stamp == null && brush == before[Cell(3, 3)], "Right-clicking one tile did not return to a single-tile brush.");

        // Block and Walkable rectangles change walking, not tiles.
        var blocked = Area.Blocked.ToArray();
        mode.SelectedIndex = 2;
        SetShape(RectangleShape);
        check(mode.SelectedIndex == 2, "Choosing Rectangle left the Block tool.");
        Drag(MouseButtons.Left, Cell(1, 4), Cell(2, 5));
        check(Area.Blocked[Cell(1, 4)] && Area.Blocked[Cell(2, 5)] && Area.Tiles.SequenceEqual(before), "Block rectangle failed.");
        mode.SelectedIndex = 3;
        Drag(MouseButtons.Left, Cell(1, 4), Cell(2, 5));
        check(!Area.Blocked[Cell(1, 4)] && !Area.Blocked[Cell(2, 5)], "Walkable rectangle failed.");
        Undo(false); Undo(false);
        check(Area.Blocked.SequenceEqual(blocked), "Walking rectangles did not undo.");

        // Campaign maps store a rectangle as patch tiles.
        Navigate("@the-pod");
        canvas.PanTo(Point.Empty);
        var patch = Patch;
        int sample = tiles[9];
        SetBrush(sample);
        SetShape(RectangleShape);
        steps = cursor;
        Drag(MouseButtons.Left, Cell(0, 0), Cell(1, 1));
        check(cursor == steps + 1 && new[] { Cell(0, 0), Cell(1, 0), Cell(0, 1), Cell(1, 1) }.All(c => canonical[TileAt(c)] == canonical[sample]),
            "Campaign rectangle failed.");
        Undo(false);
        check(Patch == patch, "Campaign rectangle did not undo.");
        SetShape(FillShape);
        Drag(MouseButtons.Left, Cell(0, 0));
        check(cursor == steps + 1 && canonical[TileAt(Cell(0, 0))] == canonical[sample], "Campaign fill failed.");
        Undo(false);

        // Ctrl+wheel keeps the point under the pointer; middle-drag pans.
        SetShape(BrushShape);
        scale.SelectedIndex = 1;
        var pointer = new Point(canvas.ClientSize.Width / 3, canvas.ClientSize.Height / 3);
        CenterOn(Columns * 8, Rows * 8);
        int mapX = (pointer.X - Origin.X) * 16 / Unit, mapY = (pointer.Y - Origin.Y) * 16 / Unit;
        ZoomAt(new MouseEventArgs(MouseButtons.None, 0, pointer.X, pointer.Y, 120));
        int afterX = (pointer.X - Origin.X) * 16 / Unit, afterY = (pointer.Y - Origin.Y) * 16 / Unit;
        check(scale.SelectedIndex == 2 && Math.Abs(afterX - mapX) <= 2 && Math.Abs(afterY - mapY) <= 2,
            $"Ctrl+wheel moved the map under the pointer from {mapX},{mapY} to {afterX},{afterY}.");
        ZoomAt(new MouseEventArgs(MouseButtons.None, 0, pointer.X, pointer.Y, -120));
        check(scale.SelectedIndex == 1, "Ctrl+wheel did not zoom out.");
        var scroll = canvas.AutoScrollPosition;
        var grab = typeof(Control).GetMethod("OnMouseDown", hidden)!;
        grab.Invoke(canvas, [new MouseEventArgs(MouseButtons.Middle, 1, pointer.X, pointer.Y, 0)]);
        typeof(Control).GetMethod("OnMouseMove", hidden)!.Invoke(canvas, [new MouseEventArgs(MouseButtons.Middle, 0, pointer.X - 40, pointer.Y - 30, 0)]);
        typeof(Control).GetMethod("OnMouseUp", hidden)!.Invoke(canvas, [new MouseEventArgs(MouseButtons.Middle, 1, pointer.X - 40, pointer.Y - 30, 0)]);
        check(canvas.AutoScrollPosition == new Point(scroll.X - 40, scroll.Y - 30) && cursor == steps && canvas.Cursor == Cursors.Default,
            $"Middle-drag moved the view from {scroll} to {canvas.AutoScrollPosition} or changed the map.");

        while (cursor > initial) Undo(false);
        scale.SelectedIndex = oldScale;
        SetShape(BrushShape);
        mode.SelectedIndex = oldMode;
        hover = -1;
        check(cursor == initial, "Painting checks left edits behind.");
    }
}
