using System.Drawing;
using System.Windows.Forms;
using DbzLotss.RemakeRuntime;
using static DbzLotss.RemakePc.StudioUi;

namespace DbzLotss.RemakePc;

internal sealed partial class PcMapEditor
{
    internal sealed record Finding(string Target,string Reason,int Step=-1)
    {
        public override string ToString()=>Target.TrimStart('@','#')+(Step<0?"":$"    step {Step+1}")+"    /    "+Reason;
    }

    internal PcModStory WorkingStory => story;
    private void Diagnostics() => Review(story,()=>SaveChanges(validateOnly:true),ShowChapter,ShowFinding);

    internal void ShowFinding(Finding issue)
    {
        Navigate(issue.Target);
        if(issue.Step>=0 && issue.Step<steps.Items.Count)steps.SelectedIndex=issue.Step;
        Status.Text=issue.Reason;
    }

    internal static void Review(PcModStory? project,Action validate,Func<Form,DialogResult> show,Action<Finding> locate)
    {
        var issues=new List<Finding>();
        int errors=0;
        try { validate(); }
        catch(Exception ex) when(ex is InvalidDataException or IOException or ArgumentException or InvalidOperationException)
        {
            errors=1;
            issues.Add(new("","Error    /    "+ex.Message));
        }
        if(errors==0 && project!=null)issues.AddRange(Inspect(project));
        using var form=new StudioForm {Text="Project diagnostics",Font=Body,BackColor=Ink,ForeColor=TextColor,
            ClientSize=new(860,430),MinimumSize=new(660,320),StartPosition=FormStartPosition.CenterParent};
        var list=new ListBox {Dock=DockStyle.Fill,BackColor=StudioUi.Panel,ForeColor=TextColor,BorderStyle=BorderStyle.None,
            HorizontalScrollbar=true,IntegralHeight=false};
        list.Items.AddRange(issues.ToArray());
        if(issues.Count==0)list.Items.Add("No issues found. Playtest branches and return trips before sharing.");
        list.SelectedIndex=0;
        var jump=Tool("Show in editor",()=>form.DialogResult=DialogResult.OK,Blue);
        void UpdateJump()=>jump.Enabled=list.SelectedItem is Finding {Target.Length:>0};
        list.SelectedIndexChanged+=(_,_)=>UpdateJump();
        UpdateJump();
        list.DoubleClick+=(_,_)=>{if(jump.Enabled)form.DialogResult=DialogResult.OK;};
        var bar=Bar(jump,Tool("Close",()=>form.DialogResult=DialogResult.Cancel),
            Note("Assumes campaign areas are accessible. Check conditional paths in Test here."));
        bar.Dock=DockStyle.Bottom;
        string coverage=errors>0 ? "Fix the error and check again to review routes." :
            project==null ? "Project files" : $"{project.Maps.Length} maps    /    {project.Field.Length} events";
        form.Controls.AddRange([list,Heading($"Check    /    {errors} errors    /    {issues.Count-errors} warnings    /    {coverage}"),bar]);
        form.CancelButton=bar.Controls.OfType<Button>().Last();
        if(show(form)==DialogResult.OK && list.SelectedItem is Finding issue && issue.Target.Length>0)locate(issue);
    }

