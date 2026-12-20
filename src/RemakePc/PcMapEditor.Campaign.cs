using System.Windows.Forms;
using DbzLotss.RemakeRuntime;
using static DbzLotss.RemakePc.StudioUi;

namespace DbzLotss.RemakePc;

internal sealed partial class PcMapEditor
{
    private PcModMapPatch? Patch => story.MapPatches?.FirstOrDefault(p => p.Map == Field?.Id);
    private PcModMapPatch? previewPatch;
    private PcMap? previewMap;
    private PcModHouse[]? previewHouses;
    private PcMap? previewSource;

    private PcMap CampaignPreview(PcMap source)
    {
        var patch = Patch;
        if (previewMap == null || previewSource != source || !ReferenceEquals(previewPatch, patch) ||
            previewHouses != story.Houses)
        {
            previewSource = source;
            previewHouses = story.Houses;
            previewMap = PcModHouse.ApplyEdits(patch?.Apply(source) ?? source,story.Houses ?? []);
            previewPatch = patch;
        }
        return previewMap;
    }

    private PcModWorldOrigin CampaignStart(PcMap source)
    {
        var initial = content.CampaignData.InitialSpawn;
        return Patch?.Start ?? (source.Id == initial.Map ? new(initial.X, initial.Y) : new(source.SpawnX, source.SpawnY));
    }

    private void SetPatch(PcModMapPatch patch)
    {
        var patches = (story.MapPatches ?? []).Where(p => p.Map != patch.Map).Append(patch).ToArray();
        Commit(story with { MapPatches = patches });
        Hint();
    }

    private void PaintCampaign(PcMap source, int cell, int x, int y)
    {
        var patch = Patch ?? new PcModMapPatch(source.Id);
        if (mode.SelectedIndex == 4)
        {
            MoveStart(source, patch, x, y);
            return;
        }
        PaintTile(cell, brush);
        canvas.Invalidate();
    }

    // Paint, block or clear one campaign tile. Shift restores the original.
    private void PaintCampaignTile(PcMap source, int cell, int tile)
    {
        var patch = Patch ?? new PcModMapPatch(source.Id);
        bool restore = (ModifierKeys & Keys.Shift) != 0;
        var start = CampaignStart(source);
        if (!restore && mode.SelectedIndex == 2 && start.X / 16 == cell % Columns && start.Y / 16 == cell / Columns)
        {
            Status.Text = "Move the start before blocking this tile.";
            return;
        }
        // A drag is one undo step. Only mutate dictionaries owned by this stroke.
        if (!stroke)
        {
            patch = patch with { Tiles = new(patch.Tiles), Blocked = new(patch.Blocked) };
            SetPatch(patch);
            stroke = true;
        }
        if (mode.SelectedIndex == 1)
        {
            if (restore || canonical[tile] == canonical[cell]) patch.Tiles.Remove(cell);
            else patch.Tiles[cell] = tile;
        }
        else
        {
            walls.Checked = true;
            if (restore) patch.Blocked.Remove(cell);
            else patch.Blocked[cell] = mode.SelectedIndex == 2;
        }
        previewMap = null;
        cache = null;
    }

    private void MoveStart(PcMap source, PcModMapPatch patch, int x, int y)
    {
        if (x < 6 || y < 8 || x >= source.Width - 6 || y >= source.Height - 8 ||
            !PcFieldTerrain.AllowsTerrain(CampaignPreview(source), x, y, false, 0) ||
            PlacementList().Any(n => !n.Removed && Math.Abs(n.X - x) < n.HalfWidth && Math.Abs(n.Y - y) < n.HalfHeight) ||
            CampaignPreview(source).Objects.Any(o => Math.Abs(o.X - x) < o.HalfWidth && Math.Abs(o.Y - y) < o.HalfHeight))
        {
            Status.Text = "Choose open ground inside the map. Use Walkable to clear a wall.";
            return;
        }
        SetPatch(patch with { Start = new(x, y) });
        Status.Text = "Default start updated. Existing saves and scripted entrances keep their positions.";
    }

    private void CampaignSettings(PcMap source)
    {
        var start = CampaignStart(source);
        var x = Number(0, source.Width, start.X);
        var y = Number(0, source.Height, start.Y);
        var reset = Toggle("Restore original tiles, walls and start");
        using var prompt = Prompt($"Campaign {source.Id}", ("Start X (pixels)", x), ("Start Y (pixels)", y), ("Reset map", reset));
        if (prompt.ShowDialog(this) != DialogResult.OK) return;
        if (reset.Checked)
        {
            if (Patch == null) return;
            var keep = story.MapPatches!.Where(p => p.Map != source.Id).ToArray();
            Commit(story with { MapPatches = keep.Length == 0 ? null : keep });
            Hint();
        }
        else if (x.Value != start.X || y.Value != start.Y)
            MoveStart(source, Patch ?? new(source.Id), (int)x.Value, (int)y.Value);
    }
}
