using System.Text.Json.Serialization;

namespace DbzLotss.RemakeRuntime;

public sealed record PcModEnemy(int? Actor, string? Fighter = null, int Level = 1);
public sealed record PcModFormation(int Weight, PcModEnemy[] Members);
public sealed record PcModZone(int Id, string Name, int Chance, PcModFormation[] Groups)
{
    [JsonIgnore] public int TotalWeight => Groups.Sum(g => g.Weight);

    public PcModFormation Pick(int roll)
    {
        foreach (var group in Groups)
            if ((roll -= group.Weight) < 0) return group;
        throw new ArgumentOutOfRangeException(nameof(roll));
    }
}

// Positive IDs name local zones. Zero explicitly suppresses ordinary battles.
// A missing setting inherits the next broader scope, down to the original game.
public sealed record PcModEncounterLayer(string Map)
{
    public PcModZone[] Zones { get; init; } = [];
    public Dictionary<int,int> Tiles { get; init; } = [];
    public Dictionary<int,int> Regions { get; init; } = [];
    public int? Default { get; init; }

    public int? At(int cell,int region) => Tiles.TryGetValue(cell,out int tile) ? tile :
        Regions.TryGetValue(region,out int zone) ? zone : Default;

    // The original region lookup uses camera pages, not the player's tile number.
    public static PcRegion? RegionAt(PcMap map,int x,int y)
    {
        int pageX = Math.Clamp(x-128,0,Math.Max(0,map.Width-256)) >> 8;
        int pageY = Math.Clamp(y-120,0,Math.Max(0,map.Height-224)) >> 8;
        foreach (var r in map.Regions)
            if (pageX >= r.MinX && pageX < ((r.MaxX+1)&255) && pageY >= r.MinY && pageY < ((r.MaxY+1)&255)) return r;
        return null;
    }
}

public sealed partial class PcModStoryBook
{
    internal Dictionary<string,PcModEncounterLayer> EncounterLayers { get; } = new();
    internal Dictionary<PcModFormation,PcEncounter> Formations { get; } = new();

    internal void CompileFormation(PcModFormation group,PcEncounter[] templates,HashSet<int> actors)
    {
        if (group == null || group.Weight is < 1 or > 1000 || group.Members is not { Length: >= 1 and <= 5 })
            throw new InvalidDataException($"Formation needs 1-5 enemies per group and weights from 1 to 1000.");
        var members = group.Members.Select(enemy =>
        {
            if (enemy?.Actor is int actor && enemy.Fighter == null && actors.Contains(actor)) return actor;
            if (enemy?.Fighter is {} id && enemy.Actor == null &&
                Cast.TryGetValue(id,out var ranks) && ranks.TryGetValue(enemy.Level,out var foe)) return foe.Actor.Id;
            throw new InvalidDataException($"Unknown enemy or level in formation.");
        }).ToArray();
        // Preserve native formations and drop tables for matching groups.
        // A mixed party borrows the closest regular formation of the same size.
        var model = templates.Where(g => g.Slots.Count(i => i.HasValue) == members.Length)
            .MaxBy(g => g.Slots.OfType<int>().Zip(members).Count(p => p.First == p.Second))
            ?? throw new InvalidDataException("No compatible enemy formation.");
        int next = 0;
        Formations[group] = new(model.Id,model.Slots.Select(i => i.HasValue ? (int?)members[next++] : null).ToArray());
    }