    // Treat connected areas as separate places. A tunnel can arrive behind a wall,
    // so using just one node per map would miss isolated entrances and exits.
    private static List<Finding> Inspect(PcModStory project)
    {
        var issues=new List<Finding>();
        var graph=new Dictionary<int,HashSet<int>> { [0]=[] };
        var reverse=new Dictionary<int,HashSet<int>> { [0]=[] };
        var locations=new Dictionary<int,(string Map,int X,int Y)>();
        var maps=project.Maps.ToDictionary(m=>m.Id);
        var cells=new Dictionary<string,int[]>();
        int count=0;
        foreach(var map in project.Maps)
        {
            int w=map.Width;
            var grid=cells[map.Id]=new int[map.Tiles.Length];
            for(int i=0;i<grid.Length;i++)
                if(!map.Open(i%w*16+8,i/w*16+8))grid[i]=-1;
            var queue=new Queue<int>();
            int flight=0;
            for(int i=0;i<grid.Length;i++)
            {
                if(grid[i]!=0)continue;
                int id=map.Fly && flight>0 ? flight : ++count;
                flight=id;
                void Visit(int k)
                {
                    if((uint)k>=grid.Length || grid[k]!=0)return;
                    grid[k]=id;queue.Enqueue(k);
                }
                Visit(i);
                while(queue.TryDequeue(out int k))
                {
                    Visit(k-w);Visit(k+w);
                    if(k%w!=0)Visit(k-1);
                    if(k%w!=w-1)Visit(k+1);
                }
            }
        }
        int Place(string? name,int? x=null,int? y=null)
        {
            if(name==null || !maps.TryGetValue(name,out var map))return 0;
            int px=x??map.StartX,py=y??map.StartY;
            if((uint)px>=map.Width*16 || (uint)py>=map.Height*16)return -1;
            int id=cells[name][py/16*map.Width+px/16];
            if(id>0) locations.TryAdd(id,(name,px,py));
            return id;
        }
        void Link(int from,int to)
        {
            if(from<0 || to<0)return;
            if(!graph.TryGetValue(from,out var exits))graph[from]=exits=[];
            if(!reverse.TryGetValue(to,out var entries))reverse[to]=entries=[];
            exits.Add(to);entries.Add(from);
        }
        foreach(var t in project.Tunnels??[])
            if(!t.Removed)Link(Place(t.From.Map,t.From.X,t.From.Y),Place(t.To.Map,t.To.X,t.To.Y));
        foreach(var h in project.Houses??[])
        {
            if(h.Removed || h.Interior==null)continue;
            int a=Place(h.Location,h.X,h.Y+16),b=Place(h.Interior);
            Link(a,b);Link(b,a);
        }
        foreach(var state in project.Saga?.Worlds??[])
            if(state.Independent)Link(Place(state.Map),Place(state.Variant));
        foreach(var m in maps.Values)if(m.FlightOrigin!=null)Link(Place(m.Id),0);
        if(project.Saga?.Opening is {} opening)
        {
            Link(0,Place(opening.Map));
            Link(Place(opening.Map),0);
        }
        var flagUses=new List<(string Target,int Step,string Flag)>();
        var flagSets=new List<(int Where,string Flag,string? Gate,string? StepGate)>();
        void Sequence(string key,PcModStoryStep[] sequence,int origin,string? gate)
        {
            if(gate!=null)flagUses.Add((key,-1,gate));
            var sources=new HashSet<int>[sequence.Length];
            if(sequence.Length==0)return;
            sources[0]=[origin];
            for(int i=0;i<sequence.Length;i++)
            {
                var s=sequence[i];
                if(sources[i]==null){issues.Add(new(key,"No branch reaches this step.",i));continue;}
                void Branch(string? label,int from)
                {
                    int j=label==null ? i+1 : Array.FindIndex(sequence,a=>a.Label==label);
                    if(j>i && j<sequence.Length)(sources[j]??=[]).Add(from);
                }
                foreach(var r in s.Sequence?.Rules??[])if(r.Kind=="Flag set")flagUses.Add((key,i,r.Name));
                if(s.Boss is {} boss)
                {
                    int? total=boss.Opening?.Members.Length??(s.Opponent!=null?1:null);
                    foreach(var phase in boss.Phases)
                    {
                        if(phase.When is {Kind:"Foe down" or "Fatal hit" or "Member hits foe"} gateInfo &&
                            (gateInfo.Value>total || total==1 && gateInfo.Kind=="Foe down"))
                            issues.Add(new(key,$"Round {phase.Round} cannot trigger with {total} enemies.",i));
                        if(phase.When is {Kind:"Member down"} && s.Beat?.Team?.Length==1)
                            issues.Add(new(key,"The only member falling can end combat before this phase.",i));
                        if(phase.Reinforcement!=null)total++;
                    }
                }
                if(s.IfFlag!=null)flagUses.Add((key,i,s.IfFlag));
                foreach(int from in sources[i])
                {
                    if(s.Otherwise!=null)Branch(s.Otherwise,from);
                    if(s.Sequence?.Failure is {} fallback)Branch(fallback,from);
                    if(s.Reward?.Failure is {} failure)Branch(failure,from);
                    if(s.Transform?.Failure is {} missed)Branch(missed,from);
                    int at=from;
                    if(s.Travel!=null)
                    {
                        at=Place(s.Travel,s.Arrival?.X,s.Arrival?.Y);
                        Link(from,at);
                    }
                    foreach(var phase in s.Boss?.Phases??[])
                        if(phase.Effects?.Flag is {} result)flagSets.Add((at,result,gate,s.IfFlag));
                    foreach(var rule in s.Sequence?.Rules??[])
                        if(rule.Kind is "Start quest" or "Advance quest" or "Finish quest" &&
                            project.Saga?.Quests?.FirstOrDefault(q=>q.Id==rule.Name) is {} quest)
                        {
                            int max=rule.Kind=="Start quest"?1:quest.Objectives.Length;
                            for(int n=1;n<=max;n++)flagSets.Add((at,quest.Id+"-"+n,gate,s.IfFlag));
                            if(rule.Kind!="Start quest")flagSets.Add((at,quest.Id+"-done",gate,s.IfFlag));
                        }
                    if(s.SetFlag!=null)flagSets.Add((at,s.SetFlag,gate,s.IfFlag));
                    if(s.Beat is {Ending:true} ending)
                    {
                        flagSets.Add((at,"campaign-complete",gate,s.IfFlag));
                        if(ending.Postgame!=null)Link(at,Place(ending.Postgame));
                        Link(at,0);
                        continue;
                    }
                    if(s.Boss?.Loss is {} loss)Branch(loss,at);
                    if(s.Sequence?.Answers is {Length:>0} options){foreach(var option in options)Branch(option.To,at);}
                    else if(s.Yes!=null){Branch(s.Yes,at);Branch(s.No,at);}
                    else Branch(s.Next,at);
                }
            }
        }
        foreach(var e in project.Field)
            Sequence("@"+e.Id,e.Steps,Place(e.Location,e.X,e.Y),e.IfFlag);
        Sequence("@"+PcModStoryBook.Ending,project.AfterNamek,0,null);
        foreach(var h in project.Campaign)Sequence("@"+h.Id,h.Steps,0,h.IfFlag);
        foreach(var n in project.Residents??[])if(n.Custom && !n.Removed)Sequence("#"+n.Key,n.Steps,0,n.IfFlag);

        HashSet<int> Reach(Dictionary<int,HashSet<int>> edges)
        {
            var seen=new HashSet<int>{0};var queue=new Queue<int>();queue.Enqueue(0);
            while(queue.TryDequeue(out int k))
                if(edges.TryGetValue(k,out var next))
                    foreach(int dest in next)if(seen.Add(dest))queue.Enqueue(dest);
            return seen;
        }
        var reachable=Reach(graph);
        var escape=Reach(reverse);
        // A locked event cannot unlock itself. Follow producers until no new
        // flags can be earned, including chains across different chapters.
        var flags=new HashSet<string>();
        foreach(var card in project.Cards??[])if(card.UseFlag!=null)flags.Add(card.UseFlag);
        var candidates=flagSets.Where(f=>reachable.Contains(f.Where)).ToList();
        bool changed;
        do
        {
            changed=false;
            foreach(var f in candidates)
                if ((f.Gate==null || flags.Contains(f.Gate)) && (f.StepGate==null || flags.Contains(f.StepGate)))
                    changed|=flags.Add(f.Flag);
        }while(changed);
        foreach(var w in project.Saga?.Worlds??[])flagUses.Add((w.Map,-1,w.Flag));
        foreach(var use in flagUses)
            if(!flags.Contains(use.Flag))issues.Add(new(use.Target,"No reachable step sets flag "+use.Flag+".",use.Step));
        foreach(var m in maps.Values)
            if(!reachable.Contains(Place(m.Id)) && project.Saga?.Worlds.Any(w=>w.Variant==m.Id)!=true)issues.Add(new(m.Id,"No route to the map start from the campaign."));
        foreach(var (id,point) in locations)
            if(reachable.Contains(id) && !escape.Contains(id))
                issues.Add(new(point.Map,$"No return route from the area near {point.X}, {point.Y}. Check one-way exits."));
        var unavailable=new HashSet<string>();
        foreach(var e in project.Field)
        {
            string key="@"+e.Id;
            if(!reachable.Contains(Place(e.Location,e.X,e.Y)))
            {
                unavailable.Add(e.Id);
                issues.Add(new(key,"No path to this event. Check entrances and walls."));
            }
            if(e.Requires!=null && unavailable.Contains(e.Requires))
            {
                issues.Add(new(key,"Prerequisite cannot finish: "+e.Requires));unavailable.Add(e.Id);
            }
            if(e.IfFlag!=null && e.IfFlag==e.UnlessFlag)
                issues.Add(new(key,"The same flag is required and forbidden."));
            if(e.Shop!=null || e.Training!=null || e.IfFlag!=null && (!flags.Contains(e.IfFlag) || e.IfFlag==e.UnlessFlag))
                unavailable.Add(e.Id);
        }
        return issues;
    }
}
