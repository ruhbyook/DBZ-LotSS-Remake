using System.Drawing;
using System.Windows.Forms;
using DbzLotss.RemakeRuntime;
using static DbzLotss.RemakePc.StudioUi;

namespace DbzLotss.RemakePc;

internal sealed partial class PcMapEditor
{
    private const int EncounterTool = 9, InspectZone = -2, EraseZone = -1;
    private readonly Panel encounterPanel = new() { Dock = DockStyle.Right, Width = 264, AutoScroll = true, BackColor = StudioUi.Panel };
    private readonly StudioPicker zoneBrush = Pick(230), zoneScope = Pick(230);
    private readonly Label zoneSummary = Note(""), zoneSwatch = new();
    private ToolStripItem encounterButton = null!;
    private Button editZone = null!, deleteZone = null!, fillZone = null!, editRegion = null!;
    private bool draggingZone;
    private int[] regionIds = [], brushIds = [];
    private int BrushId => (uint)zoneBrush.SelectedIndex < brushIds.Length ? brushIds[zoneBrush.SelectedIndex] : InspectZone;
    private int RegionId => zoneScope.SelectedIndex > 0 ? regionIds[zoneScope.SelectedIndex-1] : -1;
    private PcModEncounterLayer? Layer => story.Encounters?.FirstOrDefault(l => l.Map == maps.Text);
    private PcModZone? SelectedZone => Layer?.Zones.FirstOrDefault(z => z.Id == BrushId);
    private static readonly Color[] zoneColors = [Color.DeepSkyBlue,Color.Orange,Color.Orchid,Color.Turquoise,
        Color.Salmon,Color.YellowGreen,Color.CornflowerBlue,Color.HotPink,Color.Khaki];

    private void BuildEncounterPanel()
    {
        void Put(Control c,int x,int y,int width,int height = 30)
        {
            c.Dock = DockStyle.None; c.AutoSize = false; c.SetBounds(x,y,width,height);
            encounterPanel.Controls.Add(c);
        }
        Put(Heading("Encounter brush"),4,0,240,32);
        Put(zoneBrush,12,39,228,27);
        Put(Tool("New zone",() => OpenZone(null),Blue),12,73,92);
        Put(editZone = Tool("Edit",() => OpenZone(SelectedZone)),108,73,54);
        Put(deleteZone = Tool("Remove",RemoveZone),166,73,74);
        Put(Heading("Fill an area"),4,114,240,32);
        Put(zoneScope,12,153,228,27);
        Put(fillZone = Tool("Apply brush",FillArea),12,187,110);
        Put(editRegion = Tool("Edit region",EditRegion),126,187,114);
        Put(Tool("Item drops...",EditDrops,Blue),12,228,228);
        Put(zoneSwatch,12,278,12,14);
        Put(zoneSummary,32,275,206,238);
        zoneBrush.DropDownWidth = zoneScope.DropDownWidth = 340;
        zoneBrush.SelectedIndexChanged += (_,_) => { ZoneSummary(); Hint(); canvas.Invalidate(); };
        zoneScope.SelectedIndexChanged += (_,_) => ZoneSummary();
    }

    private void RefreshZones(int brushId = InspectZone,int regionId = -1)
    {
        var zones = Layer?.Zones ?? [];
        brushIds = [InspectZone,EraseZone,0,..zones.Select(z => z.Id)];
        zoneBrush.Items.Clear();
        zoneBrush.Items.AddRange(["Inspect / sample","Erase override","Safe zone",..zones.Select(z => z.Name)]);
        regionIds = Field?.Regions.Select(r => r.Region).Distinct().Order().ToArray() ?? [];
        zoneScope.Items.Clear();
        zoneScope.Items.AddRange(["Whole map",..regionIds.Select(i => "Campaign region " + i)]);
        zoneScope.SelectedIndex = Array.IndexOf(regionIds,regionId)+1;
        zoneBrush.SelectedIndex = Math.Max(0,Array.IndexOf(brushIds,brushId));
        ZoneSummary();
    }

    private int RegionFor(int cell) => Field is {} f && cell >= 0
        ? PcModEncounterLayer.RegionAt(f,cell%Columns*16+8,cell/Columns*16+8)?.Region ?? -1 : -1;

    private string EnemyName(PcModEnemy e) => e.Fighter != null
        ? $"{cast.First(c => c.Id == e.Fighter).Name} L{e.Level}" : content.CampaignData.Actor(e.Actor!.Value).Name;

    private PcModFormation[] OriginalGroups(int region)
    {
        var source = Field?.Regions.FirstOrDefault(r => r.Region == region);
        if (source == null || source.Rate == 0 || region == 0) return [];
        var groups = PcModStoryBook.AvailableEncounters(content.CampaignData).ToDictionary(e => e.Id);
        return source.Groups.Where(groups.ContainsKey).GroupBy(id => id).Select(g =>
            new PcModFormation(g.Count(),groups[g.Key].Slots.OfType<int>().Select(id => new PcModEnemy(id)).ToArray())).ToArray();
    }