    internal void IndexEncounters(PcGameData data,PcModEncounterLayer[]? layers)
    {
        if (layers == null) return;
        var templates = AvailableEncounters(data).ToArray();
        var actors = templates.SelectMany(g => g.Slots.OfType<int>()).ToHashSet();
        foreach (var layer in layers)
        {
            if (layer == null || string.IsNullOrEmpty(layer.Map) || !EncounterLayers.TryAdd(layer.Map,layer) ||
                layer.Zones is not { Length: <= 64 } || layer.Tiles == null || layer.Regions == null)
                throw new InvalidDataException("Check encounter maps and use up to 64 zones per map.");
            var field = data.Maps.FirstOrDefault(m => m.Id < 48 && "Campaign " + m.Id == layer.Map);
            int size = field != null ? field.Width/16*(field.Height/16) :
                Maps.TryGetValue(layer.Map,out var map) ? map.Width*map.Height : 0;
            var ids = new HashSet<int> { 0 };
            foreach (var zone in layer.Zones)
            {
                if (zone == null || zone.Id <= 0 || !ids.Add(zone.Id) || string.IsNullOrWhiteSpace(zone.Name) ||
                    zone.Name.Length > 40 || zone.Chance is < 1 or > 100 || zone.Groups is not { Length: >= 1 and <= 16 })
                    throw new InvalidDataException($"Check zone names, frequencies and groups on {layer.Map}.");
                foreach (var group in zone.Groups)
                {
                    CompileFormation(group,templates,actors);
                }
            }
            if (size == 0 || layer.Tiles.Any(p => (uint)p.Key >= size || !ids.Contains(p.Value)) ||
                layer.Regions.Any(p => field == null || !field.Regions.Any(r => r.Region == p.Key) || !ids.Contains(p.Value)) ||
                layer.Default is int d && !ids.Contains(d))
                throw new InvalidDataException($"Unknown encounter map, tile, region or zone on {layer.Map}.");
        }
    }
}

public sealed partial class PcSave
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public uint ModEncounterSeed { get; set; }
}

public sealed partial class PcSession
{
    internal PcModOpponent? OpponentAt(int index) =>
        State.Battle is {} battle && (uint)index < battle.Enemies.Count
            ? Content.Data.ZoneOpponent(battle.Enemies[index]) ?? ModOpponent : null;

    // Independent of the native attack RNG and the frame counter. Otherwise
    // regular movement intervals can repeatedly roll the same group.
    private int EncounterRoll(int count)
    {
        uint seed = State.ModEncounterSeed;
        if (seed == 0) seed = (uint)(State.AttackRandom << 16 | State.DefenseRandom) | 1u;
        seed ^= seed << 13;
        seed ^= seed >> 17;
        seed ^= seed << 5;
        State.ModEncounterSeed = seed;
        return (int)(((ulong)seed * (uint)count) >> 32);
    }

    private bool TryZoneEncounter()
    {
        if (Content.ModStory is not { EncounterLayers.Count: > 0 } book || State.RoomDoor != null ||
            State.ModEvent != null || State.Story != null) return false;
        bool campaign = State.ModLocation == null;
        string key = State.ModLocation?.Id ?? "Campaign " + State.Map;
        if (!book.EncounterLayers.TryGetValue(key,out var layer)) return false;
        var field = campaign ? Data.Map(State.Map) : null;
        // Match Studio's tile-center sampling even when a camera boundary bisects a tile.
        int region = field == null ? -1 : PcModEncounterLayer.RegionAt(field,State.X/16*16+8,State.Y/16*16+8)?.Region ?? -1;
        int columns = field == null ? ModMap.Width : field.Width/16;
        if (layer.At(State.Y/16*columns+State.X/16,region) is not int id) return false;
        if (id == 0) return true;
        if (!EncounterDue()) return true;
        var zone = layer.Zones.First(z => z.Id == id);
        if (EncounterRoll(100) >= zone.Chance || EncounterPrevented(campaign)) return true;
        var group = zone.Pick(EncounterRoll(zone.TotalWeight));
        BeginFormation(book.Formations[group],group.Members);
        return true;
    }

    private bool EncounterDue()
    {
        if ((FrameCounter & 1) != 0) return false;
        State.EncounterDelay = unchecked((byte)(State.EncounterDelay - 1));
        if (State.EncounterDelay < 128) return false;
        State.EncounterDelay = 59;
        return true;
    }

    private bool EncounterPrevented(bool campaign)
    {
        var prevention = PcEncounterAvoidance.Advance(State.EncounterAvoidance);
        State.EncounterAvoidance = prevention.Counter;
        if (prevention.Suppressed) return true;
        if (!campaign) return false;
        if (!prevention.Active)
        {
            if (TryTimedFriezaEncounter() || TryNamekChaseEncounter()) return true;
        }
        else if (State.Map == 24)
        {
            var field = BindNamekChaseField();
            field.Encounters = (field.Encounters + 1) & 255;
        }
        if (State.Map != 24) CountOrdinaryFieldEncounter();
        return false;
    }
}
