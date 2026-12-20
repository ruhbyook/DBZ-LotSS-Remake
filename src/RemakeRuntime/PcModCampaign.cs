using System.Text.Json.Serialization;

namespace DbzLotss.RemakeRuntime;

// Curve is the stable save identity. Join.Actor supplies the rules slot.
// Fighter optionally supplies a sheet, portrait and attacks. A form change never changes who earns the XP.
public sealed record PcModHero(int Curve, string Name, PcLevel[] Levels, int PortraitStyle = 0,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Fighter = null)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PcNamekStart? FromNamek { get; init; }

    // Optional absolute totals, indexed by level minus one. Zero opts a level out.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int[]? PreviousBaseBp { get; init; }
}

// The original roster slot is independent of the sprite or a borrowed body.
public sealed record PcNamekStart(int SourceCurve, int Actor, int Level);
public sealed record PcModCampaignEdit(string Id, int Script, string Mode, PcModStoryStep[] Steps,
    int? Map = null, string? IfFlag = null, string? UnlessFlag = null, int? SetQuest = null, int? ClearQuest = null)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? IfQuest { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? UnlessQuest { get; init; }
}

public sealed partial class PcModStoryBook
{
    internal PcModHero[] Heroes { get; private set; } = [];
    internal Dictionary<string, PcModCampaignEdit> Edits { get; } = new();
    internal HashSet<string> Chapters { get; } = [];
    private bool ValidCurve(int id) => id is >= 0 and <= 12 || Heroes.Any(h => h.Curve == id);
    private static bool ValidKeys(params string?[] keys) => keys.All(k => k == null || PcModFiles.ValidId(k));

    private void IndexExtensions(PcGameData data, PcModStory story)
    {
        if (story.Heroes is not { Length: <= 64 } || story.Campaign is not { Length: <= 128 })
            throw new InvalidDataException("Check the heroes and campaign lists.");
        var ids = new HashSet<int>();
        var imports = new HashSet<int>();
        foreach (var hero in story.Heroes)
        {
            if (hero == null || hero.PortraitStyle is < 0 or > 12 || hero.Curve is < 128 or > 191 || !ids.Add(hero.Curve) ||
                hero.Levels is not { Length: >= 1 and <= 99 } || data.BattleUi == null ||
                string.IsNullOrWhiteSpace(hero.Name) || hero.Name.Length > 7 ||
                hero.Name.Any(c => !data.BattleUi.Glyphs.ContainsKey(c.ToString())))
                throw new InvalidDataException("Use a unique hero curve 128..191, 1..99 levels and a name up to 7 glyphs.");
            if (hero.PreviousBaseBp is {} previous &&
                (previous.Length > hero.Levels.Length || previous.Any(bp => bp is < 0 or > 999999999)))
                throw new InvalidDataException($"Check {hero.Name}'s previous BP totals.");
            if (hero.FromNamek is {} link && (link.SourceCurve is <0 or >7 || !imports.Add(link.SourceCurve) ||
                !data.Actors.Any(a => a.Id == link.Actor) || link.Level < 1 || link.Level > hero.Levels.Length))
                throw new InvalidDataException("Choose a unique Namek party member and a valid chapter actor and level.");
            for (int i = 0; i < hero.Levels.Length; i++)
            {
                var row = hero.Levels[i];
                if (row == null || row.Level != i+1 || row.Hp is < 1 or > 65535 ||
                    row.Ki is < 0 or > 65535 || row.Bp is < 0 or > 999999999 || i == 0 && row.Bp == 0 ||
                    row.Rage is < 0 or > 255 || row.Experience is < 0 or > 0xFFFFFF ||
                    i > 0 && row.Experience <= hero.Levels[i-1].Experience)
                    throw new InvalidDataException($"Check {hero.Name} level {i+1} and its cumulative XP.");
            }
        }
        Heroes = story.Heroes;
        foreach (var edit in story.Campaign)
        {
            if (edit == null || !PcModFiles.ValidId(edit.Id) || edit.Id == Ending ||
                (edit.Script is < 0 or > 76 && edit.Script != 81) || edit.Mode is not ("before" or "replace" or "skip") ||
                edit.Steps == null || (edit.Mode == "skip") != (edit.Steps.Length == 0) ||
                edit.Map != null && !data.Maps.Any(m => m.Id == edit.Map) ||
                edit.IfQuest is < 0 or > 255 || edit.UnlessQuest is < 0 or > 255 ||
                edit.SetQuest is < 0 or > 255 || edit.ClearQuest is < 0 or > 255 ||
                !ValidKeys(edit.IfFlag, edit.UnlessFlag) || !Edits.TryAdd(edit.Id, edit) ||
                story.Field.Any(f => f?.Id == edit.Id) ||
                edit.Steps.Any(s => s?.Travel != null || s?.Chapter != null))
                throw new InvalidDataException("Check the campaign edit ID, script, mode and steps. Keep the original field location.");
        }
        foreach (var s in story.AfterNamek.Concat(story.Field.SelectMany(f => f?.Steps ?? [])))
            if (s?.Chapter != null) Chapters.Add(s.Chapter);
    }

