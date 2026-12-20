using System.Windows.Forms;
using System.Drawing;
using System.Drawing.Drawing2D;
using DbzLotss.RemakeRuntime;
using static DbzLotss.RemakePc.StudioUi;

namespace DbzLotss.RemakePc;

internal sealed partial class PcMapEditor
{
    private sealed record Chain(string Key,string Group,PcModStoryStep[] Steps);
    private IEnumerable<Chain> Chains()
    {
        if(story.AfterNamek.Length>0)yield return new("@"+PcModStoryBook.Ending,"After Namek",story.AfterNamek);
        foreach(var e in story.Field.Where(e=>e.Steps.Length>0))yield return new("@"+e.Id,e.Chapter??e.Location??"Campaign "+e.Map,e.Steps);
        foreach(var e in story.Campaign.Where(e=>e.Steps.Length>0))yield return new("@"+e.Id,"Script",e.Steps);
        foreach(var e in story.Residents??[])if(e.Custom)yield return new("#"+e.Key,"NPC",e.Steps);
    }

    private Form Workspace(string name)=>new StudioForm{Text=name,Font=Body,BackColor=Ink,ForeColor=TextColor,StartPosition=FormStartPosition.CenterParent,
        ClientSize=new(948,572),MinimumSize=new(740,420),ShowInTaskbar=false};

