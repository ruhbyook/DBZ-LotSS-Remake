using System.Text.Json.Serialization;

namespace DbzLotss.RemakeRuntime;

// Exactly one exterior (campaign number or project map) and one destination.
// The visit remembers which house was used, even when several share a room.
public sealed record PcModHouse(int? Map, string? Location, int X, int Y, string Image, string? Interior, int? Door)
{
    // A campaign edit keeps its original object identity even after a redirect.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? OriginalDoor { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Removed { get; init; }

    public static PcModHouse Original(int map, PcWorldObject obj) =>
        new(map,null,obj.X,obj.Y,obj.Image!,null,obj.Id) { OriginalDoor = obj.Id };

    public static PcMap ApplyEdits(PcMap map, IEnumerable<PcModHouse> edits)
    {
        var changes = edits.Where(h => h.Map == map.Id && h.OriginalDoor != null)
            .ToDictionary(h => h.OriginalDoor!.Value);
        if (changes.Count == 0) return map;
        var copy = map.CopyForEdit();
        // Keep object indices stable for the campaign's scripted scenes.
        copy.Objects = map.Objects.Select(o =>
        {
            if (!o.Enterable || !changes.TryGetValue(o.Id,out var h)) return o;
            if (h.Removed) return o with { HouseEdit = h, Enterable = false, Image = null, HalfWidth = 0, HalfHeight = 0 };
            return o with { HouseEdit = h, X = h.X, Y = h.Y, Image = h.Image, CustomExterior = h.Image != o.Image };
        }).ToArray();
        return copy;
    }

    public const int Threshold = 20;
    public const int ExitOffset = 16;

    public static bool CanLink(PcGameData data, PcRoom room) =>
        room.Door is not (4 or 9 or 63) && data.Map(room.ExteriorMap).Objects.Any(o => o.Enterable && o.Id == room.Door);

    public bool Contains(int x, int y) => Math.Abs(X - x) < 14 && Math.Abs(Y - y) < 14;
}

public sealed partial class PcModStoryBook
{
    internal PcModHouse[] Houses { get; private set; } = [];
    internal PcModHouse[] AddedHouses { get; private set; } = [];

    private void IndexHouses(PcGameData data, PcModStory story)
    {
        if (story.Houses == null) return;
        if (story.Houses.Length > 256) throw new InvalidDataException("Use up to 256 houses.");
        var originals = new Dictionary<int,PcWorldObject>();
        foreach (var h in story.Houses)
        {
            if (h == null || h.Removed && h.OriginalDoor == null)
                throw new InvalidDataException("A removed building needs an original campaign door.");
            if (h.OriginalDoor is not int id) continue;
            var obj = data.Maps.FirstOrDefault(m => m.Id == h.Map)?.Objects.FirstOrDefault(o => o.Enterable && o.Id == id);
            if (obj == null || h.Location != null || !data.Rooms.Any(r => r.ExteriorMap == h.Map && r.Door == id) ||
                !originals.TryAdd(id,obj))
                throw new InvalidDataException($"Unknown or duplicate campaign door {id}.");
        }
        foreach (var group in story.Houses.Where(h => h.OriginalDoor != null).GroupBy(h => h.Map!.Value))
        {
            var source = patchedMaps.GetValueOrDefault(group.Key) ?? data.Map(group.Key);
            patchedMaps[group.Key] = PcModHouse.ApplyEdits(source,group);
        }
        var styles = data.Maps.SelectMany(m => m.Objects).Where(o => o.Enterable && o.Image != null)
            .Select(o => o.Image).ToHashSet();
        foreach (var h in story.Houses)
        {
            if (h.Removed) continue;
            var original = h.OriginalDoor is int sourceDoor ? originals[sourceDoor] : null;
            bool unchangedPosition = original != null && original.X == h.X && original.Y == h.Y;
            if ((h.Map == null) == (h.Location == null) || (h.Interior == null) == (h.Door == null) ||
                !styles.Contains(h.Image) || !data.Images.Any(i => i.Id == h.Image) ||
                h.X is < 16 or > 65535 || h.Y is < 16 or > 65535)
                throw new InvalidDataException("Check the house exterior, position and destination.");
            int x = h.X, y = h.Y, outside = y + PcModHouse.Threshold;
            string where = $"{h.Location ?? "Campaign " + h.Map} ({x}, {y})";
            bool Near(int px, int py) => Math.Abs(px-x) < 26 && py > y-25 && py < outside+14;
            if (!unchangedPosition && (story.Houses.Any(o => o != h && !o.Removed && o.Map == h.Map && o.Location == h.Location &&
                    Math.Abs((long)o.X-x) < 32 && Math.Abs((long)o.Y-y) < 40) ||
                story.Field.Any(e => e.Location == h.Location && (h.Location != null || e.Map == h.Map) && Near(e.X,e.Y))))
                throw new InvalidDataException($"Leave space around the house at {where}.");
            if (h.Location != null)
            {
                if (!Maps.TryGetValue(h.Location, out var area) || area.Interior || x > area.Width*16-16 ||
                    !Enumerable.Range(0,PcModHouse.Threshold+9).All(d => area.Open(x,y+d)) ||
                    Near(area.StartX,area.StartY) || area.Scenery.Any(s => Near(s.X,s.Y)))
                    throw new InvalidDataException($"Choose open outdoor ground away from the start at {where}.");
            }
            else if (!unchangedPosition)
            {
                var map = patchedMaps.GetValueOrDefault(h.Map!.Value) ?? data.Maps.FirstOrDefault(m => m.Id == h.Map);
                var spawn = patchedStart ?? data.InitialSpawn;
                if (map == null || map.Interior || x > map.Width-16 || outside+16 >= map.Height ||
                    !PcFieldTerrain.AllowsTerrain(map,x,y,false,0) || !PcFieldTerrain.CanStep(map,x,outside,false,1) ||
                    !Enumerable.Range(0,9).All(d => PcFieldTerrain.CanStep(map,x,outside+d,false,0) && PcFieldTerrain.CanStep(map,x,outside+d,false,1)) ||
                    spawn.Map == h.Map && Near(spawn.X,spawn.Y) || map.Objects.Any(o => o.Id != h.OriginalDoor && o.HouseEdit?.Removed != true && Near(o.X,o.Y)) ||
                    (Tunnels?.On("Campaign " + map.Id).Any(t => Near(t.From.X,t.From.Y)) ?? map.Warps.Any(w => Near(w.X,w.Y))) || map.Npcs.Any(n => Near(n.X,n.Y)) ||
                    Residents.Values.Any(n => n.Map == map.Id && !n.Removed && Near(n.X,n.Y)))
                    throw new InvalidDataException($"Choose open ground away from starts, NPCs and entrances at {where}.");
            }
            if (h.Door is int door)
            {
                if (!data.Rooms.Any(r => r.Door == door && r.ExteriorMap == h.Map && (door == h.OriginalDoor || PcModHouse.CanLink(data,r))))
                    throw new InvalidDataException($"Choose an ordinary door on the same campaign map at {where}.");
            }
            else if (!Maps.TryGetValue(h.Interior!,out var room) || !room.Interior ||
                !Enumerable.Range(0,PcModHouse.ExitOffset+1).All(d => room.Open(room.StartX,room.StartY+d)) ||
                story.Field.Any(e => e.Location == room.Id && Math.Abs(e.X-room.StartX)<14 &&
                    e.Y > room.StartY-14 && e.Y < room.StartY+PcModHouse.ExitOffset+14 &&
                    !(e.Trigger == "step" && e.Steps.Any(s => s.Travel == "return"))))
                throw new InvalidDataException($"Keep the start and the tile below it clear in {h.Interior} for the house exit.");
        }
        Houses = story.Houses.Where(h => !h.Removed).ToArray();
        AddedHouses = Houses.Where(h => h.OriginalDoor == null).ToArray();
        if (Houses.Distinct().Count() != Houses.Length) throw new InvalidDataException("Duplicate house.");
    }
}

