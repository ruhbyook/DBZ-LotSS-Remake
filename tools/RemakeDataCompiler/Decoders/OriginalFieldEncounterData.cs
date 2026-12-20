namespace DbzLotss.RemakeGame;

public sealed record OriginalEncounterRegion(byte MinX, byte MaxX, byte MinY, byte MaxY, byte Region)
{
    // 02:D38B increments each inclusive upper bound as an eight-bit value before comparison.
    public bool Contains(byte x, byte y) => x >= MinX && x < unchecked((byte)(MaxX + 1)) &&
        y >= MinY && y < unchecked((byte)(MaxY + 1));
}

/// <summary>Original rectangular encounter regions and eight-entry selection rows, not spatial 8x8 maps.</summary>
public sealed class OriginalFieldEncounterData
{
    private readonly OriginalEffectData data;
    private readonly IReadOnlyList<OriginalEncounterRegion>[] regions;
    public const int MapCount = 48;

    public OriginalFieldEncounterData(OriginalEffectData data)
    {
        this.data = data ?? throw new ArgumentNullException(nameof(data));
        regions = Enumerable.Range(0, MapCount).Select(ReadRegions).ToArray();
    }

    public IReadOnlyList<OriginalEncounterRegion> Regions(byte map)
    {
        if (map >= MapCount) throw new ArgumentOutOfRangeException(nameof(map));
        return regions[map];
    }

    public OriginalEncounterRegion? FindRegion(byte map, byte x, byte y) => map >= MapCount
        ? null : regions[map].FirstOrDefault(region => region.Contains(x, y));

    public byte BaseRate(byte map, byte region)
    {
        if (map >= MapCount || region > 3) throw new ArgumentOutOfRangeException(nameof(map));
        return data.ReadByte(0x02D62A + map * 4 + region);
    }

    public byte Group(byte map, byte region, byte frameCounter)
    {
        if (map >= MapCount || region is < 1 or > 3) throw new ArgumentOutOfRangeException(nameof(region));
        var pointer = 0x020000 | data.ReadWord(0x02D6EA + map * 2);
        return data.ReadByte(pointer + (region - 1) * 8 + (frameCounter & 7));
    }

    public static bool ContainsGroup(OriginalEffectData data,byte map,byte group)
    {
        ArgumentNullException.ThrowIfNull(data);
        if(map>=MapCount)return false;
        var regions=0x020000|data.ReadWord(0x02D4A4+map*2);
        var groups=0x020000|data.ReadWord(0x02D6EA+map*2);
        var seen=new HashSet<byte>();
        for(var i=0;i<128;i++,regions+=5)
        {
            if(data.ReadByte(regions)==255)return false;
            var region=data.ReadByte(regions+4);
            if(region>3)throw new InvalidDataException("Unknown original encounter region.");
            // Only actual region rows belong to this map. Adjacent bytes
            // after its last eight-entry row can be executable ROM code.
            if(region==0 || !seen.Add(region))continue;
            for(var frame=0;frame<8;frame++)
                if(data.ReadByte(groups+(region-1)*8+frame)==group)return true;
        }
        throw new InvalidDataException("Unterminated original encounter region list.");
    }

    // IDA86:D187 binds3F to DD1D..DD42. Command11 reads group and
    // background, then retains the victory-branch word at these offsets.
    public static bool MatchesNamekAfterChasesOpeningBattle(OriginalEffectData data,int script,int pointer,int offset,int group)=>
        script==0x3F && pointer==0xDD1D && pointer==data.ReadWord(0x06D187) && data.ReadWord(0x06D189)==0xDD42 &&
        offset==16 && group==0x59 && data.ReadByte(0x06DD2A)==0x11 && data.ReadByte(0x06DD2B)==group &&
        data.ReadByte(0x06DD2C)==4 && data.ReadWord(0x06DD2D)==0xDD2F;

    public static bool MatchesNamekAfterChasesFollowingBattle(OriginalEffectData data,int script,int pointer,int offset,int group)=>
        script==0x3F && pointer==0xDD1D && pointer==data.ReadWord(0x06D187) && data.ReadWord(0x06D189)==0xDD42 &&
        offset==34 && group==0x55 && data.ReadByte(0x06DD3C)==0x11 && data.ReadByte(0x06DD3D)==group &&
        data.ReadByte(0x06DD3E)==4 && data.ReadWord(0x06DD3F)==0xDD41;