    private void Flowchart(string? focus=null)
    {
        using var form=Workspace("Story flow");
        var search=Box(212);
        var list=Choices();list.Dock=DockStyle.Left;list.Width=235;StyleList(list);
        var view=new StudioCanvas{Dock=DockStyle.Fill,AutoScroll=true};
        var nodes=new List<(Rectangle Box,string Title,string Detail,string Key,int Step)>();
        var edges=new List<(int A,int B,string Caption)>();
        var chains=Chains().ToArray();
        var shown=new List<Chain>();
        void Build()
        {
            nodes.Clear();edges.Clear();view.AutoScrollPosition=Point.Empty;
            void Add(string title,string detail,string key,int step)
            {
                nodes.Add((new(S(20),S(18+nodes.Count*89),S(315),S(58)),title,detail,key,step));
            }
            if(list.SelectedIndex>0)
            {
                var c=shown[list.SelectedIndex-1];
                var seq=c.Steps;
                for(int i=0;i<seq.Length;i++)
                {
                    var s=seq[i];
                    var kind=BattleName(s)??s.Boss?.Goal?.Kind??s.Film??s.Travel??s.Action?.Action??s.Beat?.Title??s.IfFlag??s.Label??"Dialogue";
                    Add($"{i+1:00}   {kind}",s.Pages.FirstOrDefault()?.Replace('\n',' ')??"",c.Key,i);
                    void Edge(string? target,string text)
                    {
                        int dest=target=="end"?seq.Length:target==null?i+1:Array.FindIndex(seq,x=>x.Label==target);
                        if(dest>i)edges.Add((i,dest,text));
                    }
                    if(s.Sequence?.Answers is {Length:>0} options)
                        foreach(var a in options)Edge(a.To,a.Text);
                    else if(s.Yes!=null){Edge(s.Yes,"Yes");Edge(s.No,"No");}
                    else Edge(s.Beat?.Ending==true?"end":s.Next,"Next");
                    if(s.Otherwise!=null)Edge(s.Otherwise,"Else");
                    if(s.Boss?.Loss!=null)Edge(s.Boss.Loss,"Defeat");
                    if(s.Reward?.Failure!=null)Edge(s.Reward.Failure,"No item");
                    if(s.Transform?.Failure!=null)Edge(s.Transform.Failure,"Form failed");
                    if(s.Sequence?.Failure!=null)Edge(s.Sequence.Failure,"Rule failed");
                }
                Add("End","Return to play",c.Key,-1);
            }
            else
            {
                var index=shown.Select((c,i)=>(c.Key,i)).ToDictionary(x=>x.Key,x=>x.i);
                var flags=new Dictionary<string,int>();
                foreach(var c in shown)
                {
                    Add(c.Key[1..],c.Group+"    /    "+c.Steps.Length+" steps",c.Key,-1);
                    foreach(var s in c.Steps)if(s.SetFlag!=null)flags.TryAdd(s.SetFlag,index[c.Key]);
                }
                foreach(var e in story.Field)
                    if(index.TryGetValue("@"+e.Id,out int i))
                    {
                        if(e.Requires!=null && index.TryGetValue("@"+e.Requires,out int j))edges.Add((j,i,"After"));
                        if(e.IfFlag!=null && flags.TryGetValue(e.IfFlag,out int k) && k!=i)edges.Add((k,i,e.IfFlag));
                    }
            }
            view.AutoScrollMinSize=new(S(619),S(89*nodes.Count+32));view.Invalidate();
        }
        void Filter()
        {
            shown=chains.Where(c=>(c.Group+" "+c.Key).Contains(search.Text,StringComparison.OrdinalIgnoreCase)).ToList();
            list.Items.Clear();list.Items.Add("All events    /    prerequisites");
            foreach(var c in shown)list.Items.Add(c.Key[1..]);
            list.SelectedIndex=0;
        }
        view.Paint+=(_,e)=>{
            var g=e.Graphics;g.TranslateTransform(view.AutoScrollPosition.X,view.AutoScrollPosition.Y);
            using var card=new SolidBrush(StudioUi.Panel);
            using var arrow=new Pen(Color.FromArgb(95,165,226),S(2f)){EndCap=LineCap.ArrowAnchor};
            using var border=new Pen(Blue,S(2f));
            int k=0;
            foreach(var (a,b,caption) in edges)
            {
                var source=nodes[a].Box;var dest=nodes[b].Box;
                if(b==a+1 && caption=="Next"){g.DrawLine(arrow,S(172),source.Bottom,S(172),dest.Top);continue;}
                int lane=S(478+20*(k++%6)),y=source.Top+S(27);
                g.DrawLines(arrow,new Point[]{new(source.Right,y),new(lane,y),new(lane,dest.Top+S(15)),new(dest.Right,dest.Top+S(15))});
            }
            foreach(var group in edges.Where(x=>x.Caption!="Next" || x.B!=x.A+1).GroupBy(x=>x.A))
            {
                var rect=nodes[group.Key].Box;
                TextRenderer.DrawText(g,string.Join("   ",group.Select(x=>x.Caption+" > "+(x.B+1))),Body,
                    new Rectangle(S(346),rect.Y-S(3),S(255),S(72)),TextColor,Ink,TextFormatFlags.PreserveGraphicsTranslateTransform|TextFormatFlags.WordBreak|TextFormatFlags.EndEllipsis);
            }
            foreach(var (box,title,detail,_,_) in nodes)
            {
                if(!g.IsVisible(box))continue;
                g.FillRectangle(card,box);g.DrawRectangle(border,box);
                void Label(string t,int offset,Color color)=>TextRenderer.DrawText(g,t,Body,new Rectangle(box.X+S(12),box.Y+S(offset),S(289),S(21)),color,
                    TextFormatFlags.PreserveGraphicsTranslateTransform|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine);
                Label(title,8,TextColor);Label(detail,31,Muted);
            }
        };
        view.MouseDoubleClick+=(_,e)=>{
            var p=view.AutoScrollPosition;
            int index=nodes.FindIndex(x=>x.Box.Contains(e.X-p.X,e.Y-p.Y));
            if(index<0)return;
            if(list.SelectedIndex==0){list.SelectedIndex=index+1;return;}
            var node=nodes[index];if(node.Step<0)return;
            form.Hide();Navigate(node.Key);steps.SelectedIndex=node.Step;EditStep(false);form.Close();
        };
        list.SelectedIndexChanged+=(_,_)=>Build();search.TextChanged+=(_,_)=>Filter();
        form.Controls.AddRange([view,list,Bar(Note("Find"),search,Tool("All events",()=>list.SelectedIndex=0),Note("Double-click an event to trace it, or a step to edit it."))]);
        Filter();
        if(focus!=null)list.SelectedIndex=shown.FindIndex(c=>c.Key=="@"+focus)+1;
        ShowChapter(form);
    }

