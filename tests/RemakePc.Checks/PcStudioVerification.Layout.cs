using System.Drawing;
using System.Reflection;
using System.Text.Json;
using System.Windows.Forms;
using DbzLotss.RemakeRuntime;
using static DbzLotss.RemakePc.StudioUi;

namespace DbzLotss.RemakePc;

internal sealed partial class PcModStudio
{
    // Studio keeps its window, columns, map panels, zoom and last page in a layout file.
    internal static void VerifyLayout(PcContent content, string root, string folder, string output, Action<bool, string> check)
    {
        string dir = Path.Combine(output, "layout");
        string file = Path.Combine(dir, "studio-layout.json");
        try
        {
            PcStudioLayout.File = file;
            var area = Screen.PrimaryScreen!.WorkingArea;
            var window = new Rectangle(area.X + 60, area.Y + 50, Math.Min(S(1300), area.Width - 80), Math.Min(S(800), area.Height - 70));
            string node;
            using (var studio = new PcModStudio(content, false, true, folder, root))
            {
                check(studio.StartPosition == FormStartPosition.CenterScreen && studio.ProjectsShown, "A missing layout file changed the default layout.");
                studio.WindowState = FormWindowState.Normal;
                studio.Bounds = window;
                studio.InitializeForChecks(folder);
                check(studio.section == "Maps", "Studio did not open Maps first.");
                var rook = Walk(studio.tree.Nodes).First(n => n.Tag is ValueTuple<string, string>("Maps", "@rook"));
                studio.OpenNode(rook);
                var map = (PcMapEditor)studio.page!;
                map.ArrangeForLayoutCheck(zoom: 4, inspector: 330, events: 240, hideSteps: false);
                // Opening an event shows its steps, so hide the panel on a map.
                var relay = Walk(studio.tree.Nodes).First(n => n.Tag is ValueTuple<string, string>("Maps", "relay"));
                studio.OpenNode(relay);
                node = relay.Name;
                map.ArrangeForLayoutCheck(zoom: 4, inspector: 330, events: null, hideSteps: true);
                studio.explorer.Width = S(260);
                studio.ShowProjects(false);
                studio.SaveLayout();
            }
            var saved = JsonSerializer.Deserialize<PcStudioLayout>(File.ReadAllText(file))!;
            check(saved.Window!.SequenceEqual([window.X, window.Y, window.Width, window.Height]) && !saved.Maximized &&
                saved.ProjectsHidden && saved.ProjectWidth == 260 && saved.InspectorWidth == 330 && saved.EventHeight == 240 &&
                saved.StepsHidden && saved.MapZoom == 4 && saved.Pages[folder].SequenceEqual(["Maps", node]),
                "The layout file did not record the Studio layout: " + File.ReadAllText(file));
            using (var again = new PcModStudio(content, false, true, folder, root))
            {
                check(again.StartPosition == FormStartPosition.Manual && again.Bounds == window && again.WindowState == FormWindowState.Normal,
                    $"Studio reopened at {again.Bounds} instead of {window}.");
                check(!again.ProjectsShown && again.explorer.Width == S(260), "Studio forgot the project column.");
                again.InitializeForChecks(folder);
                var map = again.page as PcMapEditor;
                check(again.section == "Maps" && again.lastTarget == node && map?.LayoutState() is (4, var inspector, 240, true, "relay") &&
                    inspector == S(330), $"Studio did not reopen relay with the saved map layout: {map?.LayoutState()}.");
                again.OpenPage("Dialogue");
                again.SaveLayout();
            }
            saved = JsonSerializer.Deserialize<PcStudioLayout>(File.ReadAllText(file))!;
            check(saved.Pages[folder][0] == "Dialogue", "Studio did not remember the Dialogue page.");
            using (var third = new PcModStudio(content, false, true, folder, root))
            {
                third.InitializeForChecks(folder);
                check(third.section == "Dialogue", "Studio did not reopen the Dialogue page.");
            }

            // A damaged file or a window left on a missing monitor falls back to the defaults.
            foreach (var (name, text) in new[]
            {
                ("damaged.json", "{ not json"),
                ("offscreen.json", "{\"Window\":[-30000,-30000,1200,800],\"Maximized\":true}"),
            })
            {
                PcStudioLayout.File = Path.Combine(dir, name);
                File.WriteAllText(PcStudioLayout.File, text);
                using var fallback = new PcModStudio(content, false, true, folder, root);
                check(fallback.StartPosition == FormStartPosition.CenterScreen && fallback.ProjectsShown &&
                    fallback.explorer.Width == S(218), $"Studio did not fall back to the default layout for {name}.");
            }
        }
        finally { PcStudioLayout.File = null; }
    }
}

internal sealed partial class PcMapEditor
{
    internal void ArrangeForLayoutCheck(int zoom, int inspector, int? events, bool hideSteps)
    {
        scale.SelectedIndex = zoom;
        const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
        var moved = typeof(Splitter).GetMethod("OnSplitterMoved", hidden)!;
        var side = Controls.OfType<Splitter>().Single(s => s.Dock == DockStyle.Right);
        Controls.OfType<Panel>().Single(p => p.Dock == DockStyle.Right && p != encounterPanel).Width = S(inspector);
        moved.Invoke(side, [new SplitterEventArgs(0, 0, 0, 0)]);
        if (events is { } height)
        {
            eventPanel.Height = S(height);
            moved.Invoke(eventDivider, [new SplitterEventArgs(0, 0, 0, 0)]);
        }
        if (hideSteps) InvokeOnClick(toggleSteps, EventArgs.Empty);
    }

    internal (int Zoom, int Inspector, int? Events, bool StepsHidden, string Map) LayoutState() =>
        (scale.SelectedIndex, Controls.OfType<Panel>().Single(p => p.Dock == DockStyle.Right && p != encounterPanel).Width,
            eventHeight, collapsed, maps.Text);
}
