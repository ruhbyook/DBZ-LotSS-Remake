using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

public enum OriginalFieldEncounterOutcome { Blocked, Waiting, RateIncreased, Suppressed, BattleRequested, ScriptRequested }
public sealed record OriginalFieldEncounterTick(OriginalFieldEncounterOutcome Outcome, byte? Group = null, byte? Script = null);
public sealed record OriginalFieldRegionUpdate(bool Matched, bool WorldObjectRefreshRequired = false);

/// <summary>02:D38B region selection and 02:D1F6 encounter tick over retained field WRAM.</summary>
public sealed class OriginalFieldEncounters(OriginalFieldEncounterData data, EffectVmMemory memory)
{
    private int B(int address) => memory.ReadByte(address);
    private void B(int address, int value) => memory.WriteByte(address, value);

    // 03:F163 refreshes encounter regions only once per 64 low-counter frames.
    public OriginalFieldRegionUpdate UpdateRegionForFrame() => (B(0x4F) & 0x3F) == 0 ? UpdateMapRegion() : new(false);

    // 00:97BE increments the walking counter before invoking the separately gated D1F6 check.
    public OriginalFieldEncounterTick ExecuteWalkingTick()
    {
        if (B(0x1A1) >= 0x80 || ((B(0x1BC) & 1) == 0 && (B(0x44) & 15) == 0))
            return new(OriginalFieldEncounterOutcome.Blocked);
        var count = (memory.ReadWord(0x166C) + 1) & 0xFFFF;
        memory.WriteWord(0x166C, Math.Min(count, 0x800));
        return ExecuteTick();
    }

    // D37D/D428 includes story/level overrides after the spatial lookup. The field host must service
    // the returned object-refresh request with LoadInteractionObjects/RefreshTrainingPoses;
    // it is not an encounter or battle command.
    public OriginalFieldRegionUpdate UpdateMapRegion()
    {
        if (B(0x1A1) >= 0x80) return new(false);
        var matched = UpdateRegion();
        var map = B(0x1A0);
        if (map >= 0x20) DisableEncounters();
        else if (map is 0 or 2)
        {
            var goku = FindRosterMember(0);
            if (goku is not null && (B(goku.Value + 2) >= 5 ||
                FindRosterMember(2) is { } piccolo && B(piccolo + 2) >= 4)) DisableEncounters();
        }
        else if (map == 0x18 && (B(0x171) & 1) != 0)
        {
            DisableEncounters(); B(0x1B0, 0);
        }
        else if (map == 5 && (B(0x173) & 0x40) == 0)
        {
            if ((B(0x173) & 0x20) != 0) DisableEncounters();
            else
            {
                var piccolo = FindRosterMember(2); var gohan = FindRosterMember(1);
                var ready = piccolo is not null ? B(piccolo.Value + 2) >= 9 : gohan is null || B(gohan.Value + 2) >= 10;
                if (ready)
                {
                    B(0x173, B(0x173) | 0x20); B(0x174, 8);
                    for (var bit = 0; bit < 4; bit++)
                        if ((B(0x172) & (1 << bit)) == 0) B(0x173, B(0x173) & ~(2 << bit));
                    B(0x172, B(0x172) | 15);
                    return new(matched, WorldObjectRefreshRequired: true);
                }
            }
        }
        return new(matched);
    }

    private int? FindRosterMember(int rosterIndex)
    {
        for (var address = 0xB00; address < 0xC20; address += 0x20)
            if (B(address) >= 0xC0 && B(address + 0x1C) == rosterIndex) return address;
        return null;
    }

    private void DisableEncounters() { B(0xD8B, 0); B(0xD8A, 0); }