    private static Color ZoneColor(int? id,int region) => id == 0 ? Color.MediumSpringGreen :
        id > 0 ? zoneColors[(id.Value-1)%zoneColors.Length] :
        region > 0 ? zoneColors[(region+1)%zoneColors.Length] : Color.Gray;

    private void ZoneSummary()
    {
        if (index < 0 || zoneScope.SelectedIndex < 0 || zoneBrush.SelectedIndex < 0) return;
        var zone = SelectedZone;
        editZone.Enabled = deleteZone.Enabled = zone != null;
        fillZone.Enabled = BrushId != InspectZone;
        editRegion.Enabled = RegionId >= 0;
        var id = BrushId == InspectZone ? Layer?.Regions.GetValueOrDefault(RegionId,Layer.Default ?? -1) ?? -1 : BrushId;
        if (id > 0) zone = Layer?.Zones.FirstOrDefault(z => z.Id == id);
        zoneSwatch.BackColor = ZoneColor(id,RegionId);
        string Info(PcModFormation g,int total) =>
            $"{100.0*g.Weight/total:0.#}%   {string.Join(", ",g.Members.Select(EnemyName))}";
        string Summary(PcModFormation[] groups) => string.Join("\n",groups.Take(7).Select(g => Info(g,groups.Sum(x => x.Weight)))) +
            (groups.Length > 7 ? $"\n+ {groups.Length-7} more groups" : "");
        zoneSummary.Text = BrushId == EraseZone ? "Drag to erase tile edits. Apply to the whole map to restore all encounters and keep your brushes." :
            id == 0 ? "Safe zone\nNo random battles. Scripted events still run." :
            zone != null ? $"{zone.Name}\n{zone.Chance}% per check\n\n{Summary(zone.Groups)}" :
            RegionId >= 0 && OriginalGroups(RegionId) is { Length: > 0 } original ? $"Original region {RegionId}\nCampaign frequency\n\n{Summary(original)}" :
            RegionId >= 0 ? "No regular encounters here. Edit this region to add them." :
            "Click a tile to inspect it.\n\nCreate a zone and drag to paint, or apply a brush to an entire area.\n\nGreen marks safe tiles. Muted colors show campaign regions.";
    }

    private string EncounterHint()
    {
        if (!encounterButton.Enabled) return "Choose a campaign field, cave or custom map.";
        int region = RegionFor(hover);
        var id = Layer?.At(hover,region);
        string current = hover < 0 ? zoneBrush.Text : id == 0 ? "Safe zone" : id > 0 ? Layer!.Zones.First(z => z.Id == id).Name :
            region > 0 ? "Campaign region " + region : "No random battles";
        return current + (BrushId == InspectZone ? "   /   Click to inspect. Choose a brush to paint." :
            "   /   Drag to paint. Right-click samples. Shift erases.");
    }

