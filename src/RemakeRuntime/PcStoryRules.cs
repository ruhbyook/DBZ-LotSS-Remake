using System.Text.Json.Serialization;
namespace DbzLotss.RemakeRuntime;

public sealed record PcInstruction(string Kind,string Name,int Value);
public sealed record PcResponse(string Text,string To);
public sealed record PcSequence(PcInstruction[] Rules,string? Failure,PcResponse[] Answers);
public sealed record PcWaypoint(int X,int Y);
public sealed record PcPatrol(string Mode,int Speed,int Delay,PcWaypoint[] Points);
public sealed record PcArena(string Map,byte[] Pixels);

public sealed partial class PcSave
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<string,long>? Variables {get;set;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<string,PcWaypoint>? Pursuers {get;set;}
}

public sealed partial class PcModStoryBook
{
    internal Dictionary<string,byte[]> Arenas {get;}=[];
    private void CheckSequence(PcModStoryStep step,HashSet<string> later)
    {
        if(step.Sequence is not {} seq)return;
        if(seq.Rules is not {Length:<=48} || seq.Answers is not {Length:0 or >=2 and <=8} ||
            seq.Failure!=null && !later.Contains(seq.Failure) ||
            seq.Answers.Any(a=>a==null || string.IsNullOrWhiteSpace(a.Text) || a.Text.Length>16 ||
                a.Text.Any(char.IsControl) || !later.Contains(a.To)) ||
            seq.Answers.Length>0 && (step.Next!=null || step.Yes!=null || step.Opponent!=null || step.Encounter!=null ||
                step.Beat?.Ending==true || PcModFiles.FitPage(step.Pages[^1]).Contains('\n') && PcModFiles.FitPage(step.Pages[^1]).Count(c=>c=='\n')>1))
            throw new InvalidDataException("Use 2 to 8 short answers, later destinations and up to two question lines. Clear Next, Yes/No and battle first.");
        foreach(var rule in seq.Rules)
        {
            if(rule==null || rule.Value is <0 or >16777215 || rule.Kind is not ("Flag set" or "Flag clear" or "At least" or "Below" or "Equals" or
                "Timer expired" or "Timer running" or "Set" or "Add" or "Subtract" or "Start timer" or "Train" or "Member" or "Level at least" or "Rest" or "Recover" or "Start quest" or "Advance quest" or "Finish quest" or "Quest stage" or
                    "Apply status" or "Remove status" or "Has status") ||
                (rule.Kind is "Member" or "Level at least" or "Train" or "Rest" or "Recover" ?
                    !(rule.Name=="Party" && rule.Kind is "Train" or "Rest" or "Recover") && (!int.TryParse(rule.Name,out var curve) || !ValidCurve(curve))
                    : !PcModFiles.ValidId(rule.Name)))
                throw new InvalidDataException("Check the rule name, member and value.");
            if(rule.Kind.Contains("quest",StringComparison.OrdinalIgnoreCase) && !(Saga.Quests??[]).Any(q=>q.Id==rule.Name) ||
                rule.Kind.EndsWith("status") && (!(Saga.Conditions??[]).Any(c=>c.Id==rule.Name) || !ValidCurve(rule.Value)))
                throw new InvalidDataException("Choose a defined quest, or a status and valid member.");
        }
    }
}

