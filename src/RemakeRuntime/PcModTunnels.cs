using System.Text.Json.Serialization;

namespace DbzLotss.RemakeRuntime;

// Project IDs cannot contain spaces, so "Campaign N" cannot alias a project map.
public sealed record PcTunnelPoint(string Map, int X, int Y)
{
    public static PcTunnelPoint Campaign(int map, int x, int y) => new("Campaign " + map,x,y);
    public bool Near(int x, int y, int radius = 8) =>
        Math.Abs((long)X-x) <= radius && Math.Abs((long)Y-y) <= radius;
    public override string ToString() => $"{Map} ({X}, {Y})";
}

// Each end owns its outgoing trip. A removed campaign end keeps its original key.
public sealed record PcModTunnel(string Id, PcTunnelPoint From, PcTunnelPoint To, string? Image)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Removed { get; init; }
}

public sealed class PcTunnelNetwork
{
    public Dictionary<string,PcModTunnel> Originals { get; } = [];
    public Dictionary<string,PcModTunnel> Ends { get; } = [];
    private readonly Dictionary<string,PcWarp> triggers = [];
    private readonly Dictionary<string,PcFieldMarker> artwork = [];
    private readonly Dictionary<string,PcModTunnel[]> local;
    private readonly Dictionary<string,PcFieldMarker[]> markers = [];
    private readonly PcFieldMarkersData? bank;

    public PcTunnelNetwork(PcGameData data, PcModTunnel[]? edits)
    {
        bank = data.FieldMarkers;
        foreach (var map in data.Maps)
        for (int i = 0; i < map.Warps.Length; i++)
        {
            var warp = map.Warps[i];
            string id = $"warp-{map.Id}-{i}";
            var marker = bank?.Maps[map.Id].FirstOrDefault(m =>
                Math.Abs(m.X-warp.X) <= 8 && Math.Abs(m.Y-warp.Y) <= 12);
            if (marker != null) artwork.Add(id,marker);
            triggers.Add(id,warp);
            Originals[id] = Ends[id] = new(id,PcTunnelPoint.Campaign(map.Id,warp.X,warp.Y),
                PcTunnelPoint.Campaign(warp.DestinationMap,warp.DestinationX,warp.DestinationY),marker?.Image);
        }
        if (edits is { Length: > 512 }) throw new InvalidDataException("Use up to 512 tunnel edits.");
        var ids = new HashSet<string>();
        foreach (var t in edits ?? [])
        {
            if (t == null || !PcModFiles.ValidId(t.Id) || !ids.Add(t.Id) ||
                string.IsNullOrEmpty(t.From?.Map) || string.IsNullOrEmpty(t.To?.Map) ||
                t.Image != null && bank?.Images.ContainsKey(t.Image) != true ||
                (t.Removed || t.Id.StartsWith("warp-",StringComparison.Ordinal)) && !Originals.ContainsKey(t.Id))
                throw new InvalidDataException("Check tunnel IDs, maps and entrance graphics.");
            Ends[t.Id] = t.Removed ? Originals[t.Id] with { Removed = true } : t;
        }
        local = Ends.Values.Where(t => !t.Removed).GroupBy(t => t.From.Map).ToDictionary(g => g.Key,g => g.ToArray());
    }

    public PcModTunnel[] On(string map) => local.GetValueOrDefault(map) ?? [];

    // Original arrivals are offset from the matching trigger. Some maps have
    // extra one-way exits to the same field, so require a match in both directions.
    private bool LeadsTo(PcModTunnel a, PcModTunnel b) => a.To == b.From ||
        a.To.Map == b.From.Map && a.To.Near(b.From.X,b.From.Y,16) &&
        Originals.GetValueOrDefault(b.Id)?.From == b.From &&
        (Originals.GetValueOrDefault(a.Id)?.To == a.To || ReturnPoint(b) == a.To);

    public PcTunnelPoint ReturnPoint(PcModTunnel end)
    {
        if (OriginalTrigger(end) == null) return end.From;
        var original = Originals[end.Id];
        return Originals.Values.FirstOrDefault(o => original.To.Map == o.From.Map && o.To.Map == original.From.Map &&
            original.To.Near(o.From.X,o.From.Y,16) && original.From.Near(o.To.X,o.To.Y,16))?.To ?? end.From;
    }

    public PcModTunnel? Mate(PcModTunnel t) => t.Removed ? null :
        On(t.To.Map).FirstOrDefault(b => b.Id != t.Id && LeadsTo(t,b) && LeadsTo(b,t));

    public PcWarp? OriginalTrigger(PcModTunnel t) =>
        Originals.GetValueOrDefault(t.Id)?.From == t.From ? triggers[t.Id] : null;

    public PcFieldMarker[] Markers(string map)
    {
        if (markers.TryGetValue(map,out var cached)) return cached;
        if (On(map).Length == 0) return [];
        var result = new List<PcFieldMarker>();
        foreach (var t in On(map))
        {
            if (t.Image == null) continue;
            if (artwork.TryGetValue(t.Id,out var original) && original.Image == t.Image && OriginalTrigger(t) != null)
                result.Add(original);
            else
            {
                var image = bank!.Images[t.Image].Image;
                int y = t.From.Y + image.OriginY - image.Height;
                result.Add(new(result.Count,image.Height <= 8 ? 1 : 0,t.From.X,y,t.Image));
            }
        }
        return markers[map] = result.ToArray();
    }

    public void DrawProject(string map, byte[] pixels, int width, int height, int left, int top)
    {
        foreach (var m in Markers(map))
        {
            var sprite = bank!.Images[m.Image];
            PcModMap.Paint(pixels,width,height,sprite.Image,sprite.Pixels,m.X-left,m.Y-top,false);
        }
    }

