using System.Text.Json.Serialization;

namespace DbzLotss.RemakeRuntime;

// Placements belong to a room instance or the field. The same NPC definition
// can be reused by many rooms, so never edit that shared definition in place.
public sealed record PcModNpc(int Map, int? Door, int Npc, int X, int Y, int HalfWidth, int HalfHeight,
    int? HiddenFlag, int? TriggerCondition)
{
    public string? Image { get; init; }
    public bool Removed { get; init; }
    public string Trigger { get; init; } = "original";
    public bool Repeat { get; init; } = true;
    public string? IfFlag { get; init; }
    public string? UnlessFlag { get; init; }
    public int? SetQuest { get; init; }
    public int? ClearQuest { get; init; }
    public int? Item { get; init; }
    public int? Money { get; init; }
    public int PatrolX { get; init; }
    public int PatrolY { get; init; }
    public PcModText[] Lines { get; init; } = [];
    public PcModStoryStep[] Steps { get; init; } = [];
    public Dictionary<int, int> RuleFlags { get; init; } = [];
    [JsonIgnore] public bool Custom => Trigger is "talk" or "contact" or "step";
    [JsonIgnore] public string Key => Door is int d ? $"npc-room-{d}-{Npc}" : $"npc-map-{Map}-{Npc}";

    public static PcModNpc From(int map, int? door, PcNpcPlacement n) =>
        new(map, door, n.Id, n.X, n.Y, n.HalfWidth, n.HalfHeight, n.HiddenFlag, n.TriggerCondition);

    internal PcNpcPlacement Apply(PcNpcPlacement n) => n with
    {
        X = X, Y = Y, Image = Image ?? n.Image, HalfWidth = HalfWidth, HalfHeight = HalfHeight,
        HiddenFlag = HiddenFlag, TriggerCondition = TriggerCondition, Edit = this,
        TriggerScript = Trigger == "original" ? n.TriggerScript : null
    };

    internal PcNpcPlacement Position(PcNpcPlacement n, long clock)
    {
        int distance = Math.Max(Math.Abs(PatrolX), Math.Abs(PatrolY));
        if (distance == 0) return n;
        int offset = distance - Math.Abs(distance - (int)(clock / 3 % (distance * 2)));
        return n with { X = X + PatrolX * offset / distance, Y = Y + PatrolY * offset / distance };
    }
}

public sealed partial class PcModStoryBook
{
    internal Dictionary<string, PcModNpc> Residents { get; } = [];
    private readonly Dictionary<(string, int, int, int), string> localLines = [];

