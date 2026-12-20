namespace DbzLotss.RemakeRuntime;

public sealed record PcLesson(int Curve,string Move,int Level);
public sealed record PcGrowth(int Curve,PcLevel[] Rows);
public sealed record PcFieldSkin(int Curve,byte[] Pixels);
public sealed record PcWorldState(string Map,string Flag,string Variant)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool Independent {get;init;}
}
public sealed record PcSagaStart(string Map,string? Event,PcModAlly[] Team);
public sealed record PcSagaBeat(PcModAlly[]? Team,string? Title,bool Ending,string[] Credits,string? Postgame)
{
    internal static IEnumerable<string> Pages(PcModStoryStep step)
    {
        if(step.Beat?.Title is {} title)yield return title;
        foreach(var page in step.Pages)yield return page;
        foreach(var credit in step.Beat?.Credits ?? [])yield return credit;
    }
}

public sealed record PcSaga
{
    public Dictionary<string,PcModStoryStep[]> Templates {get;init;}=[];
    public PcArena[] Arenas {get;init;}=[];
    public PcAbility[] Abilities {get;init;}=[];
    public PcTechnique[] Skills {get;init;}=[];
    public PcStrategy[] Strategies {get;init;}=[];
    public PcLesson[] Lessons {get;init;}=[];
    public PcGrowth[] Growth {get;init;}=[];
    public PcFieldSkin[] Skins {get;init;}=[];
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcQuest[]? Quests {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcCondition[]? Conditions {get;init;}
    public PcWorldState[] Worlds {get;init;}=[];
    public PcSagaStart? Opening {get;init;}
}

public sealed partial class PcModStoryBook
{
    internal PcSaga Saga {get;private set;}=new();
    internal Dictionary<string,(string Flag,PcModMap Map)> Variants {get;}=[];
    internal Dictionary<int,PcFieldSkin> Skins {get;}=[];