public sealed partial class PcSave
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PcModHouse? ModHouse { get; set; }
}

public sealed partial class PcSession
{
    internal IEnumerable<PcModHouse> LocalHouses =>
        State.RoomDoor != null || Content.ModStory?.AddedHouses is not { Length: > 0 } houses ? [] :
        houses.Where(h => State.ModLocation is {} area ? h.Location == area.Id : h.Map == State.Map);

    private bool InsideHouseFootprint(int x,int y) =>
        Content.ModStory?.AddedHouses.Length > 0 && LocalHouses.Any(h => h.Contains(x,y));

    private bool TryHouseDoor(int direction)
    {
        if (Content.ModStory?.Houses is not { Length: > 0 }) return false;
        if (State.ModHouse is { Door: null } visit && State.ModLocation?.Id == visit.Interior &&
            direction == 0 && Math.Abs(State.X - ModMap.StartX) <= 12 &&
            State.Y + 1 == ModMap.StartY + PcModHouse.ExitOffset && State.ModEvent == null)
        {
            LeaveHouse(visit);
            return true;
        }
        foreach (var h in LocalHouses)
        {
            if (direction == 1 && Math.Abs(State.X-h.X) <= 10 && State.Y - h.Y is >= 14 and <= PcModHouse.Threshold &&
                State.ModEvent == null)
            {
                EnterLinkedHouse(h);
                return true;
            }
        }
        return false;
    }

    private void EnterLinkedHouse(PcModHouse h)
    {
        // A link targets a room, never the redirect on the other exterior.
        if (h.Door is int target) EnterCampaignRoom(target);
        else TravelMod(h.Interior!,null);
        State.ModHouse = h;
    }

    private void LeaveHouse(PcModHouse h)
    {
        State.ModLocation = h.Location == null ? null : new(h.Location, State.ModLocation!.Origin);
        (State.X,State.Y) = h.OriginalDoor is {} id ? ExteriorPosition(Data.Rooms.Single(r => r.Door == id))
            : (h.X,h.Y + PcModHouse.Threshold);
        State.Facing = 0;
        State.ModHouse = null;
        State.ModStepContact = null;
        State.LastMovedTick = -1;
    }

    private void ValidateHouseVisit()
    {
        if (State.ModHouse is not {} h) return;
        // A campaign door keeps its identity across a facade change or relocation.
        if (h.OriginalDoor is int source && Content.ModStory?.Houses.FirstOrDefault(e =>
            e.OriginalDoor == source && e.Map == h.Map && e.Door == h.Door && e.Interior == h.Interior) is {} current)
            State.ModHouse = h = current;
        if (Content.ModStory?.Houses.Contains(h) != true || State.RoomDoor != h.Door ||
            State.ModLocation?.Id != h.Interior || h.Door == null && h.Map != null && State.Map != h.Map)
            throw new InvalidDataException("This save needs its original house and interior.");
    }
}
