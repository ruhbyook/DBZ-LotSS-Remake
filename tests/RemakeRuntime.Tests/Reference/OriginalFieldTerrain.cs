using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

public readonly record struct OriginalFieldTerrainResult(bool Blocked, bool SceneRequested = false, byte? Script = null, int Probes = 1);

/// <summary>01:8485 terrain dispatch and 01:8627 facing-dependent collision probes.</summary>
public sealed class OriginalFieldTerrain(OriginalEffectData data, OriginalFieldMap map, EffectVmMemory memory)
{
    private int B(int address) => memory.ReadByte(address);
    private void B(int address, int value) => memory.WriteByte(address, value);

    public OriginalFieldTerrainResult CheckMovement()
    {
        if (map.Alternate != (B(0x1A1) >= 128)) throw new InvalidOperationException("Field map and scene mode do not match.");
        var facing = B(0xD59);
        if (facing > 3) throw new InvalidDataException("Invalid original field facing.");
        var x = memory.ReadWord(0x1A2); var y = memory.ReadWord(0x1A4);
        if (facing is 2 or 3) return CheckPoint((ushort)(x + (facing == 2 ? -8 : 8)), (ushort)y);
        y = (y + (facing == 0 ? 4 : -4)) & 65535;
        var first = CheckPoint((ushort)(x + 4), (ushort)y);
        if (first.Blocked) return first;
        var second = CheckPoint((ushort)(x - 4), (ushort)y);
        return second with { SceneRequested = first.SceneRequested || second.SceneRequested, Script = second.Script ?? first.Script, Probes = 2 };
    }

    private OriginalFieldTerrainResult CheckPoint(ushort x, ushort y)
    {
        memory.WriteWord(0, x); memory.WriteWord(2, y);
        var outside = (x >> 8) >= 128 || (y >> 8) >= 128 || x >> 8 == map.Width >> 8 || y >> 8 == map.Height >> 8;
        if (!outside)
        {
            var tile = map.Sample(x, y) ?? throw new InvalidDataException("Field probe exceeds original map bounds without the original edge guard.");
            B(0x71, tile.Chunk); memory.WriteWord(0x736, tile.Metatile);
        }
        // 06:F083 only clears the returned tile word on an invalid edge; 71/0736 remain.
        B(0xD51, B(0x71));
        var quadrant = ((x & 8) >> 3) | ((y & 8) << 2);
        var attribute = data.ReadByte((map.Alternate ? 0x06E575 : 0x06E035) + memory.ReadWord(0x736) + quadrant);
        return Evaluate(attribute, x, y);
    }

    /// <summary>Dispatch an already-resolved terrain attribute. Does not execute requested scenes/scripts.</summary>
    public OriginalFieldTerrainResult Evaluate(byte terrain, ushort x, ushort y)
    {
        B(0xD88, terrain);
        var mode = B(0x1BC) & 15;
        if (terrain >= 128)
        {
            if (mode != 0) return new(false);
            var type = terrain & 15; var direction = B(0xD59);
            if (type > 5 || direction > 3) throw new InvalidDataException("Unsupported original terrain shape or facing.");
            return new(ShapeBlocks(type, direction, x & 7, y & 7));
        }
        if (terrain == 0) return new(false);
        if (terrain == 1) return new(mode == 0);
        if (terrain == 2)
        {
            if ((mode & 1) != 0) B(0x1BC, B(0x1BC) | 0x20);
            return new(true);
        }
        if (terrain == 0x10)
        {
            if ((mode & 1) != 0) return new(true);
            B(0x1306, 0x84); B(0x1308, 0);
            B(0x24, 5); B(0x716, 0xA1); B(0x25, 3);
            return new(false, SceneRequested: true);
        }
        if ((terrain & 0x40) == 0 || mode != 0) return new(false);
        if (B(0x1A1) < 128) return new(true);
        var kind = terrain & 15;
        if (kind is 1 or 4) return new(true);
        byte script;
        if (kind == 2) script = 0x2B;
        else if (kind == 3) { B(0xD62, 0); B(0x1149, 0); script = 0x45; }
        else if (kind == 5) script = 0x4D;
        else
        {
            // 03:FE0E preserves the interrupted script context before requesting script 1B.
            B(0x7BD, B(0x1648)); B(0x7BE, B(0x1D8)); B(0x7BF, B(0x1D9));
            memory.WriteWord(0x7C0, memory.ReadWord(0x1DC)); B(0x1D9, 0);
            script = 0x1B;
        }
        B(0x1D8, script); B(0x1648, 0x80);
        return new(true, Script: script);
    }

    private static bool ShapeBlocks(int type, int direction, int x, int y) => type switch
    {
        0 => direction != 1 || y >= 4,
        1 => direction == 1 || y >= 4,
        2 => direction is 0 or 3 ? x + y >= 7 : x + y < 8,
        3 => direction is 0 or 2 ? y >= x : x >= y,
        4 => direction == 3 || x == 0,
        5 => direction == 2 || x == 7,
        _ => throw new InvalidDataException("Invalid original terrain shape.")
    };
}