    private void IndexSaga(PcGameData data,PcModStory story)
    {
        Saga=story.Saga ?? new();
        CheckJournal(data);
        if(Saga.Lessons==null || Saga.Skills==null || Saga.Strategies==null || Saga.Growth==null || Saga.Skins==null || Saga.Worlds==null)
            throw new InvalidDataException("A saga list is missing.");
        if(Saga.Templates==null || Saga.Templates.Any(t=>!PcModFiles.ValidId(t.Key) || t.Value is not {Length:>0 and <=128} || t.Value.Any(s=>s==null || s.Pages==null)))throw new InvalidDataException("Invalid template.");
        if(Saga.Arenas==null)throw new InvalidDataException("Missing arenas.");
        foreach(var arena in Saga.Arenas)
            if(arena==null || arena.Map==null || !Maps.ContainsKey(arena.Map) && !data.Maps.Any(m=>"Campaign "+m.Id==arena.Map)
                || arena.Pixels is not {Length:172032} || !Arenas.TryAdd(arena.Map,arena.Pixels))
                throw new InvalidDataException("Choose one 256 x 168 background per map.");
        foreach (var film in Films.Values)
        foreach (var shot in film.Shots)
            if (shot.Stage is { UseArena: true } stage && (stage.Background != null || !Arenas.ContainsKey(shot.Map)))
                throw new InvalidDataException($"Film '{film.Id}' needs a battle background on '{shot.Map}'. Choose the battle background or a shot PNG.");
        foreach(var skin in Saga.Skins)
            if(skin==null || !ValidCurve(skin.Curve) || skin.Pixels is not {Length:49152} || !Skins.TryAdd(skin.Curve,skin))
                throw new InvalidDataException("Use one 128 x 96 field sheet per character.");
        var switches=new HashSet<(string,string)>();
        foreach(var pair in Saga.Worlds)
        {
            if(pair==null || !PcModFiles.ValidId(pair.Flag) || !Maps.TryGetValue(pair.Map,out var map) ||
                !Maps.TryGetValue(pair.Variant,out var variant) || map==variant || map.Width!=variant.Width ||
                map.Height!=variant.Height || !variant.Open(map.StartX,map.StartY) ||
                !switches.Add((pair.Map,pair.Flag)) || pair.Independent && Saga.Worlds.Any(w=>w.Map==pair.Variant) ||
                !pair.Independent && !Variants.TryAdd(pair.Map,(pair.Flag,variant with {Id=map.Id,StartX=map.StartX,StartY=map.StartY,
                    Fly=map.Fly,FlightOrigin=map.FlightOrigin,Interior=map.Interior})))
                throw new InvalidDataException("Use same-size alternatives with a clear start and unique flags. A full variant cannot be a base map.");
        }
        var curves=new HashSet<int>();
        foreach(var g in Saga.Growth)
        {
            if(g==null || !ValidCurve(g.Curve) || !curves.Add(g.Curve) || g.Rows is not {Length:>0 and <=99})
                throw new InvalidDataException("Choose a unique character and up to 99 growth rows.");
            var hero=Heroes.FirstOrDefault(h=>h.Curve==g.Curve);
            int cap=hero?.Levels.Length ?? data.Combat.LevelCaps[g.Curve];
            if(g.Rows.Length<cap)throw new InvalidDataException("Keep existing levels when extending growth.");
            for(int i=0;i<g.Rows.Length;i++)
            {
                var row=g.Rows[i];
                if(row==null || row.Level!=i+1 || row.Hp is <1 or >65535 || row.Ki is <0 or >65535 ||
                    row.Bp is <0 or >999999999 || row.Rage is <0 or >255 || row.Experience is <0 or >0xFFFFFF ||
                    i>0 && row.Experience<=g.Rows[i-1].Experience)
                    throw new InvalidDataException($"Check level {i+1} and increasing EXP in growth curve {g.Curve}.");
            }
        }
        if(Saga.Opening is {} start)
        {
            if(!Maps.ContainsKey(start.Map) || start.Event!=null &&
                !story.Field.Any(e=>e.Id==start.Event && e.Location==start.Map && e.Steps.Length>0))
                throw new InvalidDataException("Choose an opening event on the starting map.");
            CheckTeam(data,start.Team);
        }
    }

    internal void InstallGrowth(PcGameData data)
    {
        if(Saga.Growth.Length==0)return;
        data.Combat=data.Combat.WithHeroSlots();
        foreach(var g in Saga.Growth)
        {
            int index=data.Curves.FindIndex(c=>c.Id==g.Curve);
            var prior=data.Curves[index];
            // Retain special campaign rows outside the ordinary level range.
            data.Curves[index]=prior with {Levels=[..g.Rows,..prior.Levels.Where(r=>r.Level<1 || r.Level>g.Rows.Length)]};
            data.Combat.LevelCaps[g.Curve]=(byte)g.Rows.Length;
        }
    }

    private void CheckBeat(PcGameData data,PcModStoryStep step,PcModStoryStep[] steps)
    {
        if(step.Beat is not {} beat)return;
        if(beat.Team!=null)
        {
            CheckTeam(data,beat.Team);
            if(steps.Any(s=>!s.Permanent && (s.Join!=null || s.Leave!=null || s.Transform!=null)))
                throw new InvalidDataException("Keep team switches separate from temporary party changes.");
        }
        if(beat.Credits is not {Length:<=64} || beat.Credits.Any(string.IsNullOrWhiteSpace) ||
            beat.Ending && (step.Encounter!=null || step.Opponent!=null || step.Yes!=null || step.Next!=null) ||
            !beat.Ending && (beat.Credits.Length!=0 || beat.Postgame!=null) ||
            beat.Postgame!=null && !Maps.ContainsKey(beat.Postgame))
            throw new InvalidDataException("Use a dialogue ending with up to 64 credits pages and an optional post-game map.");
    }

