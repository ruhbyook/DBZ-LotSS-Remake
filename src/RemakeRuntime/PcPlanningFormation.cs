namespace DbzLotss.RemakeRuntime;

// Resolved ordinary formation rules from01:F4B2/FC2D/FCA7/FD79.
// Rear bodies are BG3 tile grids. AA94's objects are ground shadows,
// not reduced enemy bodies. No assets or original machine code live here.
public static class PcPlanningFormation
{
    private static readonly byte[] kinds =
    [
        3,3,3,7,7,7,7,7,7,7,7,3,3,7,2,
        4,8,8,4,4,4,3,3,3,4,4,4,3,3,3,
        3,3,3,3,3,3,3,6,6,6,0,0,0,0,0,
        0,4,4,4,2,2,2,6,6,1,1,5,3,3,3,
        3,3,3,7,7,7,7,7,3,3,7,3,3,7,4,
        4,8,8,6,8,4,3,3,0,0,0,0,0,0,0,
        0,0,0,0,0,0,3,0,3,6,1,3,7,3,5,
    ];
    private static readonly ushort[] rearTiles =
    [
        0x0286,0x0000,0x02C6,0x02C6,0x02C8,0x0000,0x0348,0x0348,0x02AA,0x0000,0x02EC,0x02EC,0x02F0,0x0000,0x036E,
        0x036E,
    ];
    private static readonly ushort[] shadowOffsets =
    [
        0x1604,0x1604,0x1604,0x0E04,0x0E04,0x0E04,0x0E04,0x0E04,0x0E04,0x0A00,0x0E00,0x1604,0x1604,0x0A00,0x1A02,
        0x1604,0x1000,0x1000,0x1202,0x1202,0x1202,0x1204,0x1204,0x1204,0x1202,0x1202,0x1202,0x1804,0x1804,0x1804,
        0x1604,0x1604,0x1604,0x1604,0x1604,0x1604,0x1604,0x0F05,0x0F05,0x0F05,0x1E02,0x1E02,0x1E02,0x1602,0x1602,
        0x1602,0x18FC,0x18FC,0x18FC,0x1A02,0x1A02,0x1A02,0x1608,0x1004,0x1A04,0x1A02,0x1404,0x1604,0x1604,0x1604,
        0x1604,0x1604,0x1604,0x0A00,0x0E00,0x0E00,0x0A00,0x0E00,0x1604,0x1604,0x0A00,0x1604,0x1604,0x0A00,0x1604,
        0x1604,0x1000,0x1000,0x1004,0x1000,0x1604,0x1604,0x1604,0x0000,0x0000,0x0000,0x0000,0x0000,0x0000,0x0000,
        0x0000,0x0000,0x0000,0x0000,0x0000,0x0000,0x1604,0x0000,0x1604,0x1004,0x1A02,0x1604,0x0A00,0x1604,0x1404,
    ];

    public static (int X, int Y)? BodyPosition(PcBattleUiData art, int actor, int slot)
    {
        if (!art.PlanningActors.TryGetValue(actor,out var sprite) || !art.PlanningPositions.TryGetValue(actor,out var positions)) return null;
        if (slot < 3) return (positions[slot*2]-sprite.OriginX, positions[slot*2+1]-sprite.OriginY);
        if ((uint)actor >= kinds.Length || slot is <3 or >4 || kinds[actor]>=8) return null;
        var tile=rearTiles[(slot-3)*8+kinds[actor]];
        if(tile==0)return null; // The source has no rear layout for giant forms.
        return ((tile/2%32)*8,(tile/64)*8-1);
    }

    // 01:FBBC/FC00 draw the same native ground strip under each of
    // primary slots0..2, before01:FA1A subtracts FD79-0200 alignment.
    public static (int X, int Y)? GroundPosition(PcBattleUiData art, int actor, int slot)
    {
        if ((uint)actor >= shadowOffsets.Length || slot is < 0 or > 2 ||
            actor is 16 or 17 or 76 or 77 or 79 || // 01:F660 excludes giant layouts.
            !art.PlanningGround.TryGetValue(actor, out var ground) ||
            !art.PlanningPositions.TryGetValue(actor, out var positions)) return null;
        var aligned = positions[slot * 2] | positions[slot * 2 + 1] << 8;
        var origin = (aligned + shadowOffsets[actor] - 0x200) & 65535;
        var tile = ((origin >> 8) & 248) * 8 + ((((origin & 255) + 4) & 255) >> 2 & 254);
        tile = (tile & 0xFF00) | ((tile - ((ground.Width / 8) & 254)) & 255);
        return (tile % 64 / 2 * 8, tile / 64 * 8 - 1);
    }

    // 01:B8C4/B8D4 source row order3,1,0,2,4 resolved to physical
    // formation slots. Actor-specific body offsets do not move this BG marker.
    public static int? TargetMarkerDestination(int slot) => slot switch
    {
        0 => 0x31E, 1 => 0x2D4, 2 => 0x2E8, 3 => 0x28C, 4 => 0x2B2, _ => null
    };

    public static (int X, int Y)? ShadowPosition(PcBattleUiData art,int actor,int slot)
    {
        if ((uint)actor >= shadowOffsets.Length || slot is <3 or >4 ||
            !art.SmallPlanningActors.TryGetValue(actor,out var shadow) || !art.PlanningPositions.TryGetValue(actor,out var positions)) return null;
        var offset=shadowOffsets[actor];
        // 01:F9AC feeds byte-projected OAM coordinates to00:85F5.
        // These object pixels already use the original frame projection;
        // the BG tile-grid crop above must not also shift their Y.
        return (((positions[slot*2]+(offset&255))&255)-shadow.OriginX,
            ((positions[slot*2+1]+(offset>>8))&255)-shadow.OriginY);
    }
}
