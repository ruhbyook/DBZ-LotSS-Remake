using System.Text.Json.Serialization;

namespace DbzLotss.RemakeRuntime;

// One step is a normal field conversation, optionally followed by a campaign
// encounter. The next step waits for the game's own reward screens to finish.
public sealed record PcModStoryStep(string[] Pages, int? Encounter = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Opponent = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Level = null)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PcSagaBeat? Beat {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcIntervention? Action {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcSequence? Sequence {get;init;}
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PcModReward? Reward { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PcModBoss? Boss { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Label { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Yes { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? No { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Next { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Travel { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PcModCue? Cue { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Film { get; init; }
    // Only the speaker's appearance during this step changes. It never writes
    // through to the event's trigger, route or default image.
    public const string HideEventSprite = "hidden";
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? EventSprite { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PcModAlly? Join { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Leave { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PcModForm? Transform { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Permanent { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Chapter { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? SetFlag { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ClearFlag { get; init; }
    // When false, skip this step entirely (including travel and side effects).
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? IfFlag { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Otherwise { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PcModWorldOrigin? Arrival { get; init; }
}
public sealed record PcModCue(string Image, int FromX, int FromY, int ToX, int ToY, int Frames, string? FinalImage = null);
public sealed record PcModAlly(int Actor, int Curve, int Level);
public sealed record PcModForm(int Curve, int Actor)
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public int? SpriteCurve { get; init; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public int MinLevel { get; init; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public int Hp { get; init; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public int Ki { get; init; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public int Bp { get; init; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public int? PreviousBp { get; init; }
    internal bool Accepts(PcModForm saved) => this == saved ||
        (PreviousBp == saved.Bp && saved.PreviousBp == null && (this with { Bp = saved.Bp, PreviousBp = null }) == saved);
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public string? Failure { get; init; }
}
public sealed record PcModFieldEvent(string Id, int Map, int X, int Y, string Image,
    PcModStoryStep[] Steps, string? Requires = null)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Location { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Door { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PcModShopRow[]? Shop { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PcModCourse? Training { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcPatrol? Route {get;init;}
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool FacePlayer { get; init; }
    public string Trigger { get; init; } = "talk";
    public bool Repeat { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Chapter { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? IfFlag { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? UnlessFlag { get; init; }
}
public sealed record PcModStory(PcModFieldEvent[] Field, PcModStoryStep[] AfterNamek)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PcSaga? Saga {get;init;}
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PcModNpc[]? Residents { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PcModMapPatch[]? MapPatches { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PcModHouse[]? Houses { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PcModTunnel[]? Tunnels { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PcModEncounterLayer[]? Encounters { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PcModDropRule[]? Drops { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<int,PcModShopRow[]>? Shops { get; init; }
    public PcModMap[] Maps { get; init; } = [];
    public PcModFilm[] Films { get; init; } = [];
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PcModCard[]? Cards { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PcModSound[]? Audio { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PcModSample[]? Samples { get; init; }
    public PcModHero[] Heroes { get; init; } = [];
    public PcModCampaignEdit[] Campaign { get; init; } = [];
}

public sealed partial class PcModStoryBook
{
    internal PcModCard[] Cards { get; private set; }=[];
    public const int MapLimit=1024, FieldLimit=4096;
    public const string Ending = "after-namek";
    internal Dictionary<(string? Area,int Map,int? Door),List<PcModFieldEvent>> ByLocation { get; }=[];
    internal Dictionary<int,PcModFieldEvent> ByNpc { get; }=[];
    public Dictionary<string, PcNpcPlacement> Npcs { get; } = new();
    public Dictionary<string, (int Map, string? Requires)> Locations { get; } = new();
    public Dictionary<string, (int Script, int? Encounter)[]> Events { get; } = new();
    internal Dictionary<string, Dictionary<int, PcModOpponent>> Cast { get; set; } = new();
    internal Dictionary<(string Event, int Step), PcModOpponent> Opponents { get; } = new();
    public List<PcMessageScript> Scripts { get; } = [];

    // Field groups run without a boss script, training rules or a story-specific cutscene.
    public static IEnumerable<PcEncounter> AvailableEncounters(PcGameData data)
    {
        var groups = data.Maps.SelectMany(m => m.Regions).SelectMany(r => r.Groups).ToHashSet();
        return data.Encounters.Where(e => groups.Contains(e.Id) && e.Slots.Any(slot => slot.HasValue));
    }

    public static PcModStoryBook Compile(PcGameData data, PcModStory story)
    {
        if (story.Field is not { Length: <= FieldLimit } || story.AfterNamek is null)
            throw new InvalidDataException("Provide field and afterNamek lists with at most 4096 field events.");
        var book = new PcModStoryBook { Cards=story.Cards ?? [] };
        data=PcModCard.Catalog(data,story.Cards);
        book.IndexPatches(data, story.MapPatches);
        book.IndexMaps(data, story);
        book.IndexShops(data,story);
        book.IndexExtensions(data, story);
        book.IndexFilms(data, story.Films);
        book.IndexSaga(data,story);
        book.IndexResidents(data, story);
        var groups = AvailableEncounters(data).Select(e => e.Id).ToHashSet();
        foreach (var scene in story.Field)
        {
            if (scene is null || !PcModFiles.ValidId(scene.Id) || scene.Id == Ending)
                throw new InvalidDataException($"Invalid field event ID '{scene?.Id}'. Choose a unique ID.");
            if (book.Field.TryGetValue(scene.Id, out var duplicate))
                throw new InvalidDataException($"Duplicate event '{scene.Id}' on {scene.Location ?? $"campaign map {scene.Map}"}. Already used on {duplicate.Location ?? $"campaign map {duplicate.Map}"}.");
            if (scene.Requires is not null && !book.Events.ContainsKey(scene.Requires))
                throw new InvalidDataException($"Event '{scene.Id}' requires '{scene.Requires}'. Requires must name an earlier field event.");
            var map = data.Maps.SingleOrDefault(m => m.Id == scene.Map);
            if (!ValidKeys(scene.Chapter, scene.IfFlag, scene.UnlessFlag) ||
                scene.Chapter != null && !book.Chapters.Contains(scene.Chapter) ||
                scene.Door is int door && (scene.Location != null || !data.Rooms.Any(r => r.Door == door && r.Map == scene.Map)) ||
                map is null || scene.Trigger is not ("talk" or "step") ||
                scene.X < 8 || scene.Y < 8 || (scene.Location is null
                    ? scene.X >= map.Width - 8 || scene.Y >= map.Height - 8
                    : !book.Maps.TryGetValue(scene.Location, out var area) || !area.Open(scene.X,scene.Y)) ||
                !(scene.Location != null && scene.Image?.StartsWith("fighter/", StringComparison.Ordinal) == true) &&
                !data.Images.Any(i => i.Id == scene.Image && i.Width <= 64 && i.Height <= 64))
                throw new InvalidDataException("Check the map, position and image for " + scene.Id);
            if(scene.Route is {} route && (scene.Location==null || route.Mode is not ("Chase" or "Flee" or "Loop") ||
                route.Speed is <1 or >3600 || route.Delay is <0 or >36000 || route.Points is not {Length:<=64} ||
                route.Mode=="Loop" && route.Points.Length==0 || route.Points.Any(p=>p==null || Math.Abs((long)p.X)>65535 || Math.Abs((long)p.Y)>65535 ||
                    !book.Maps[scene.Location].Contains(scene.X+p.X,scene.Y+p.Y))))
                throw new InvalidDataException("Check movement path and map boundaries for "+scene.Id);
            book.Field.Add(scene.Id, scene);
            book.Locations.Add(scene.Id, (scene.Map, scene.Requires));
            book.Npcs.Add(scene.Id, new(20000 + book.Npcs.Count, 0, scene.X, scene.Y, 7, 8, null, null, null, scene.Image));
            var key=(scene.Location,scene.Location==null ? scene.Map : -1,scene.Door);
            if(!book.ByLocation.TryGetValue(key,out var local))book.ByLocation.Add(key,local=[]);
            local.Add(scene);
            book.ByNpc.Add(book.Npcs[scene.Id].Id,scene);
            if (scene.Training is {} course)
            {
                if (scene.Shop!=null || scene.Steps is not {Length:0} || scene.Trigger!="talk" || !scene.Repeat ||
                    !PcOptionalTrainingRules.Venues.Contains(course.Venue) || course.Sessions is <1 or >15 ||
                    !data.Rooms.Any(r=>r.Door==course.Venue && r.Npcs.Any(n=>n.Id is 15 or 26 or 30)))
                    throw new InvalidDataException("Check the training location and session limit at "+scene.Id);
            }
            else if (scene.Shop != null)
            {
                if (scene.Trigger != "talk" || !scene.Repeat || scene.Steps is not {Length:0})
                    throw new InvalidDataException("Merchants must be repeatable Talk events with no extra steps.");
                PcModShopRow.Validate(data,scene.Shop);
            }
            else Add(scene.Id, scene.Steps);
        }
        if (story.Tunnels is { Length: > 0 }) book.Tunnels = new(data,story.Tunnels);
        book.IndexHouses(data, story);
        book.IndexTunnels(data, story);
        if (story.AfterNamek.Length > 0) Add(Ending, story.AfterNamek);
        foreach (var hook in story.Campaign)
            if (hook.Mode != "skip") Add(hook.Id, hook.Steps);
        foreach (var npc in book.Residents.Values)
            if (npc.Custom) Add(npc.Key, npc.Steps);
        book.IndexAudio(data,story);
        return book;

        void Add(string id, PcModStoryStep[] steps)
        {
            if (steps is not { Length: >= 1 and <= 128 } || steps[^1]?.Encounter is not null || steps[^1]?.Opponent is not null)
                throw new InvalidDataException($"End {id} with dialogue after the last battle.");
            book.IndexSteps(data, id, steps);
            book.Events.Add(id, steps.Select(step =>
            {
                if (step is null || step.Pages is not { Length: >= 1 and <= 32 } ||
                    step.Opponent is not null && (step.Encounter != null || !PcModFiles.ValidId(step.Opponent)) ||
                    step.Level != null && step.Opponent == null ||
                    step.Encounter is int group && !groups.Contains(group))
                    throw new InvalidDataException($"Check the pages or encounter in {id}.");
                if (step.EventSprite is {} sprite &&
                    (!book.Field.TryGetValue(id, out var owner) || owner.Location == null ||
                     sprite != PcModStoryStep.HideEventSprite && !sprite.StartsWith("fighter/", StringComparison.Ordinal) &&
                     !data.Images.Any(image => image.Id == sprite && image.Width <= 64 && image.Height <= 64)))
                    throw new InvalidDataException($"Choose a valid map event sprite for {id} on a project map.");
                var pages = PcSagaBeat.Pages(step).Select(text => new PcDialoguePage(null, PcModFiles.FitPage(text), Family: 3)).ToArray();
                if (step.Yes != null && pages[^1].Text.Count(c => c == '\n') > 1)
                    throw new InvalidDataException("A Yes/No question needs the last line for choices in " + id);
                var script = 100000 + book.Scripts.Count;
                if (data.Messages.Any(m => m.Id == script)) throw new InvalidDataException("Story script ID collision.");
                book.Scripts.Add(new(script, [new("text", Pages: pages)]));
                return (script, step.Encounter);
            }).ToArray());
        }
    }
}

public sealed class PcModStoryProgress
{
    public required string Id { get; init; }
    public int Step { get; set; }
    public bool Won { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int Phase { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool ChangedRoster { get; set; }
    public List<PcFighter>? OriginalParty { get; set; }
    public Dictionary<int,int>? OriginalForms { get; set; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<int,PcModForm?>? PriorBoosts { get; set; }
    public PcStoryState? SuspendedEnding { get; init; }
    public PcNamekFieldState? Namek { get; init; }
    public PcNamekChaseField? Chase { get; init; }
    public PcLateFriezaField? Frieza { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PcFieldTravel? Travel { get; init; }
    public PcSpawn? Origin { get; init; }
}

public sealed partial class PcSave
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PcModStoryProgress? ModEvent { get; set; }
}

public sealed partial class PcSession
{
    private bool EventDone(string id) => State.StoryFlags.Contains("mod-event:" + id);
    private IEnumerable<PcNpcPlacement> StoryModNpcs
    {
        get
        {
            if (Content.ModStory is not {} book || State.Story is not null ||
                (State.ModLocation is null && State.ModEvent?.SuspendedEnding is not null)) yield break;
            var key=State.ModLocation is {} area ? (area.Id,-1,(int?)null) : ((string?)null,State.Map,State.RoomDoor);
            if (!book.ByLocation.TryGetValue(key,out var local)) yield break;
            foreach(var e in local)
                if (Matches(e) && (e.Repeat || !EventDone(e.Id)) && (e.Requires==null || EventDone(e.Requires)))
                {
                    var placement = MovingNpc(e,book.Npcs[e.Id]);
                    if (State.Dialogue != null && State.ModEvent?.Id == e.Id && CurrentModStep?.EventSprite is {} sprite)
                    {
                        if (sprite == PcModStoryStep.HideEventSprite) continue;
                        placement = placement with { Image = sprite };
                    }
                    yield return placement;
                }
        }
    }

    private bool TryStartModEvent(PcNpcPlacement npc)
    {
        if (Content.ModStory is not {} book || !book.ByNpc.TryGetValue(npc.Id,out var ev) ||
            npc!=MovingNpc(ev,book.Npcs[ev.Id]) || ev.Trigger!="talk") return false;
        if(ev.Shop!=null) OpenProjectShop(ev);
        else if(ev.Training!=null) StartCourse(ev);
        else
        {
            State.ModEvent=new(){Id=ev.Id};
            EnterModStep(State.ModEvent);
        }
        return true;
    }

    public bool CanContinueAfterNamek => ActiveEnding?.Phase == PcEndingPhase.EndCard &&
        State.ModEvent is null && !EventDone(PcModStoryBook.Ending) &&
        Content.ModStory?.Events.ContainsKey(PcModStoryBook.Ending) == true;

    public void ContinueAfterNamek()
    {
        if (!CanContinueAfterNamek) throw new InvalidOperationException("No chapter follows this ending.");
        PrepareNamekAllies();
        // Park the ending and its map-specific triggers. The party, items, hand, XP and RNG stay live.
        State.ModEvent = new() { Id = PcModStoryBook.Ending, SuspendedEnding = State.Story,
            Namek = State.NamekField, Chase = State.ChaseField, Frieza = State.LateFriezaField, Travel = State.FieldTravel,
            Origin = new(State.Map, State.X, State.Y, State.Facing) };
        State.Story = null;
        State.NamekField = null;
        State.ChaseField = null;
        State.LateFriezaField = null;
        State.FieldTravel = null;
        var earth = Data.InitialSpawn;
        (State.Map, State.X, State.Y, State.Facing) = (earth.Map, earth.X, earth.Y, earth.Facing);
        EnterModStep(State.ModEvent);
    }

    private bool ContinueModDialogue(int script)
    {
        if (State.ModEvent is not {} progress) return false;
        var step = Content.ModStory!.Events[progress.Id][progress.Step];
        if (step.Script != script) return false;
        if (step.Encounter is int encounter) BeginStoryBattle(encounter);
        else NextModStep(progress);
        return true;
    }

    private void NextModStep(PcModStoryProgress progress, string? branch = null)
    {
        var steps = Content.ModStory!.Events[progress.Id];
        progress.Won = false;
        progress.Phase=0; progress.ChangedRoster=false;
        var definitions = Content.ModStory.Definitions[progress.Id];
        var beat=definitions[progress.Step].Beat;
        if(beat is {Ending:true})
        {
            State.StoryFlags.Add("mod-flag:campaign-complete");
            if(beat.Postgame!=null) TravelMod(beat.Postgame,null);
            EnsureSagaLanding();
            branch="end";
        }
        string? target = branch ?? definitions[progress.Step].Next;
        progress.Step = target switch
        {
            null => progress.Step + 1,
            "end" => steps.Length,
            _ => Array.FindIndex(definitions, step => step.Label == target)
        };
        if (progress.Step < steps.Length) EnterModStep(progress);
        else
        {
            if (!EventDone(progress.Id)) State.StoryFlags.Add("mod-event:" + progress.Id);
            LeaveModEvent(completed: true, postgame: beat?.Postgame != null);
        }
    }

    private void FinishModVictory()
    {
        if (State.ModEvent is not {} progress) return;
        progress.Won = true;
        if (!VictoryPresentationActive) NextModStep(progress);
    }

    private void LeaveModEvent(bool completed = false, bool postgame = false)
    {
        if (State.ModEvent is {} leaving) RestoreModParty(leaving);
        if (!postgame && State.ModChapter == null && State.ModEvent is { SuspendedEnding: {} ending, Origin: {} origin })
        {
            State.ModLocation = null;
            State.Story = ending;
            State.NamekField = State.ModEvent.Namek;
            State.ChaseField = State.ModEvent.Chase;
            State.LateFriezaField = State.ModEvent.Frieza;
            State.FieldTravel = State.ModEvent.Travel;
            (State.Map, State.X, State.Y, State.Facing) = (origin.Map, origin.X, origin.Y, origin.Facing);
        }
        var id = State.ModEvent?.Id;
        State.ModEvent = null;
        if (completed && id != null) CompleteCampaignEdit(id);
    }

    private void ValidateModEvent()
    {
        ValidateExtensions();
        ValidateCourse();
        ValidateForms();
        ValidateHouseVisit();
        if (State.Battle?.Enemies.Any(e => e.ZoneEnemy != null && (Data.ZoneOpponent(e)?.Actor.Id != e.Id ||
            e.ZoneTurn is < 0 or > 1000000)) == true)
            throw new InvalidDataException("This battle needs its original encounter fighters and levels.");
        if (State.ModLocation is {} location && (Content.ModStory is not {} owner ||
            !owner.Maps.ContainsKey(location.Id) || !(State.Flying ? ModMap.Fly && ModMap.Contains(State.X, State.Y) : ModMap.Open(State.X, State.Y)) ||
            location.Origin is null || !Data.Maps.Any(m => m.Id == location.Origin.Map &&
                (uint)location.Origin.X < m.Width && (uint)location.Origin.Y < m.Height)))
            throw new InvalidDataException("This save needs its original map.");
        if (State.Battle is {} fight && (fight.ModTurn < 0 || fight.ModTurn > 1000000 ||
            fight.ModMoves?.Any(pair => (uint)pair.Key >= fight.Events.Count ||
                (fight.Events[pair.Key].EnemyActor ? OpponentAt(fight.Events[pair.Key].Actor) : ModHero(fight.Events[pair.Key].Actor))?.Moves.Any(m => m.Source.Id == pair.Value) != true) == true))
            throw new InvalidDataException("This battle needs its original moves.");
        if (State.ModEvent is not {} progress) return;
        if (progress.Id is null || Content.ModStory is not {} book || !book.Events.TryGetValue(progress.Id, out var steps) ||
            (uint)progress.Step >= steps.Length || EventDone(progress.Id) && book.Field.GetValueOrDefault(progress.Id)?.Repeat != true && !book.Edits.ContainsKey(progress.Id) && book.Residents.GetValueOrDefault(progress.Id)?.Repeat != true || State.Story is not null ||
            (progress.Id == PcModStoryBook.Ending && !(State.TestAssisted && progress.SuspendedEnding==null)) != (progress.SuspendedEnding is not null && progress.Origin is not null))
            throw new InvalidDataException("This save needs its original story event.");
        if (progress.SuspendedEnding is {} saved &&
            ((saved.FinalFrieza?.Ending ?? saved.ThirdFrieza?.Ending)?.Phase != PcEndingPhase.EndCard ||
             progress.Origin?.Map != 24 || State.Map != Data.InitialSpawn.Map))
            throw new InvalidDataException("Invalid post-Namek chapter origin.");
        if (progress.Phase<0 || progress.Phase>(book.Definitions[progress.Id][progress.Step].Boss?.Phases.Length ?? 0) ||
            progress.ChangedRoster && progress.Phase==0) throw new InvalidDataException("This save needs its original battle phases.");
        var step = steps[progress.Step];
        if (progress.Won ? !VictoryPresentationActive || State.Battle is not null :
            State.Battle is {} battle ? battle.Encounter != step.Encounter :
            State.Dialogue?.Script != step.Script || State.Dialogue.Page >= Data.Messages.Single(m => m.Id == step.Script).Operations[0].Pages!.Length)
            throw new InvalidDataException("The saved story step no longer matches story.json.");
    }
}