    private void Templates()
    {
        using var form=Workspace("Event templates");
        var sources=Chains().ToArray();
        var list=Choices();StyleList(list);list.Dock=DockStyle.Left;list.Width=262;
        var lines=Choices();StyleList(lines);lines.Dock=DockStyle.Fill;
        var saved=new Dictionary<string,PcModStoryStep[]>(Saga.Templates);
        var name=Box(160);
        PcModStoryStep[] Selected()=>list.SelectedIndex<0?[]:list.SelectedIndex<saved.Count?saved.Values.ElementAt(list.SelectedIndex):sources[list.SelectedIndex-saved.Count].Steps;
        void Fill()
        {
            list.Items.Clear();foreach(var id in saved.Keys)list.Items.Add("Template    "+id);
            foreach(var c in sources)list.Items.Add("Event    "+c.Key[1..]);
            if(list.Items.Count>0)list.SelectedIndex=0;
        }
        void Save()
        {
            SaveSaga(Saga with {Templates=new(saved)});Fill();
        }
        list.SelectedIndexChanged+=(_,_)=>{
            lines.Items.Clear();
            foreach(var s in Selected())lines.Items.Add($"{lines.Items.Count+1:00}   {s.Label}    {s.Pages.FirstOrDefault()}");
        };
        void Apply()
        {
            if(Selected().Length==0 || CurrentEvent is not {Shop:null,Training:null} ev)
                throw new InvalidDataException("Select a regular project event on the map first.");
            var next=ev with {Steps=Selected().ToArray()};
            library.SaveStory(root,file,story with {Field=story.Field.Select(x=>x.Id==ev.Id?next:x).ToArray()},validateOnly:true);
            if(MessageBox.Show(form,"Replace the steps in "+ev.Id+"? You can undo this.","Apply template",MessageBoxButtons.OKCancel)!=DialogResult.OK)return;
            ReplaceEvent(next);form.Close();
        }
        form.Controls.AddRange([lines,list,Bar(Note("Name"),name,Tool("Save copy",()=>{
            if(Selected().Length==0 || !PcModFiles.ValidId(name.Text) || !saved.TryAdd(name.Text,Selected().ToArray()))
                throw new InvalidDataException("Select a sequence and enter a new ID.");
            Save();list.SelectedIndex=saved.Count-1;
        },Blue),Tool("Remove template",()=>{
            if(list.SelectedIndex>=0 && list.SelectedIndex<saved.Count){saved.Remove(saved.Keys.ElementAt(list.SelectedIndex));Save();}
        }),Tool("Apply to "+(CurrentEvent?.Id??"selected event"),Apply,Green)),Heading("Save any event as a template. Copies keep the same asset IDs, flags and destinations.")]);
        Fill();ShowChapter(form);
    }

    private static PcModStory ReplaceFilmLinks(PcModStory project,string oldId,string newId)
    {
        PcModStoryStep[] Update(PcModStoryStep[] steps) =>
            steps.Select(s=>s with {
                Film=s.Film==oldId?newId:s.Film,
                Boss=s.Boss is {} boss?boss with {Phases=boss.Phases.Select(p=>
                    p.Effects is {} fx && fx.Film==oldId?p with {Effects=fx with {Film=newId}}:p).ToArray()}:null
            }).ToArray();
        return project with {
            Field=project.Field.Select(e=>e with {Steps=Update(e.Steps)}).ToArray(),
            Campaign=project.Campaign.Select(e=>e with {Steps=Update(e.Steps)}).ToArray(),
            AfterNamek=Update(project.AfterNamek),
            Residents=project.Residents?.Select(n=>n with {Steps=Update(n.Steps)}).ToArray(),
            Saga=project.Saga is {} saga ? saga with {
                Templates=saga.Templates.ToDictionary(p=>p.Key,p=>Update(p.Value))
            } : null
        };
    }