    internal void InstallMarkers(PcGameData data)
    {
        if (bank == null) return;
        var copy = new PcFieldMarkersData { Images = bank.Images, Maps = new(bank.Maps) };
        foreach (var map in data.Maps)
            copy.Maps[map.Id] = Markers("Campaign " + map.Id);
        data.FieldMarkers = copy;
    }
}

public sealed partial class PcModStoryBook
{
    internal PcTunnelNetwork? Tunnels { get; private set; }

    private void IndexTunnels(PcGameData data,PcModStory story)
    {
        if (story.Tunnels is not { Length: > 0 }) return;
        var routes = Tunnels!;
        foreach (var t in story.Tunnels.Where(t => !t.Removed))
        {
            var original = routes.Originals.GetValueOrDefault(t.Id);
            if (original != null && original.From.Map != t.From.Map)
                throw new InvalidDataException("Move a campaign entrance within its own map or change its destination.");
            if (t.From != original?.From)
            {
                Check(t.From);
                if (routes.On(t.From.Map).Any(o => o.Id != t.Id && o.From.Near(t.From.X,t.From.Y,15)))
                    throw new InvalidDataException("Choose a tile clear of other tunnel entrances.");
            }
            if (t.To != original?.To)
            {
                // A redirected stock return can still use the original safe landing.
                var mate = routes.Mate(t);
                if (mate == null || routes.OriginalTrigger(mate) == null || routes.ReturnPoint(mate) != t.To) Check(t.To);
            }
            if (t.From.Map == t.To.Map && t.From.Near(t.To.X,t.To.Y,15))
                throw new InvalidDataException("Choose a different tile for the other end.");
        }

        void Check(PcTunnelPoint p)
        {
            int x = p.X, y = p.Y;
            bool Near(int px,int py) => p.Near(px,py,14);
            bool valid = false;
            if (Maps.TryGetValue(p.Map,out var area))
                valid = area.Open(x,y) && !Near(area.StartX,area.StartY) &&
                    !(area.Interior && Near(area.StartX,area.StartY+PcModHouse.ExitOffset)) &&
                    !area.Scenery.Any(s => Near(s.X,s.Y));
            else if (data.Maps.FirstOrDefault(m => m.Id < 48 && p.Map == "Campaign " + m.Id) is {} source)
            {
                var map = patchedMaps.GetValueOrDefault(source.Id) ?? source;
                var spawn = patchedStart ?? data.InitialSpawn;
                valid = x >= 16 && y >= 16 && x <= map.Width-16 && y <= map.Height-16 &&
                    PcFieldTerrain.AllowsTerrain(map,x,y,false,0) &&
                    Enumerable.Range(0,4).Any(d => PcFieldTerrain.CanStep(map,x,y,false,d)) &&
                    !(spawn.Map == map.Id && Near(spawn.X,spawn.Y)) &&
                    !map.Objects.Any(o => o.HouseEdit?.Removed != true && p.Near(o.X,o.Y,Math.Max(16,Math.Max(o.HalfWidth,o.HalfHeight)))) &&
                    !map.Npcs.Any(n => !Residents.ContainsKey($"npc-map-{map.Id}-{n.Id}") && Near(n.X,n.Y)) &&
                    !Residents.Values.Any(n => n.Map == map.Id && !n.Removed && Near(n.X,n.Y));
            }
            if (!valid || story.Field.Any(e => (e.Location ?? "Campaign " + e.Map) == p.Map && Near(e.X,e.Y)) ||
                Houses.Any(h => (h.Location ?? "Campaign " + h.Map) == p.Map &&
                    (p.Near(h.X,h.Y,16) || Near(h.X,h.Y+PcModHouse.Threshold))))
                throw new InvalidDataException($"Choose open ground away from starts, buildings, NPCs and events on {p.Map}.");
        }
    }
}

public sealed partial class PcSave
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ModTunnelContact { get; set; }
}

public sealed partial class PcSession
{
    private bool TryTunnel(PcTunnelNetwork routes)
    {
        if (State.Flying || State.ModEvent != null) return false;
        string map = State.ModLocation?.Id ?? "Campaign " + State.Map;
        bool Hit(PcModTunnel t) => routes.OriginalTrigger(t) is {} w
            ? FieldWarpHit(State.Map,w) : t.From.Near(State.X,State.Y,7);
        // Keep a return trigger disarmed until the player steps clear, even after reloading.
        if (State.ModTunnelContact is {} key)
        {
            if (routes.Ends.TryGetValue(key,out var locked) && !locked.Removed && locked.From.Map == map && Hit(locked))
                return false;
            State.ModTunnelContact = null;
        }
        foreach (var t in routes.On(map))
        {
            if (!Hit(t)) continue;
            var target = t.To;
            if (Content.ModStory!.Maps.ContainsKey(target.Map))
                TravelMod(target.Map,new(target.X,target.Y));
            else
            {
                int destination = Data.Maps.First(m => target.Map == "Campaign " + m.Id).Id;
                int x = target.X, y = target.Y;
                if (routes.Originals.GetValueOrDefault(t.Id)?.To == target)
                {
                    if (State.ModLocation == null && PcNamekCaveTravel.IsMap(State.Map))
                        destination = NamekDestinationMap(destination);
                    x &= ~7; y &= ~7;
                }
                if (State.ModLocation is {} area)
                {
                    (State.X,State.Y) = (area.Origin.X,area.Origin.Y);
                    State.ModLocation = null;
                    State.ModHouse = null;
                }
                ArriveOnField(destination,x,y);
            }
            State.ModStepContact = null;
            var arrived = State.ModLocation?.Id ?? "Campaign " + State.Map;
            State.ModTunnelContact = routes.On(arrived).FirstOrDefault(Hit)?.Id;
            return true;
        }
        return false;
    }
}
