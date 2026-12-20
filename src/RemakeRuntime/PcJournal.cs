using System.Text.Json.Serialization;
using DbzLotss.RemakeCore.Battle;
namespace DbzLotss.RemakeRuntime;

public sealed record PcQuest(string Id,string Title,string[] Objectives,bool Show);
public sealed record PcCondition(string Id,int Rounds,int Hp,int Ki,int Weaken,bool Paralyze,int? Cure,string? OnHit);
public sealed record PcAilment(string Id,int Curve,int Left);

public sealed partial class PcModStoryBook
{
    private void CheckJournal(PcGameData data)
    {
        var ids=new HashSet<string>();
        foreach(var q in Saga.Quests??[])
            if(q==null || !PcModFiles.ValidId(q.Id) || q.Id.Length>24 || !ids.Add(q.Id) ||
                string.IsNullOrWhiteSpace(q.Title) || q.Title.Length>55 || q.Objectives is not {Length:>=1 and <=64} ||
                q.Objectives.Any(o=>string.IsNullOrWhiteSpace(o) || o.Length>78))
                throw new InvalidDataException("Choose unique quest IDs up to 24 characters, a title and 1-64 objectives up to 78 characters each.");
        ids.Clear();
        foreach(var c in Saga.Conditions??[])
            if(c==null || !PcModFiles.ValidId(c.Id) || !ids.Add(c.Id) || c.Rounds is <1 or >999 ||
                c.Hp is <0 or >100 || c.Ki is <0 or >100 || c.Weaken is <0 or >99 ||
                c.Cure!=null && !data.Items.Any(i=>i.Id==c.Cure))
                throw new InvalidDataException("Check status ID, duration, percentages and cure.");
    }
}

public sealed partial class PcSave
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public List<PcAilment>? Ailments {get;set;}
}

public sealed partial class PcSession
{
    private void ProgressQuest(PcInstruction r,Dictionary<string,long> vars)
    {
        var q=Content.ModStory!.Saga.Quests!.Single(q=>q.Id==r.Name);
        string key="quest:"+q.Id;
        long last=vars.GetValueOrDefault(key),end=q.Objectives.Length+1;
        long n=r.Kind=="Start quest"?Math.Max(last,1):r.Kind=="Finish quest"?end:Math.Min(end,last+1);
        vars[key]=n;
        for(int i=1;i<=n;i++)State.StoryFlags.Add("mod-flag:"+q.Id+"-"+(i==end?"done":i.ToString()));
    }

    public IEnumerable<string> Journal()
    {
        // A long campaign can fill the first screen with completed quests.
        // Keep current objectives and time-sensitive conditions at the top.
        var completed = new List<string>();
        foreach(var q in Content.ModStory?.Saga.Quests??[])
        {
            long n=State.Variables?.GetValueOrDefault("quest:"+q.Id)??0;
            if(n<=0 || !q.Show)continue;
            if(n>q.Objectives.Length) { completed.Add(q.Title); continue; }
            yield return q.Title;
            yield return $"    {n}/{q.Objectives.Length}    {q.Objectives[n-1]}";
        }
        foreach(var a in State.Ailments??[])
            if(State.Party.FirstOrDefault(p=>p.Curve==a.Curve) is {} p)
                yield return $"{FighterLabel(p)}    {a.Id}    {a.Left} rounds";
        foreach (var title in completed)
        {
            yield return title;
            yield return "    Complete";
        }
    }

    private PcCondition? Condition(string id)=>Content.ModStory?.Saga.Conditions?.FirstOrDefault(c=>c.Id==id);

    private void Inflict(int index,string move)
    {
        if(State.Party[index].Curve is not int curve)return;
        foreach(var c in Content.ModStory?.Saga.Conditions??[])
            if(c.OnHit==move)
            {
                (State.Ailments??=[]).RemoveAll(a=>a.Curve==curve && a.Id==c.Id);
                State.Ailments.Add(new(c.Id,curve,c.Rounds));
            }
    }

    private long Weakened(long power,int index)
    {
        if(State.Ailments==null)return power;
        foreach(var a in State.Ailments)
            if(a.Curve==State.Party[index].Curve && Condition(a.Id) is {} c)
                power=Math.Max(1,(int)((long)power*(100-c.Weaken)/100));
        return power;
    }

    private void TickAilments(BattleRecord[] players,List<PcAilment>? starting)
    {
        if(State.Ailments is not {} rows || starting==null)return;
        for(int i=rows.Count-1;i>=0;i--)
        {
            var a=rows[i];
            int slot=State.Party.FindIndex(p=>p.Curve==a.Curve);
            if(slot<0 || players[slot].CurrentHp==0)continue;
            if(Condition(a.Id) is {} c)
            {
                var p=players[slot];
                p.CurrentHp=Math.Max(1,p.CurrentHp-(p.MaxHp*c.Hp+99)/100);
                p.CurrentKi=Math.Max(0,p.CurrentKi-(p.MaxKi*c.Ki+99)/100);
                if(c.Paralyze)p.Control|=0x70;
            }
            }
    }

    private void EndAilments(List<PcAilment>? starting)
    {
        if(starting==null || State.Ailments is not {} rows)return;
        foreach(var a in starting)
        {
            int i=rows.FindIndex(row=>ReferenceEquals(row,a));
            if(i<0 || !State.Party.Any(p=>p.Curve==a.Curve && p.Hp>0))continue;
            if(a.Left<=1)rows.RemoveAt(i);else rows[i]=a with {Left=a.Left-1};
        }
    }
}