    private void Dependencies()
    {
        using var form=Workspace("Project assets and dependencies");
        var refs=new Dictionary<string,List<(string Where,string? Key,int Step)>>();
        void Asset(string kind,string? id,string? where=null,string? key=null,int step=-1)
        {
            if(string.IsNullOrEmpty(id))return;
            string asset=kind+"    /    "+id;
            if(!refs.TryGetValue(asset,out var uses))refs.Add(asset,uses=[]);
            if(where!=null)uses.Add((where,key,step));
        }
        foreach(var c in cast)
        {
            Asset("Fighter",c.Id);
            Asset("Sprite sheet",c.Sheet,c.Id);
            Asset("Portrait",c.Portrait,c.Id);
            foreach(var move in MoveIds(c))Asset("Move",move,c.Id);
        }
        foreach(var h in story.Heroes)Asset("Fighter",h.Fighter,h.Name+"  /  hero");
        foreach(var s in story.Maps)Asset("Map",s.Id);
        foreach(var c in story.Cards??[])Asset("Card",c.Id.ToString(),c.Name);
        foreach(var t in story.Tunnels??[])
        {
            Asset("Map",t.From.Map,"Tunnel "+t.Id+" to "+t.To.Map,t.From.Map);
            Asset("Map",t.To.Map,"Tunnel "+t.Id+" from "+t.From.Map,t.To.Map);
        }
        foreach(var h in story.Houses??[])Asset("Map",h.Interior,"House "+h.X+", "+h.Y,h.Interior);
        foreach(var e in story.Field)
        {
            Asset("Map",e.Location,e.Id,"@"+e.Id);
            Asset("Sprite",e.Image,e.Id,"@"+e.Id);
            if(e.Image.StartsWith("fighter/"))Asset("Fighter",e.Image.Split('/')[1],e.Id,"@"+e.Id);
        }
        foreach(var encounter in story.Encounters??[])
            foreach(var zone in encounter.Zones)
                foreach(var enemy in zone.Groups.SelectMany(x=>x.Members))
                    Asset("Fighter",enemy.Fighter,encounter.Map+" / "+zone.Name,encounter.Map);
        foreach(var clip in story.Samples??[])Asset("Audio",clip.Id);
        foreach(var s in story.Audio??[]){Asset("Audio",s.Music,s.Target);Asset("Audio",s.Effect,s.Target);}
        foreach(var f in story.Films)
        {
            Asset("Film",f.Id);
            foreach(var shot in f.Shots)
            {
                Asset("Map",shot.Map,"Film "+f.Id,shot.Map);
                Asset("Audio",shot.Stage?.Effect,"Film "+f.Id);
                foreach(var id in shot.Actors.SelectMany(t=>t.Poses).Distinct())
                {
                    Asset("Sprite",id,"Film "+f.Id);
                    if(id.StartsWith("fighter/"))Asset("Fighter",id.Split('/')[1],"Film "+f.Id);
                }
            }
        }
        foreach(var pair in Saga.Worlds)
        {
            Asset("Map",pair.Variant,"World state for "+pair.Map,pair.Map);
            Asset("Flag",pair.Flag,"World state for "+pair.Map,pair.Map);
        }
        Asset("Map",Saga.Opening?.Map,"Opening",Saga.Opening?.Map);
        foreach(var a in Saga.Arenas)Asset("Map",a.Map,"Battle background",a.Map);
        foreach(var l in Saga.Lessons)Asset("Move",l.Move,"Learned at level "+l.Level);
        foreach(var a in Saga.Abilities)Asset("Fighter",a.Fighter,"Passive ability");
        foreach(var c in Chains().Concat(Saga.Templates.Select(t=>new Chain("~"+t.Key,"Template",t.Value))))
        for(int i=0;i<c.Steps.Length;i++)
        {
            var s=c.Steps[i];
            void Use(string type,string? id)=>Asset(type,id,(c.Key[0]=='~'?"Template    ":"")+c.Key[1..]+"    /    Step "+(i+1),c.Key[0]=='~'?null:c.Key,i);
            Use("Film",s.Film);Use("Fighter",s.Opponent);
            foreach(var enemy in s.Boss?.Opening?.Members??[])Use("Fighter",enemy.Fighter);
            Use("Map",s.Travel);
            Use("Map",s.Beat?.Postgame);Use("Flag",s.IfFlag);Use("Flag",s.SetFlag);Use("Flag",s.ClearFlag);
            Use("Card",s.Reward?.Take?.ToString());Use("Card",s.Reward?.Give?.ToString());Use("Card",s.Reward?.Need?.ToString());
            foreach(var r in s.Sequence?.Rules??[])Use(r.Kind.StartsWith("Flag")?"Flag":"Rule",r.Name);
            foreach(var phase in s.Boss?.Phases??[])
            {
                Use("Film",phase.Effects?.Film);Use("Flag",phase.Effects?.Flag);Use("Fighter",phase.Effects?.NpcStats?.Fighter);
                Use("Fighter",phase.Form?.Fighter);Use("Fighter",phase.Reinforcement?.Fighter);
                if(phase.When?.Kind=="Custom attack")Use("Move",phase.When.Move);
            }
        }
        var filter=Box(190);var names=Choices();var sites=Choices();
        StyleList(names);StyleList(sites);names.Dock=DockStyle.Left;names.Width=373;sites.Dock=DockStyle.Fill;
        var hint=Note("Select a reference to find its owner.");
        var keys=Array.Empty<string>();
        void Fill()
        {
            keys=refs.Keys.Where(k=>k.Contains(filter.Text,StringComparison.OrdinalIgnoreCase)).Order().ToArray();
            names.Items.Clear();sites.Items.Clear();
            foreach(var k in keys)names.Items.Add(k+"    ("+refs[k].Count+")");
            if(names.Items.Count>0)names.SelectedIndex=0;
        }
        names.SelectedIndexChanged+=(_,_)=>{
            sites.Items.Clear();if(names.SelectedIndex<0)return;
            foreach(var u in refs[keys[names.SelectedIndex]])sites.Items.Add(u.Where);
            hint.Text="Direct references only. Double-click a map or event use to open it.";
        };
        void Open()
        {
            if(names.SelectedIndex<0 || sites.SelectedIndex<0)return;
            var target=refs[keys[names.SelectedIndex]][sites.SelectedIndex];
            if(target.Key==null){hint.Text="Open the corresponding asset editor for "+target.Where;return;}
            form.Hide();Navigate(target.Key);if(target.Step>=0 && target.Step<steps.Items.Count)steps.SelectedIndex=target.Step;
            form.Close();
        }
        void Relink()
        {
            const string prefix="Film    /    ";
            if(names.SelectedIndex<0 || !keys[names.SelectedIndex].StartsWith(prefix))
                throw new InvalidDataException("Choose a film in the asset list.");
            string oldId=keys[names.SelectedIndex][prefix.Length..];
            var options=story.Films.Select(f=>f.Id).Where(id=>id!=oldId).ToArray();
            if(options.Length==0 || sites.Items.Count==0)
                throw new InvalidDataException("Choose a film with event links and create a second film first.");
            var next=Pick(255,options);
            using var confirm=Prompt("Replace film links",("Current film",Note(oldId)),("Use instead",next),
                ("Update",Note(sites.Items.Count+" links in events and templates.")),("Original film",Note("Kept in Cutscenes.")));
            if(confirm.ShowDialog(form)!=DialogResult.OK)return;
            var changed=ReplaceFilmLinks(story,oldId,next.Text);
            library.SaveStory(root,file,changed,validateOnly:true);
            Commit(changed);
            ShowSteps();
            form.Close();
        }
        sites.DoubleClick+=(_,_)=>Open();filter.TextChanged+=(_,_)=>Fill();
        var bottom=Bar(hint);bottom.Dock=DockStyle.Bottom;
        form.Controls.AddRange([sites,names,Bar(Note("Search assets"),filter,Tool("Show use",Open,Blue),
            Tool("Replace film links",Relink),Tool("Copy reference list",()=>{
                if(names.SelectedIndex>=0) Clipboard.SetText(keys[names.SelectedIndex]+Environment.NewLine+string.Join(Environment.NewLine,sites.Items.Cast<string>()));
            })),bottom]);
        Fill();ShowChapter(form);
    }
}
