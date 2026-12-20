namespace DbzLotss.RemakeRuntime;

// Shared by normal walking and module NPC placement/path checks.
public static class PcFieldTerrain
{
    public static bool CanStep(PcMap map, int x, int y, bool flying, int direction)
    {
        if ((uint)x >= map.Width || (uint)y >= map.Height) return false;
        bool Probe(int px, int py) => AllowsTerrain(map, px, py, flying, direction);
        return direction is 2 or 3 ? Probe(x + (direction == 2 ? -8 : 8), y)
            : Probe(x + 4, y + (direction == 0 ? 4 : -4)) && Probe(x - 4, y + (direction == 0 ? 4 : -4));
    }

    public static bool AllowsTerrain(PcMap map, int px, int py, bool flying, int direction)
    {
        if((uint)px>=map.Width||(uint)py>=map.Height)return false;
        if (!flying && map.WalkOverrides?.TryGetValue(py / 16 * (map.Width / 16) + px / 16, out bool wall) == true)
            return !wall;
        var terrain = map.TerrainAt(px, py);
        if (terrain >= 128)
        {
            if (flying) return true;
            var xx = px & 7; var yy = py & 7;
            var blocked = (terrain & 15) switch { 0 => direction != 1 || yy >= 4, 1 => direction == 1 || yy >= 4,
                2 => direction is 0 or 3 ? xx + yy >= 7 : xx + yy < 8, 3 => direction is 0 or 2 ? yy >= xx : xx >= yy,
                4 => direction == 3 || xx == 0, 5 => direction == 2 || xx == 7,
                _ => throw new InvalidDataException("Unsupported terrain shape.") };
            return !blocked;
        }
        if (terrain == 2) return false;
        if (terrain == 1) return flying;
        if (terrain == 0x10) return !flying;
        return (terrain & 0x40) == 0 || flying || map.Interior && (terrain & 15) is not (1 or 4);
    }

    public static bool CanWalk(PcMap map, int x, int y, int direction, IEnumerable<PcNpcPlacement>? additionalNpcs = null)
    {
        if (!CanStep(map, x, y, false, direction)) return false;
        var point = direction switch { 0 => (X: x, Y: y + 4), 1 => (X: x, Y: y - 8),
            2 => (X: x - 4, Y: y), _ => (X: x + 4, Y: y) };
        bool Overlaps(int ox, int oy, int width, int height) =>
            unchecked((ushort)(ox - point.X + width)) < width * 2 &&
            unchecked((ushort)(oy - point.Y + height)) < height * 2;
        return !map.Objects.Any(o => Overlaps(o.X, o.Y, o.HalfWidth, o.HalfHeight)) &&
            !map.Npcs.Concat(additionalNpcs ?? []).Any(n => Overlaps(n.X, n.Y, n.HalfWidth, n.HalfHeight));
    }
}