    private void DrawZones(Graphics g,Point at,int u,int x0,int y0,int cols,int rows)
    {
        var layer = Layer;
        var labeled = new HashSet<(int?,int)>();
        var brushes = new Dictionary<(int?,int),SolidBrush>();
        var edges = new Dictionary<(int?,int),Pen>();
        (int? Id,int Region) Key(int x,int y)
        {
            if (x < 0 || y < 0) return (-1,-1);
            int k = y*Columns+x, region = RegionFor(k);
            int? id = layer?.At(k,region);
            return (id,id == null ? region : -1);
        }
        for (int y=y0;y<y0+rows;y++)
        for (int x=x0;x<x0+cols;x++)
        {
            var key = Key(x,y);
            if (!brushes.TryGetValue(key,out var color))
            {
                var shade = ZoneColor(key.Id,key.Region);
                brushes[key] = color = new SolidBrush(Color.FromArgb(key.Id == null ? 48 : 112,shade));
                edges[key] = new Pen(shade,S(2f));
            }
            int px=at.X+x*u, py=at.Y+y*u;
            g.FillRectangle(color,px,py,u,u);
            if (Key(x-1,y) != key) g.DrawLine(edges[key],px,py,px,py+u);
            if (Key(x,y-1) != key) g.DrawLine(edges[key],px,py,px+u,py);
            if (px >= at.X && px >= 0 && py >= 0 && px < canvas.ClientSize.Width-S(64) && py < canvas.ClientSize.Height-S(24) && labeled.Add(key))
            {
                string name = key.Id == 0 ? "Safe" : key.Id > 0 ? layer!.Zones.First(z => z.Id == key.Id).Name :
                    key.Region > 0 ? "Region " + key.Region : "None";
                TextRenderer.DrawText(g,name,Small,new Rectangle(px+S(3),py+S(3),7*u,S(18)),Color.White,Ink,
                    TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
            }
        }
        foreach (var b in brushes.Values) b.Dispose();
        foreach (var p in edges.Values) p.Dispose();
    }

    private void SaveLayer(PcModEncounterLayer layer,int brushId,bool validate = true)
    {
        var layers = (story.Encounters ?? []).Where(l => l.Map != layer.Map).ToList();
        if (layer.Zones.Length != 0 || layer.Tiles.Count != 0 || layer.Regions.Count != 0 || layer.Default != null)
            layers.Add(layer);
        var next = story with { Encounters = layers.Count == 0 ? null : layers.ToArray() };
        if (validate) library.SaveStory(root,file,next,validateOnly:true);
        Commit(next);
        if (validate) RefreshZones(brushId,RegionId);
    }

    private void PaintZone(int cell, MouseButtons button,bool erase)
    {
        if (!encounterButton.Enabled) return;
        draggingZone = button == MouseButtons.Left && (erase || BrushId != InspectZone);
        var layer = Layer ?? new(maps.Text);
        int region = RegionFor(cell);
        int id = erase ? EraseZone : BrushId;
        if (button == MouseButtons.Right || id == InspectZone)
        {
            zoneScope.SelectedIndex = Array.IndexOf(regionIds,region)+1;
            zoneBrush.SelectedIndex = Array.IndexOf(brushIds,layer.At(cell,region) ?? InspectZone);
            return;
        }
        if (button != MouseButtons.Left) return;
        if (layer.Tiles.GetValueOrDefault(cell,EraseZone) == id) return;
        if (!stroke) layer = layer with { Tiles = new(layer.Tiles) };
        if (id == EraseZone)
            layer.Tiles.Remove(cell);
        else
            layer.Tiles[cell] = id;
        if (!stroke) SaveLayer(layer,id,validate:false);
        stroke = true;
        canvas.Invalidate();
    }

    private PcModEncounterLayer Fill(PcModEncounterLayer layer,int? id,int region)
    {
        if (region < 0) return layer with { Default = id, Regions = [], Tiles = [] };
        var regions = new Dictionary<int,int>(layer.Regions);
        if (id == null) regions.Remove(region); else regions[region] = id.Value;
        return layer with { Regions = regions, Tiles = layer.Tiles.Where(p => RegionFor(p.Key) != region).ToDictionary() };
    }

    private void FillArea()
    {
        if (BrushId == InspectZone) return;
        SaveLayer(Fill(Layer ?? new(maps.Text),BrushId == EraseZone ? null : BrushId,RegionId),BrushId);
        Status.Text = "Area updated. Ctrl+Z undoes the fill.";
    }

    private void RemoveZone()
    {
        if (SelectedZone is not {} zone || Layer is not {} layer) return;
        SaveLayer(layer with { Zones = layer.Zones.Where(z => z != zone).ToArray(),
            Default = layer.Default == zone.Id ? null : layer.Default,
            Tiles = layer.Tiles.Where(p => p.Value != zone.Id).ToDictionary(),
            Regions = layer.Regions.Where(p => p.Value != zone.Id).ToDictionary() },InspectZone);
        Status.Text = "Zone and its placements removed. Ctrl+Z restores them.";
    }

    private void EditRegion()
    {
        if (RegionId < 0) return;
        var existing = Layer?.Regions.GetValueOrDefault(RegionId);
        OpenZone(Layer?.Zones.FirstOrDefault(z => z.Id == existing),RegionId);
    }

    private void OpenZone(PcModZone? existing,int region = -1)
    {
        var zones = Layer?.Zones ?? [];
        int id = existing?.Id ?? Enumerable.Range(1,zones.Length+1).First(n => zones.All(z => z.Id != n));
        var groups = OriginalGroups(region);
        var zone = existing ?? new PcModZone(id,region < 0 ? "Zone " + id : "Region " + region,25,groups);
        using var dialog = new PcEncounterDialog(content.CampaignData,cast,root,zone,region >= 0);
        BeforeApply(dialog,dialog,()=>StoreZone(dialog.Result,region));
        dialog.ShowDialog(this);
    }

    private void StoreZone(PcModZone zone,int region)
    {
        var layer = Layer ?? new(maps.Text);
        if (layer.Zones.Any(z => z.Id != zone.Id && z.Name.Equals(zone.Name,StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException("Choose a different name for this zone.");
        layer = layer with { Zones = [..layer.Zones.Where(z => z.Id != zone.Id),zone] };
        if (region >= 0)
            layer = layer with { Regions = new(layer.Regions) { [region] = zone.Id } };
        SaveLayer(layer,zone.Id);
    }
}