public sealed partial class PcSession
{
    public PcResponse[] Responses=>CurrentModStep?.Sequence?.Answers??[];
    private bool Passes(PcInstruction r)
    {
        long value=State.Variables?.GetValueOrDefault(r.Name)??0;
        bool Timer(bool expired)=>State.Variables?.TryGetValue("timer:"+r.Name,out long end)==true && expired==(State.Ticks>=end);
        return r.Kind switch {
            "Quest stage"=>(State.Variables?.GetValueOrDefault("quest:"+r.Name)??0)>=r.Value,
            "Has status"=>State.Ailments?.Any(a=>a.Id==r.Name && a.Curve==r.Value)==true,
            "Flag set"=>HasModFlag(r.Name),"Flag clear"=>!HasModFlag(r.Name),
            "At least"=>value>=r.Value,"Below"=>value<r.Value,"Equals"=>value==r.Value,
            "Timer expired"=>Timer(true),"Timer running"=>Timer(false),
            "Member" or "Level at least"=>State.Party.Any(p=>p.Curve?.ToString()==r.Name && (r.Kind=="Member" || p.Level>=r.Value)),
            _=>true};
    }
    private void ApplySequence(PcSequence? seq)
    {
        if(seq==null)return;
        var vars=State.Variables??=[];
        foreach(var r in seq.Rules)
        {
            switch(r.Kind)
            {
                case "Start quest":case "Advance quest":case "Finish quest":ProgressQuest(r,vars);break;
                case "Apply status":case "Remove status":
                    State.Ailments?.RemoveAll(a=>a.Id==r.Name && a.Curve==r.Value);
                    if(r.Kind=="Apply status")(State.Ailments??=[]).Add(new(r.Name,r.Value,Condition(r.Name)!.Rounds));
                    break;
                case "Set":vars[r.Name]=r.Value;break;
                case "Add":vars[r.Name]=Math.Min(int.MaxValue,vars.GetValueOrDefault(r.Name)+r.Value);break;
                case "Subtract":vars[r.Name]=Math.Max(0,vars.GetValueOrDefault(r.Name)-r.Value);break;
                case "Start timer":vars["timer:"+r.Name]=State.Ticks+60L*r.Value;break;
                case "Train":AwardExperience(r.Value,r.Name=="Party"?null:int.Parse(r.Name));break;
                case "Rest":
                case "Recover":
                    foreach (var p in State.Party.Where(x => r.Name=="Party" || x.Curve?.ToString()==r.Name))
                    {
                        if (p.Hp == 0)
                        {
                            if (r.Kind != "Recover") continue;
                            p.Unavailable=false;
                            p.BodyFlags=null;
                            p.Status=p.StatusGate=0;
                        }
                        p.Hp=p.MaxHp;
                        p.Ki=p.MaxKi;
                    }
                    break;
            }
        }
    }

    private PcNpcPlacement MovingNpc(PcModFieldEvent e,PcNpcPlacement origin)
    {
        if(e.Route is not {} path)return origin;
        if(path.Mode!="Loop")
            return State.Pursuers?.GetValueOrDefault(e.Id) is {} p ? origin with {X=p.X,Y=p.Y} : origin;
        long tick=Math.Max(0,State.Ticks-path.Delay);
        int index=(int)(tick/path.Speed%(path.Points.Length+1));
        var home=new PcWaypoint(0,0);
        var a=index==0?home:path.Points[index-1];
        var b=index==path.Points.Length?home:path.Points[index];
        int t=(int)(tick%path.Speed);
        return origin with {X=origin.X+a.X+(b.X-a.X)*t/path.Speed,Y=origin.Y+a.Y+(b.Y-a.Y)*t/path.Speed};
    }

    private void MovePursuers()
    {
        if(Content.ModStory is not {} book || State.ModLocation==null || State.Flying)return;
        foreach(var npc in StoryModNpcs)
        {
            if(!book.ByNpc.TryGetValue(npc.Id,out var e) || e.Route is not {Mode:"Chase" or "Flee"} path ||
                State.Ticks<path.Delay || (State.Ticks-path.Delay)%path.Speed!=0)continue;
            int dx=State.X-npc.X,dy=State.Y-npc.Y,sign=path.Mode=="Flee"?-1:1;
            if(path.Mode=="Chase" && Math.Abs(dx)+Math.Abs(dy)<=14 && e.Trigger=="talk")continue;
            int x=npc.X+Math.Sign(dx)*sign,y=npc.Y+Math.Sign(dy)*sign;
            if(ModMap.Open(x,y) && !InsideHouseFootprint(x,y))(State.Pursuers??=[])[e.Id]=new(x,y);
        }
    }
    internal byte[]? ProjectBackdrop => State.Battle != null ? ProjectArena : null;
    // The battle is already closed when the level-up pages play.
    private byte[]? ProjectArena => Content.ModStory?.Arenas.GetValueOrDefault(
        State.ModLocation?.Id ?? "Campaign " + State.Map);
}
