using System.Text.Json;
using System.Windows.Forms;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakePc;

/// <summary>
/// Studio's clipboard: JSON under its own format, so a copied event or step
/// also pastes into another project or another Studio window.
/// </summary>
internal static class StudioClipboard
{
    internal const string EventFormat = "LotSS.Studio.Event", StepsFormat = "LotSS.Studio.Steps";
#if LOTSS_CHECKS
    // Checks keep their own clipboard and never touch the player's.
    private static (string Format, string Json)? held;
    internal static void Put(string format, string json) => held = (format, json);
    internal static string? Get(string format) => held is { } h && h.Format == format ? h.Json : null;
#else
    internal static void Put(string format, string json)
    {
        var data = new DataObject();
        data.SetData(format, json);
        data.SetText(json);
        Clipboard.SetDataObject(data, copy: true);
    }
    internal static string? Get(string format)
    {
        try { return Clipboard.GetDataObject()?.GetData(format) as string; }
        catch (System.Runtime.InteropServices.ExternalException) { return null; }
    }
#endif
    internal static T? Read<T>(string format) where T : class
    {
        if (Get(format) is not { } json) return null;
        try { return JsonSerializer.Deserialize<T>(json, PcModFiles.Json); }
        catch (JsonException) { return null; }
    }
}

internal sealed partial class PcMapEditor
{
    private bool StepsLocked => SelectedNpc is { Custom: false } || Hook?.Mode == "skip";

    // Ctrl+C copies the selected step when the step list has focus, otherwise the selected event.
    internal override bool Copy() => steps.Focused && CopyStep() || CopyEvent();

    private bool CopyStep()
    {
        if (steps.SelectedIndex < 0 || EventId == null || StepsLocked) return false;
        var step = Sequence[steps.SelectedIndex];
        StudioClipboard.Put(StudioClipboard.StepsFormat, JsonSerializer.Serialize(new[] { step }, PcModFiles.Json));
        Status.Text = $"Copied step {steps.SelectedIndex + 1}. Select a step in any event and press Ctrl+V to insert it after.";
        return true;
    }

    private bool CopyEvent()
    {
        if (CurrentEvent is not { } ev || !OnMap(ev)) return false;
        StudioClipboard.Put(StudioClipboard.EventFormat, JsonSerializer.Serialize(ev, PcModFiles.Json));
        Status.Text = $"Copied {ev.Id}. Point at a tile on any map and press Ctrl+V to place a copy.";
        return true;
    }

    // Ctrl+V inserts copied steps after the selected step, or places a copied event.
    internal override bool Paste()
    {
        if (index < 0) return false;
        if (StudioClipboard.Read<PcModStoryStep[]>(StudioClipboard.StepsFormat) is { Length: > 0 } copied && EventId != null)
        {
            if (StepsLocked) throw new InvalidOperationException("Choose a custom trigger in Edit NPC to add steps.");
            int at = steps.SelectedIndex + 1;
            var list = Sequence.ToList();
            list.InsertRange(Math.Clamp(at, 0, list.Count), copied);
            SaveSteps(list.ToArray(), Math.Clamp(at, 0, list.Count - 1));
            Status.Text = copied.Length == 1 ? $"Pasted the step as step {at + 1}." : $"Pasted {copied.Length} steps.";
            return true;
        }
        if (StudioClipboard.Read<PcModFieldEvent>(StudioClipboard.EventFormat) is not { } source) return false;
        int target = hover >= 0 ? hover : CellAt(new(canvas.ClientSize.Width / 2, canvas.ClientSize.Height / 2));
        if (FreeTileNear(target) is not { } cell)
            throw new InvalidDataException("There is no free tile near here. Point at open ground and paste again.");
        PlaceCopy(source, cell);
        return true;
    }

    private void PlaceCopy(PcModFieldEvent source, int cell)
    {
        int x = cell % Columns * 16 + 8, y = cell / Columns * 16 + 8;
        var ev = source with
        {
            Id = CopyId(source.Id),
            Map = Field?.Id ?? content.Data.InitialSpawn.Map,
            Location = Field == null ? Area.Id : null,
            Door = Door,
            X = x,
            Y = y,
            Requires = story.Field.Any(e => e.Id == source.Requires) ? source.Requires : null,
            Route = MovedRoute(source, x, y),
        };
        // Fighter sprites only stand on custom maps.
        if (ev.Location == null && !EventSprites.Contains(ev.Image)) ev = ev with { Image = "story/departure/pod" };
        if (ev.Location == null) ev = ev with { FacePlayer = false };
        Commit(story with { Field = [.. story.Field, ev] });
        EventId = ev.Id;
        ShowSteps();
        Status.Text = $"Placed {ev.Id} at {x}, {y}. Ctrl+Z removes it.";
    }

    // A patrol keeps its shape around the new spot, or is dropped if it would leave the map.
    private PcPatrol? MovedRoute(PcModFieldEvent source, int x, int y)
    {
        if (source.Route is not { } route || Field != null) return null;
        int dx = x - source.X, dy = y - source.Y;
        var points = route.Points.Select(p => new PcWaypoint(p.X + dx, p.Y + dy)).ToArray();
        return points.All(p => p.X >= 0 && p.Y >= 0 && p.X < Columns * 16 && p.Y < Rows * 16) ? route with { Points = points } : null;
    }

    private string CopyId(string id)
    {
        string root = System.Text.RegularExpressions.Regex.Replace(id, "-copy(-[0-9]+)?$", "");
        bool Taken(string name) => story.Field.Any(e => e.Id == name) || story.Campaign.Any(h => h.Id == name) ||
            story.Residents?.Any(r => r.Key == name) == true || name == PcModStoryBook.Ending;
        for (int n = 1; n < PcModStoryBook.FieldLimit; n++)
        {
            string name = root[..Math.Min(root.Length, 52)] + (n == 1 ? "-copy" : "-copy-" + n);
            if (PcModFiles.ValidId(name) && !Taken(name)) return name;
        }
        return NextId();
    }

    // The nearest tile to the pointer, spiralling out, that has room for an event.
    private int? FreeTileNear(int cell)
    {
        if (cell < 0) cell = Rows / 2 * Columns + Columns / 2;
        int cx = cell % Columns, cy = cell / Columns;
        for (int r = 0; r <= 8; r++)
            for (int dy = -r; dy <= r; dy++)
                for (int dx = -r; dx <= r; dx++)
                {
                    if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != r) continue;
                    int x = cx + dx, y = cy + dy;
                    if (x < 0 || y < 0 || x >= Columns - 1 || y >= Rows - 1) continue;
                    if (OpenForEvent(y * Columns + x)) return y * Columns + x;
                }
        return null;
    }

    private bool OpenForEvent(int cell)
    {
        int x = cell % Columns * 16 + 8, y = cell / Columns * 16 + 8;
        if (story.Field.Any(s => OnMap(s) && s.X / 16 == x / 16 && s.Y / 16 == y / 16)) return false;
        if (PlacementList().Any(n => !n.Removed && Math.Abs(n.X - x) <= 12 && Math.Abs(n.Y - y) <= 12)) return false;
        if (Field != null) return true;
        return !Area.Blocked[cell] && !(Math.Abs(Area.StartX - x) < 14 && Math.Abs(Area.StartY - y) < 14) &&
            !Area.Scenery.Any(o => Math.Abs(o.X - x) < o.HalfWidth && Math.Abs(o.Y - y) < o.HalfHeight);
    }
}
