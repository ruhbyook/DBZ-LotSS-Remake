namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSession
{
    // The map loads on an 8-pixel grid, then restores the exact door
    // coordinates. Older PC packs stored the intermediate grid position.
    // Keep explicit return points for scripted and custom destinations.
    private (int X, int Y) ExteriorPosition(PcRoom room)
    {
        var door = Data.Map(room.ExteriorMap).Objects.FirstOrDefault(o => o.Id == room.Door && o.Enterable);
        if (door != null && room.ReturnX == (door.X & ~7) && room.ReturnY == ((door.Y + 16) & ~7))
            return (door.X, door.Y + 16);
        return (room.ReturnX, room.ReturnY);
    }

    private bool PrepareWorldFlight()
    {
        if (FieldFlightClear(State.X, State.Y))
            return !State.Flying || CanStand(State.X, State.Y, false, State.Facing);
        // An older save can still be standing on the blocked, rounded exit.
        // Only repair that exact footprint, and only on a successful takeoff.
        if (State.Flying) return false;
        var room = Data.Rooms.FirstOrDefault(r => r.ExteriorMap == State.Map &&
            r.ReturnX == State.X && r.ReturnY == State.Y);
        if (room == null) return false;
        var (x,y) = ExteriorPosition(room);
        if ((x,y) == (State.X,State.Y) || !VisibleObjects.Any(o => o.Id == room.Door &&
            Overlaps(State.X,State.Y,o.X,o.Y,12,12)) || !FieldFlightClear(x,y)) return false;
        State.X = x;
        State.Y = y;
        return true;
    }

    private bool FieldFlightClear(int x, int y)
    {
        // 01:89BB -> 03:95FC checks the ground position in both directions.
        // Map objects use the fixed 03:9AA8 row (12,12); NPCs use their type row.
        return !InsideHouseFootprint(x,y) && !VisibleObjects.Any(o => Overlaps(x,y,o.X,o.Y,12,12)) &&
            !VisibleNpcs.Any(n => Overlaps(x,y,n.X,n.Y,n.HalfWidth,n.HalfHeight));
    }
}
