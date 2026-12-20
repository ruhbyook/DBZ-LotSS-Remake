using System.Drawing;
using System.Windows.Forms;
using static DbzLotss.RemakePc.StudioUi;

namespace DbzLotss.RemakePc;

internal sealed partial class PcModStudio
{
    internal static readonly (string Section, (string Keys, string Action)[] Rows)[] Shortcuts =
    [
        ("Studio",
        [
            ("Ctrl+S", "Save this editor"),
            ("F5", "Playtest with separate saves"),
            ("Ctrl+Z  /  Ctrl+Y", "Undo or redo an edit"),
            ("Ctrl+Shift+Z  /  Ctrl+Shift+Y", "Undo or redo a saved change"),
            ("Ctrl+C  /  Ctrl+V", "Copy and paste a map event, or a step"),
            ("Ctrl+P", "All tools"),
            ("Ctrl+K", "Find in project"),
            ("Ctrl+B", "Hide or show the project column"),
            ("Ctrl+N", "New project"),
            ("F1", "Keyboard shortcuts"),
        ]),
        ("Maps",
        [
            ("Drag", "Paint with the Paint, Block and Walkable tools"),
            ("Right-click  /  Right-drag", "Copy a tile, or a block of tiles to stamp"),
            ("Ctrl+wheel  /  Middle-drag", "Zoom at the pointer, or move around the map"),
            ("Double-click", "Open a building, NPC or exit in Select mode"),
            ("Shift+drag", "Erase an encounter zone"),
            ("Esc", "Cancel moving a house, tunnel or merchant"),
        ]),
        ("Lists",
        [
            ("Ctrl+F", "Search the focused picker list"),
            ("Enter", "Open the selected project item"),
            ("Delete", "Delete the selected project on the start screen"),
        ]),
    ];

    internal void ShowShortcuts(Action<Form>? capture = null)
    {
        using var form = new StudioForm
        {
            Text = "Keyboard shortcuts    /    F1",
            ClientSize = new(560, 680),
            MinimumSize = new(460, 300),
            StartPosition = FormStartPosition.CenterParent,
            Font = Body,
            BackColor = Ink,
            ForeColor = TextColor
        };
        var table = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 2,
            Padding = new(16, 8, 16, 12),
            BackColor = StudioUi.Panel
        };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        foreach (var (section, rows) in Shortcuts)
        {
            var heading = new Label
            {
                Text = section, AutoSize = true, ForeColor = Gold, Font = new Font(Body, FontStyle.Bold),
                Margin = new(0, table.Controls.Count == 0 ? 4 : 14, 0, 4)
            };
            table.Controls.Add(heading);
            table.SetColumnSpan(heading, 2);
            foreach (var (keys, action) in rows)
            {
                table.Controls.Add(new Label { Text = keys, AutoSize = true, ForeColor = Cyan, Margin = new(0, 2, 40, 2), UseMnemonic = false });
                table.Controls.Add(new Label { Text = action, AutoSize = true, ForeColor = TextColor, Margin = new(0, 2, 0, 2), UseMnemonic = false });
            }
        }
        var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = StudioUi.Panel };
        scroll.Controls.Add(table);
        var close = Tool("Close", () => form.Close(), Blue);
        var bar = Bar(close);
        bar.Dock = DockStyle.Bottom;
        form.Controls.AddRange([scroll, bar]);
        form.CancelButton = close;
        form.AcceptButton = close;
        form.HandleCreated += (_, _) => form.Height = Math.Min(form.Height, Screen.FromControl(this).WorkingArea.Height - S(40));
        if (capture != null) { capture(form); return; }
        form.ShowDialog(this);
    }
}