    private void CheckTeam(PcGameData data,PcModAlly[] team)
    {
        if(team is not {Length:>=1 and <=9} || team.Any(p=>p==null || !ValidCurve(p.Curve) ||
           !data.Actors.Any(a=>a.Id==p.Actor) || p.Level<1 || p.Level>(Saga.Growth.FirstOrDefault(g=>g.Curve==p.Curve)?.Rows.Length ??
           Heroes.FirstOrDefault(h=>h.Curve==p.Curve)?.Levels.Length ?? data.Combat.LevelCaps[p.Curve])) ||
           team.DistinctBy(p=>p.Curve).Count()!=team.Length)
            throw new InvalidDataException("Choose 1 to 9 different team members at playable levels.");
    }
}

public sealed partial class PcSession
{
    private void SwitchTeam(PcModAlly[] team)
    {
        var pool=State.Party.Concat(State.ModReserve ?? []).Where(p=>p.Curve!=null)
            .DistinctBy(p=>p.Curve).ToDictionary(p=>p.Curve!.Value);
        List<PcFighter> party=[];
        foreach(var member in team)
            party.Add(pool.Remove(member.Curve,out var saved) ? saved : CreateModAlly(member));
        State.Party=party;
        State.ModReserve=pool.Values.ToList();
    }

    private PcModMap SagaMap(string id)
    {
        var book=Content.ModStory!;
        return book.Variants.TryGetValue(id,out var alt) && HasModFlag(alt.Flag) ? alt.Map : book.Maps[id];
    }

    private void EnsureSagaLanding()
    {
        if(State.ModLocation is not {} here || Content.ModStory is not {} book)return;
        string original=here.BaseMap??here.Id;
        var active=book.Saga.Worlds.LastOrDefault(w=>w.Independent && w.Map==original && HasModFlag(w.Flag));
        string selected=active?.Variant??original;
        if(selected!=here.Id && State.ModHouse==null)
        {
            State.ModLocation=new(selected,here.Origin){BaseMap=active==null?null:original};
            State.ModStepContact=null;
            State.ModTunnelContact=null;
            if(!ModMap.Fly)State.Flying=false;
            if(!State.Flying && (!ModMap.Open(State.X,State.Y) || InsideHouseFootprint(State.X,State.Y)))
                (State.X,State.Y)=(ModMap.StartX,ModMap.StartY);
        }
        if(book.Variants.ContainsKey(State.ModLocation.Id) &&
            !State.Flying && !ModMap.Open(State.X,State.Y))
            (State.X,State.Y)=(ModMap.StartX,ModMap.StartY);
    }

    internal PcFieldSkin? SagaSprite => State.Party.FirstOrDefault()?.Curve is int id
        ? Content.ModStory?.Skins.GetValueOrDefault(id) : null;

    internal void DrawLeader(PcFieldSkin skin,byte[] pixels,int width,int height,int left,int top,byte[]? priority=null)
    {
        int row=State.Flying || FieldFlightActive ? 2 : State.LastMovedTick==State.Ticks && (State.Ticks&8)!=0 ? 1 : 0;
        int lift=ProjectLift;
        if(State.ModLocation==null && lift>0)
            DrawFlightShadow(pixels,width,height,State.X-left,State.Y-top,priority);
        DrawFlightWake(pixels,width,height,State.X-left,State.Y-top-lift-14,priority);
        int start=(row*32*128+(State.Facing&3)*32)*4;
        for(int y=0;y<32;y++)
        for(int x=0;x<32;x++)
        {
            int dx=State.X-left-16+x,dy=State.Y-top-lift-30+y;
            int source=start+4*(y*128+x);
            if((uint)dx>=width || (uint)dy>=height || skin.Pixels[source+3]==0)continue;
            int to=dy*width+dx;
            skin.Pixels.AsSpan(source,4).CopyTo(pixels.AsSpan(to*4,4));
            if(priority!=null)priority[to]=12;
        }
    }
}
