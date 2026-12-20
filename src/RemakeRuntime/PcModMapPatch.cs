namespace DbzLotss.RemakeRuntime;

// Keys and brush values are row-major 16 px cells in the original campaign map.
// Only the changed cells travel with the mod. Scripts and scenery stay in place.
public sealed record PcModMapPatch(int Map)
{
    public Dictionary<int, int> Tiles { get; init; } = [];
    public Dictionary<int, bool> Blocked { get; init; } = [];
    public PcModWorldOrigin? Start { get; init; }

    public PcMap Apply(PcMap source)
    {
        int columns = source.Width / 16, stride = source.Width / 8;
        int count = columns * (source.Height / 16);
        bool Outside(int cell) => (uint)cell >= count;
        if (source.Id != Map || Tiles == null || Blocked == null || Blocked.Keys.Any(Outside) ||
            Tiles.Any(t => Outside(t.Key) || Outside(t.Value)))
            throw new InvalidDataException($"Invalid tile or wall on campaign map {Map}.");

        var result = source.CopyForEdit();
        if (Start is { } start)
        {
            if (start.X < 6 || start.X >= source.Width - 6 || start.Y < 8 || start.Y >= source.Height - 8 ||
                Blocked.GetValueOrDefault(start.Y / 16 * columns + start.X / 16))
                throw new InvalidDataException($"Choose an open start inside campaign map {Map}.");
            result.SpawnX = start.X;
            result.SpawnY = start.Y;
        }
        if (Blocked.Count > 0) result.WalkOverrides = new(Blocked);
        if (Tiles.Count == 0) return result;
        result.Tiles = (int[])source.Tiles.Clone();
        int Offset(int cell) => cell / columns * stride * 2 + cell % columns * 2;
        foreach (var (cell, brush) in Tiles)
        {
            int from = Offset(brush), to = Offset(cell);
            Array.Copy(source.Tiles, from, result.Tiles, to, 2);
            Array.Copy(source.Tiles, from + stride, result.Tiles, to + stride, 2);
        }
        return result;
    }
}

public sealed partial class PcModStoryBook
{
    private readonly Dictionary<int, PcMap> patchedMaps = [];
    private PcSpawn? patchedStart;

    private void IndexPatches(PcGameData data, PcModMapPatch[]? patches)
    {
        if (patches == null) return;
        foreach (var patch in patches)
        {
            if (patch == null || patchedMaps.ContainsKey(patch.Map) ||
                data.Maps.FirstOrDefault(m => m.Id == patch.Map) is not { } source)
                throw new InvalidDataException("Unknown or duplicate campaign map edit.");
            patchedMaps.Add(patch.Map, patch.Apply(source));
            if (patch.Map == data.InitialSpawn.Map && patch.Start is { } start)
                patchedStart = data.InitialSpawn with { X = start.X, Y = start.Y };
        }
    }

    internal void InstallPatches(PcGameData data)
    {
        Tunnels?.InstallMarkers(data);
        foreach (var house in Houses.Where(h => h.OriginalDoor != null))
        {
            int i = data.Rooms.FindIndex(r => r.Door == house.OriginalDoor);
            var room = data.Rooms[i];
            var source = data.Map(room.ExteriorMap).Objects.Single(o => o.Id == room.Door);
            if (source.X != house.X || source.Y != house.Y)
                data.Rooms[i] = room with { ReturnX = house.X, ReturnY = house.Y + PcModHouse.Threshold };
        }
        foreach (var (id, map) in patchedMaps)
            data.Maps[data.Maps.FindIndex(m => m.Id == id)] = map;
        if (patchedStart != null) data.InitialSpawn = patchedStart;
    }
}