    private void IndexResidents(PcGameData data, PcModStory story)
    {
        if (story.Residents == null) return;
        foreach (var edit in story.Residents)
        {
            if (edit == null || !Residents.TryAdd(edit.Key, edit) || story.Field.Any(e => e?.Id == edit.Key) ||
                Edits.ContainsKey(edit.Key) || data.Maps.FirstOrDefault(m => m.Id == edit.Map) is not { } map)
                throw new InvalidDataException("Unknown map or duplicate NPC edit.");
            var placements = edit.Door is int door
                ? data.Rooms.FirstOrDefault(r => r.Map == edit.Map && r.Door == door)?.Npcs : map.Npcs;
            var original = placements?.FirstOrDefault(n => n.Id == edit.Npc);
            var definition = data.Npcs.FirstOrDefault(n => n.Id == edit.Npc);
            bool Outside(int x, int y) => (uint)x >= map.Width || (uint)y >= map.Height;
            if (original == null || definition == null ||
                (edit.X != original.X || edit.Y != original.Y || edit.PatrolX != 0 || edit.PatrolY != 0) &&
                    (Outside(edit.X, edit.Y) || Outside(edit.X + edit.PatrolX, edit.Y + edit.PatrolY)) ||
                edit.Item != null && (definition.SourceKind != "item" || !data.Items.Any(i => i.Id == edit.Item)) ||
                edit.Money != null && (definition.Money == 0 || edit.Money is < 0 or > 999) ||
                edit.HalfWidth is < 1 or > 127 || edit.HalfHeight is < 1 or > 127 ||
                edit.Image != null && !data.Images.Any(i => i.Id == edit.Image && i.Width <= 64 && i.Height <= 64) ||
                edit.Trigger is not ("original" or "talk" or "contact" or "step" or "silent") ||
                original.TriggerCondition == 254 && edit.TriggerCondition != 254 ||
                edit.HiddenFlag is < 0 or > 255 || edit.TriggerCondition is < 0 or > 255 ||
                edit.SetQuest is < 0 or > 255 || edit.ClearQuest is < 0 or > 255 ||
                !ValidKeys(edit.IfFlag, edit.UnlessFlag) || edit.Lines == null || edit.RuleFlags == null ||
                edit.Steps == null || edit.Steps.Any(s => s == null || s.Travel != null || s.Chapter != null))
                throw new InvalidDataException($"Check the placement, sprite, flags and actions for {edit.Key}.");
            if (edit.Trigger == "original" &&
                (edit.X != original.X || edit.Y != original.Y || edit.TriggerCondition != original.TriggerCondition) &&
                (original.X >= map.Width || original.Y >= map.Height))
                throw new InvalidDataException($"Choose a custom trigger before moving the off-map NPC {edit.Key}.");
            foreach (var (index, flag) in edit.RuleFlags)
                if ((uint)index >= definition.Rules.Length || definition.Rules[index].Kind is not ("if-flag" or "set-flag") ||
                    flag is < 0 or > 255) throw new InvalidDataException("Invalid quest rule for " + edit.Key);
            foreach (var line in edit.Lines)
            {
                if (line == null || line.Text == null ||
                    !definition.Rules.Any(r => r.Kind == "message" && r.Value == line.Script) ||
                    data.Messages.FirstOrDefault(m => m.Id == line.Script) is not { } script ||
                    (uint)line.Operation >= script.Operations.Length ||
                    script.Operations[line.Operation] is not { Kind: "text", Pages: { } pages } ||
                    (uint)line.Page >= pages.Length ||
                    !localLines.TryAdd((edit.Key, line.Script, line.Operation, line.Page), PcModFiles.FitPage(line.Text)))
                    throw new InvalidDataException("Invalid dialogue page for " + edit.Key);
            }
        }
    }

    internal void InstallResidents(PcGameData data)
    {
        if (Residents.Count == 0) return;
        data.LocalLines = localLines;
        foreach (var group in Residents.Values.GroupBy(r => (r.Map, r.Door)))
        {
            // Keep stable IDs and original ordering for cutscenes and save checks.
            var edits = group.ToDictionary(e => e.Npc);
            PcNpcPlacement[] Apply(PcNpcPlacement[] source) => source.Select(n =>
                edits.TryGetValue(n.Id, out var edit) ? edit.Apply(n) : n).ToArray();
            if (group.Key.Door is int door)
            {
                int i = data.Rooms.FindIndex(r => r.Door == door);
                data.Rooms[i] = data.Rooms[i] with { Npcs = Apply(data.Rooms[i].Npcs) };
            }
            else
            {
                int i = data.Maps.FindIndex(m => m.Id == group.Key.Map);
                var map = data.Maps[i].CopyForEdit();
                map.Npcs = Apply(map.Npcs);
                data.Maps[i] = map;
            }
        }
    }
}

public sealed partial class PcSession
{
    private bool ResidentVisible(PcModNpc edit) => !edit.Removed && FlagsMatch(edit.IfFlag, edit.UnlessFlag) &&
        (!edit.Custom || edit.Repeat || !EventDone(edit.Key));

    private bool InvokeResident(PcModNpc edit)
    {
        if (State.ModEvent != null || State.Story != null || !ResidentVisible(edit)) return false;
        State.ModEvent = new() { Id = edit.Key };
        EnterModStep(State.ModEvent);
        return true;
    }

    private bool ResidentStep(PcModStoryBook book)
    {
        if (book.Residents.Count == 0 || State.ModLocation != null) return false;
        foreach (var n in VisibleNpcs)
        {
            if (n.Edit is not { Trigger: "step" } edit || Math.Abs(n.X - State.X) > 6 || Math.Abs(n.Y - State.Y) > 6) continue;
            if (State.ModStepContact == edit.Key) return false;
            State.ModStepContact = edit.Key;
            return InvokeResident(edit);
        }
        if (State.ModStepContact is { } last && book.Residents.ContainsKey(last)) State.ModStepContact = null;
        return false;
    }
}