    private void ValidateExtensionStep(string id, PcModStoryStep step)
    {
        if (!ValidKeys(step.Chapter, step.SetFlag, step.ClearFlag, step.IfFlag) ||
            (step.IfFlag == null) != (step.Otherwise == null) ||
            step.Chapter != null && (step.Travel == null || step.Travel == "return") ||
            step.Arrival is {} point && (step.Travel == null || !Maps.TryGetValue(step.Travel, out var map) ||
                !map.Open(point.X, point.Y)))
            throw new InvalidDataException("Check chapter destination, arrival or conditional branch in " + id);
        // Temporary changes restore a snapshot on exit. Never silently undo a permanent change.
        if (step.Permanent && Definitions[id].Any(s => s is { Permanent: false } &&
            (s.Join != null || s.Leave != null || s.Transform != null)))
            throw new InvalidDataException("Keep temporary and permanent party changes in separate events: " + id);
    }

    internal void InstallHeroes(PcGameData data)
    {
        if (Heroes.Length == 0) return;
        data.FieldMenuArtwork = data.FieldMenuArtwork?.WithHeroStyles(Heroes);
        data.Combat = data.Combat.WithHeroSlots();
        data.BattleUi = data.BattleUi!.WithHeroLabels();
        foreach (var hero in Heroes)
        {
            data.Curves.Add(new(hero.Curve, hero.Name, hero.Levels));
            data.Combat.LevelCaps[hero.Curve] = (byte)hero.Levels.Length;
            data.BattleUi.Labels.Add(hero.Curve, hero.Name.Select(c => (byte)data.BattleUi.Glyphs[c.ToString()]).ToArray());
        }
    }
}

public sealed partial class PcSave
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ModChapter { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<PcFighter>? ModReserve { get; set; }
}

public sealed partial class PcSession
{
    public bool HasModFlag(string key) => State.StoryFlags.Contains("mod-flag:" + key);
    private bool FlagsMatch(string? required, string? excluded) =>
        (required == null || HasModFlag(required)) && (excluded == null || !HasModFlag(excluded));
    private bool Matches(PcModFieldEvent e) => !State.StoryFlags.Contains("consumed:"+e.Id) && (e.Chapter == null || State.ModChapter == e.Chapter) &&
        FlagsMatch(e.IfFlag, e.UnlessFlag);

    private bool Applies(PcModCampaignEdit edit, int script) =>
        edit.Script == script && (edit.Map == null || edit.Map == State.Map) &&
        FlagsMatch(edit.IfFlag, edit.UnlessFlag) &&
        (edit.IfQuest == null || QuestFlag(edit.IfQuest.Value)) &&
        (edit.UnlessQuest == null || !QuestFlag(edit.UnlessQuest.Value));

    // Some original triggers are polled every frame until their native action
    // changes a quest bit. A replacement must let the player walk away.
    private bool AutomaticFieldRequest(int script)
    {
        if (Content.ModStory?.Edits.Values.FirstOrDefault(e => Applies(e, script)) is
            { Mode: "skip" or "replace" } edit && EventDone(edit.Id)) return false;
        State.PendingFieldScript = script;
        StartPendingStory();
        return true;
    }

    // Intercept the request before the native event takes ownership of the field.
    // A saved 'before' event resumes through the same dispatcher exactly once.
    private bool TryCampaignEdit()
    {
        if (Content.ModStory is not {} book || State.ModEvent != null ||
            State.ModLocation != null || State.PendingFieldScript is not int script) return false;
        foreach (var edit in book.Edits.Values)
        {
            if (!Applies(edit, script)) continue;
            State.PendingFieldScript = null;
            if (edit.Mode == "skip")
            {
                State.StoryFlags.Add("mod-event:" + edit.Id);
                CompleteCampaignEdit(edit.Id);
            }
            else
            {
                State.ModEvent = new() { Id = edit.Id };
                EnterModStep(State.ModEvent);
            }
            return true;
        }
        return false;
    }

    private void CompleteCampaignEdit(string id)
    {
        if (Content.ModStory?.Residents.GetValueOrDefault(id) is { } npc)
        {
            if (npc.SetQuest is int add) QuestFlag(add, true);
            if (npc.ClearQuest is int remove) QuestFlag(remove, false);
            return;
        }
        if (Content.ModStory?.Edits.GetValueOrDefault(id) is not {} edit) return;
        if (edit.SetQuest is int set) QuestFlag(set,true);
        if (edit.ClearQuest is int clear) QuestFlag(clear,false);
        if (edit.Mode != "before") return;
        State.PendingFieldScript = edit.Script;
        StartPendingStory(resumeOriginal: true);
    }

    private void ValidateExtensions()
    {
        if (Content.ModStory == null && State.ModChapter == null && State.ModReserve == null) return;
        if (State.ModChapter is {} chapter && Content.ModStory?.Chapters.Contains(chapter) != true)
            throw new InvalidDataException("This save needs its original chapter.");
        if (State.ModReserve != null && (Content.ModStory == null || State.ModReserve.Count > 77 ||
            State.ModReserve.Any(p => p?.Curve == null) ||
            State.ModReserve.Select(p => p.Curve).Distinct().Count() != State.ModReserve.Count))
            throw new InvalidDataException("Invalid reserve roster.");
        foreach (var p in State.Party.Concat(State.ModReserve ?? []))
            if (p.NamekHpBonus is < 0 or > 6553 || p.NamekHpBonus > 0 && p.Curve is null or < 128 ||
                p.Curve >= 128 && !Data.Curves.Any(c => c.Id == p.Curve && c.Levels.Any(l => l.Level == p.Level)))
                throw new InvalidDataException("Missing mod hero or level.");
    }
}