    // This is the D38B subroutine, not the map-specific story overrides called afterward at D428.
    public bool UpdateRegion()
    {
        var region = data.FindRegion((byte)B(0x1A0), (byte)B(0x34), (byte)B(0x36));
        if (region is null) return false; // The original retains the previous region/rate on no match.
        B(0xD8B, region.Region);
        if (B(0x28) < 0x80 && B(0x1BF) >= 0x80)
        {
            B(0xAA, 0); B(0x1BF, B(0x1BF) - 1);
            if (B(0x1BF) < 0x80) { B(0x1BF, 0); B(0xAA, 0x5B); }
            B(0xD8A, 0x0F); return true;
        }
        var rate = data.BaseRate((byte)B(0x1A0), region.Region);
        if (rate != 0 && (B(0x1BC) & 1) != 0) rate += (byte)((B(0x1BC) & 0x40) != 0 ? 2 : 1);
        B(0xD8A, rate); return true;
    }

    public OriginalFieldEncounterTick ExecuteTick()
    {
        if (B(0xD8B) == 0 || B(0x716) != 0 || B(0x24) >= 0x80 || (B(0x51) & 1) != 0)
            return new(OriginalFieldEncounterOutcome.Blocked);
        if ((B(0x1BC) & 1) == 0 ? (B(0x44) & 15) == 0 : (B(0x1BC) & 0x20) != 0)
            return new(OriginalFieldEncounterOutcome.Blocked);
        B(0xAA, B(0xAA) - 1);
        if (B(0xAA) < 0x80) return new(OriginalFieldEncounterOutcome.Waiting);
        B(0xAA, 0x3B);
        if (B(0xD8A) == 0 || B(0x1A1) >= 0x80) return new(OriginalFieldEncounterOutcome.Blocked);
        var threshold = (B(0x51) & 15) + 1;
        if (B(0xD8A) < threshold)
        {
            B(0xD8A, B(0xD8A) + 1); return new(OriginalFieldEncounterOutcome.RateIncreased);
        }
        var special = CheckSpecialEvent();
        if (special is not null) return special;
        var group = data.Group((byte)B(0x1A0), (byte)B(0xD8B), (byte)B(0x51));
        B(0x1B0, B(0x1B0) + 1); RequestMusic(); B(0xEA3, group);
        // 00:97E9 requests the original battle scene; its actual execution belongs to the field host.
        OriginalFieldEncounterTransition.RequestBattle(memory);
        OriginalFieldEncounterTransition.AdvanceEffect(memory);
        OriginalSoundQueue.Enqueue(memory, 0x80);
        if (B(0x1BF) < 0x80)
        {
            var suppression = (B(0x1BC) & 0x41) == 0x41 ? data.PostEncounterSuppression((byte)B(0x2F)) : 0;
            B(0x1BF, suppression == 0 ? 0 : suppression | 0x80);
        }
        return new(OriginalFieldEncounterOutcome.BattleRequested, group);
    }

    private OriginalFieldEncounterTick? CheckSpecialEvent()
    {
        if (B(0x1BE) >= 0x80)
        {
            B(0x1BE, B(0x1BE) + 1);
            if (B(0x1BE) <= 0x85) return new(OriginalFieldEncounterOutcome.Suppressed);
            B(0x1BE, 0); return null;
        }
        if (B(0x1A0) == 0x18 && (B(0x171) & 1) == 0 && (B(0x170) & 1) != 0 && B(0x1B0) >= 3 &&
            (B(0x1B0) >= 5 || (B(0x4F) & 1) != 0))
        {
            B(0x1B1, B(0x1B1) + 1);
            var final = B(0x1B1) == 4;
            if (final)
            {
                B(0x1B1, 0); B(0x1B0, 0); B(0x1661, 0); B(0xD8A, 0); B(0x1BF, 0);
            }
            RequestMusic(); return RequestScript(final ? (byte)0x3F : (byte)0x3D);
        }
        if (B(0x1A0) == 0x16 && (B(0x183) & 1) != 0 && B(0x1B0) >= 5)
        {
            B(0xEA3, 0x53); B(0x183, B(0x183) & 0xFE); return RequestScript(0x42);
        }
        return null;
    }

    private void RequestMusic() { B(0x1306, 0x0D); B(0x1308, 0); }

    private OriginalFieldEncounterTick RequestScript(byte script)
    {
        B(0x1D8, script); B(0x1648, 0x80);
        return new(OriginalFieldEncounterOutcome.ScriptRequested, Script: script);
    }

}