    public static bool MatchesNamekAfterChasesBattle(OriginalEffectData data,int script,int pointer,int offset,int group)=>
        MatchesNamekAfterChasesOpeningBattle(data,script,pointer,offset,group) ||
        MatchesNamekAfterChasesFollowingBattle(data,script,pointer,offset,group);

    // Script40 uses stores followed by camera command1E to request battle6B.
    // Its saved cursor stays17 through camera completion and battle entry.
    public static bool MatchesNamekFinalArrivalBattle(OriginalEffectData data,int script,int pointer,int offset,int group)=>
        script==0x40 && pointer==0xDD42 && pointer==data.ReadWord(0x06D189) && data.ReadWord(0x06D18B)==0xDD5D &&
        offset==17 && group==0x6B && data.ReadByte(0x06DD47)==0x13 && data.ReadWord(0x06DD48)==0x0EA3 &&
        data.ReadByte(0x06DD4A)==group && data.ReadByte(0x06DD4B)==0x13 && data.ReadWord(0x06DD4C)==0x164B &&
        data.ReadByte(0x06DD4E)==4 && data.ReadByte(0x06DD4F)==0x1E && data.ReadByte(0x06DD50)==0 &&
        data.ReadByte(0x06DD51)==2 && data.ReadByte(0x06DD52)==2;

    public static bool MatchesNamekChaseBattle(OriginalEffectData data,int script,int pointer,int offset,int group)=>
        script==0x3D && pointer==data.ReadWord(0x06D183) && pointer==0xDCC6 && offset==8 && group==0x59 &&
        data.ReadByte(0x060000|pointer+5)==0x11 && data.ReadByte(0x060000|pointer+6)==group &&
        data.ReadByte(0x060000|pointer+7)==4 && data.ReadWord(0x060000|pointer+8)==pointer+10;
    public static bool MatchesNamekGuardBattle(OriginalEffectData data,int script,int pointer,int offset,int group)
    {
        ArgumentNullException.ThrowIfNull(data);
        if(script!=0x3E || pointer!=data.ReadWord(0x06D185) ||
            data.ReadWord(0x06D187)-pointer!=72 || offset is not(9 or 21 or 33 or 50))return false;
        var operand=0x060000|(pointer+offset-3);
        return data.ReadByte(operand)==0x11 && data.ReadByte(operand+1)==group && data.ReadByte(operand+2)==4;
    }

    public byte PostEncounterSuppression(byte attackRandom) => data.ReadByte(0x02D49C + (attackRandom & 7));

    // Original01:D94C and1A:FA2D replace the final3E operand54 with59.
    // This describes only that ROM transition; saved input/hardware history
    // must independently prove the opening54 battle and scene1A execution.
    public static bool MatchesNamekPostGuardCinematicBattle(OriginalEffectData data,int script,int pointer,int offset,int group)=>
        group==0x59 && offset==50 && MatchesNamekGuardBattle(data,script,pointer,offset,0x54) &&
        data.ReadByte(0x01D94C)==0xA9 && data.ReadByte(0x01D94D)==0x59 &&
        data.ReadByte(0x1AFA2D)==0xA9 && data.ReadByte(0x1AFA2E)==0x59 &&
        data.ReadByte(0x02BF0B+0x59*5)==0x64;

    private IReadOnlyList<OriginalEncounterRegion> ReadRegions(int map)
    {
        var pointer = 0x020000 | data.ReadWord(0x02D4A4 + map * 2);
        var result = new List<OriginalEncounterRegion>();
        for (var i = 0; i < 128; i++, pointer += 5)
        {
            var minX = data.ReadByte(pointer);
            if (minX == 255) return result.AsReadOnly();
            var region = data.ReadByte(pointer + 4);
            if (region > 3) throw new InvalidDataException("Unknown encounter region index.");
            result.Add(new(minX, data.ReadByte(pointer + 1), data.ReadByte(pointer + 2), data.ReadByte(pointer + 3), region));
        }
        throw new InvalidDataException("Unterminated encounter region list.");
    }
}
