using System.Drawing;
using System.Windows.Forms;
using DbzLotss.RemakeRuntime;
using static DbzLotss.RemakePc.StudioUi;

namespace DbzLotss.RemakePc;

internal sealed partial class PcMapEditor
{
    internal void StoryOverview()
    {
        using var form=new StudioForm { Text="Story overview",Font=Body,BackColor=Ink,ForeColor=TextColor,
            StartPosition=FormStartPosition.CenterParent,ClientSize=new(888,550),MinimumSize=new(680,440),ShowInTaskbar=false };
        var tree=new TreeView { Dock=DockStyle.Fill,BackColor=StudioUi.Panel,ForeColor=TextColor,BorderStyle=BorderStyle.None,
            HideSelection=false,ItemHeight=S(26),Indent=S(20),LineColor=Muted,ShowNodeToolTips=true };
        var search=Box(220);
        var hint=Note("Select a step to edit it on the map.");
        var members=PartyChoices().ToDictionary(p=>p.Curve,p=>p.Label.Split("   /")[0]);
        var cards=CardsForProject().ToDictionary(i=>i.Id,i=>i.Name);
        string? Describe(Dictionary<int,string> names,int? key)=>key is int id ? names.GetValueOrDefault(id,id.ToString()) : null;
        void Fill()
        {
            tree.BeginUpdate();
            tree.Nodes.Clear();
            void Event(string chapter,string id,string title,PcModStoryStep[] sequence,string details="")
            {
                var lines=sequence.Select((s,i)=>
                {
                    var tags=new List<string>();
                    void Add(string name,object? value) { if(value!=null) tags.Add(name+" "+value); }
                    Add("Goal",s.Boss?.Goal?.Kind); Add("Party",s.Action?.Action);
                    foreach(var answer in s.Sequence?.Answers??[]) Add(answer.Text,answer.To);
                    foreach(var rule in s.Sequence?.Rules??[]) Add(rule.Kind,rule.Name);
                    Add("Chapter",s.Chapter); Add("Go to",s.Travel); Add("Film",s.Film);
                    Add("If",s.IfFlag); Add("Else",s.Otherwise); Add("Set",s.SetFlag); Add("Clear",s.ClearFlag);
                    Add("Join",Describe(members,s.Join?.Curve)); Add("Leave",Describe(members,s.Leave));
                    if(s.Transform is {} f)
                    {
                        Add("Form",content.CampaignData.Actor(f.Actor).Name);
                        Add("Sprites",Describe(members,f.SpriteCurve));
                        if(f.MinLevel>0)Add("Level",f.MinLevel);
                        if(f.Hp!=0)Add("HP +",f.Hp);
                        if(f.Ki!=0)Add("KI +",f.Ki);
                        if(f.Bp!=0)Add("BP +",f.Bp);
                        Add("Unable >",f.Failure);
                    }
                    Add("Fight",BattleName(s)); Add("Phases",s.Boss?.Phases.Length);
                    Add("Defeat >",s.Boss?.Loss); Add("Yes >",s.Yes); Add("No >",s.No); Add("Next >",s.Next);
                    if (s.Reward is {} r)
                    {
                        Add("Need",Describe(cards,r.Need)); Add("Take",Describe(cards,r.Take)); Add("Give",Describe(cards,r.Give)); Add("EXP",r.Xp); Add("Zeni",r.Zeni); Add("Unable >",r.Failure);
                    }
                    var text=string.Join(" ",s.Pages).Replace('\n',' ');
                    return ($"{i+1:00}   {s.Label}   {text[..Math.Min(40,text.Length)]}", string.Join("    /    ",tags),text);
                }).ToArray();
                if (!(chapter+title+details+string.Join(" ",lines)).Contains(search.Text.Trim(),StringComparison.OrdinalIgnoreCase)) return;
                var parent=tree.Nodes[chapter] ?? tree.Nodes.Add(chapter,chapter);
                parent.ForeColor=Gold;
                var node=parent.Nodes.Add(title+details);
                node.Tag=(id,-1); node.ForeColor=Cyan;
                for(int i=0;i<lines.Length;i++)
                {
                    var (caption,actions,text)=lines[i];
                    var child=node.Nodes.Add(caption);
                    child.Tag=(id,i); child.ToolTipText=text;
                    if (actions.Length>0) { var a=child.Nodes.Add(actions);a.Tag=child.Tag;a.ForeColor=Muted;child.Expand(); }
                }
                if (search.Text.Length>0 || id=="@"+EventId) node.Expand();
                parent.Expand();
            }
            Event("After Namek","@"+PcModStoryBook.Ending,"Continue from the ending",story.AfterNamek);
            foreach (var e in story.Field)
                Event(e.Chapter ?? "Field events","@"+e.Id,e.Id+"    /    "+(e.Location ?? "Map "+e.Map),
                    e.Steps,(e.Requires==null?"":"    after "+e.Requires)+(e.IfFlag==null?"":"    needs "+e.IfFlag)+
                    (e.UnlessFlag==null?"":"    unless "+e.UnlessFlag)+(e.Training!=null?"    training":e.Shop==null?"":"    shop"));
            foreach (var h in story.Campaign) Event("Campaign scripts","@"+h.Id,h.Id+"    /    "+h.Mode,h.Steps);
            foreach (var npc in (story.Residents ?? []).Where(n=>n.Custom)) Event("Campaign NPCs","#"+npc.Key,npc.Key,npc.Steps);
            tree.EndUpdate();
        }
        void Open(bool edit)
        {
            if (tree.SelectedNode?.Tag is not ValueTuple<string,int> target) { hint.Text="Choose an event or step first.";return; }
            form.Hide();
            Navigate(target.Item1);
            if (target.Item2>=0 && target.Item2<steps.Items.Count) steps.SelectedIndex=target.Item2;
            if (edit && CurrentEvent?.Training!=null) EditTraining();
            else if (edit && CurrentEvent?.Shop!=null) OpenShops();
            else if (edit && target.Item2>=0) EditStep(false);
            form.Close();
        }
        tree.NodeMouseDoubleClick+=(_,e)=>{if(e.Node.Tag!=null) {tree.SelectedNode=e.Node;StudioUi.Guard(this,()=>Open(true));}};
        search.TextChanged+=(_,_)=>Fill();
        form.Controls.AddRange([tree,Bar(Note("Find"),search,Tool("Show on map",()=>Open(false)),Tool("Edit step",()=>Open(true),Blue),
            Tool("Expand all",tree.ExpandAll),Tool("Collapse",tree.CollapseAll)),Heading("Story    /    Chapters, events and branches")]);
        var bottom=Bar(Tool("Flowchart",()=>{form.Close();Flowchart();},Blue),Tool("Templates",()=>{form.Close();Templates();}),Tool("Assets",()=>{form.Close();Dependencies();}),hint);bottom.Dock=DockStyle.Bottom;form.Controls.Add(bottom);
        Fill();
        ShowChapter(form);
    }

    private void StoreCards(PcModCard[] cards)
    {
        var next=story with {Cards=cards.Length==0 ? null : cards};
        library.SaveStory(root,file,next,validateOnly:true);
        Commit(next);
    }

    internal void ItemCards()
    {
        using var form=new StudioForm { Text="Item cards",Font=Body,BackColor=Ink,ForeColor=TextColor,ClientSize=new(722,408),
            StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,ShowInTaskbar=false };
        var list=new ListBox { Dock=DockStyle.Left,Width=224,BackColor=StudioUi.Panel,ForeColor=TextColor,BorderStyle=BorderStyle.None };
        var stock=content.CampaignData.Items.Where(i=>PcModDropRule.CanDrop(i.Id)).ToArray();
        var cards=(story.Cards??[]).ToList();
        var name=Box(202); name.MaxLength=7;
        var flag=Box(166);var percent=Toggle("Percent of max",false);
        var price=Number(0,999,0,95);var hp=Number(0,999,0,95);var ki=Number(0,999,0,95);
        var art=Pick(202,stock.Select(i=>i.Name+"  #"+i.Id).ToArray());
        var preview=new Panel {BackColor=StudioUi.Panel};
        byte[]? pixels=null;
        preview.Paint+=(_,e)=>
        {
            if (art.SelectedIndex<0) return;
            var portrait=content.CampaignData.FieldMenuArtwork!.BattleItems!.Items[stock[art.SelectedIndex].Id].Portrait;
            using var bmp=pixels==null ? BitmapOf(portrait.Pixels,portrait.Width,portrait.Height) : BitmapOf(pixels,32,32);
            Pixels(e.Graphics);e.Graphics.DrawImage(bmp,preview.ClientRectangle);
        };
        bool loading=false;
        void ShowCard(int index)
        {
            var c=cards[index];
            loading=true;
            flag.Text=c.UseFlag??"";percent.Checked=c.Percent;
            name.Text=c.Name;price.Value=c.Price;hp.Value=c.Hp;ki.Value=c.Ki;
            art.SelectedIndex=Array.FindIndex(stock,i=>i.Id==c.Artwork);
            pixels=c.Pixels;preview.Invalidate();loading=false;
        }
        void RefreshCards(int n)
        {
            list.Items.Clear();
            foreach (var c in cards) list.Items.Add($"   {c.Name}    #{c.Id}");
            if (cards.Count>0) list.SelectedIndex=Math.Clamp(n,0,cards.Count-1);
        }
        void NewCard()
        {
            if (cards.Count>=64) throw new InvalidDataException("This project already has 64 cards.");
            int id=Enumerable.Range(128,64).First(i=>cards.All(c=>c.Id!=i));
            cards.Add(new(id,"Tonic",20,50,0,2));
            RefreshCards(cards.Count-1);name.Focus();name.SelectAll();
        }
        void Import()
        {
            using var file=new OpenFileDialog{Title="32 x 32 card portrait",Filter="PNG image|*.png"};
            if(file.ShowDialog(form)!=DialogResult.OK)return;
            pixels=PcModTools.ReadPng(file.FileName,32,32);Sync();preview.Invalidate();
        }
        void Put(Control c,int x,int y,int w,int h=30)
        {
            c.Dock=DockStyle.None;c.AutoSize=false;c.SetBounds(x,y,w,h);form.Controls.Add(c);
        }
        form.Controls.Add(list);
        Put(Heading("Item card    /    Field and battle"),236,12,474,34);
        Put(Note("Name"),246,62,115);Put(name,347,57,195);
        Put(Note("Base price"),246,101,110);Put(price,347,96,98);
        Put(Note("Restore HP"),246,140,110);Put(hp,347,135,98);
        Put(Note("Restore KI"),246,179,110);Put(ki,347,174,98);
        Put(preview,565,59,128,128);
        Put(Note("Portrait"),246,219,100);Put(art,347,214,195);
        Put(Tool("Import PNG",Import),565,211,128);
        Put(Note("Set flag"),246,255,96);Put(flag,347,250,184);Put(percent,536,250,164);
        Put(Note("Zero HP and KI with no flag makes a key item for quest trades."),246,285,462);
        Put(Tool("+ New",NewCard),240,318,90);
        Put(Tool("Remove",()=>{
            if(list.SelectedIndex<0)return;
            int n=list.SelectedIndex;cards.RemoveAt(n);RefreshCards(n);
            if(cards.Count==0){name.Clear();pixels=null;preview.Invalidate();}
        }),336,318,94);
        Put(Tool("Apply list",()=>{
            if(list.SelectedIndex>=0)
            {
                int n=list.SelectedIndex;
                cards[n]=cards[n] with { Name=name.Text.Trim(),Price=(int)price.Value,Hp=(int)hp.Value,Ki=(int)ki.Value,
                    UseFlag=Optional(flag),Percent=percent.Checked,Artwork=stock[art.SelectedIndex].Id,Pixels=pixels };
            }
            StoreCards([..cards]);form.DialogResult=DialogResult.OK;
        },Blue),557,358,142);
        Put(Tool("Cancel",()=>form.DialogResult=DialogResult.Cancel),451,358,98);
        list.SelectedIndexChanged+=(_,_)=>{if(!loading && list.SelectedIndex>=0) ShowCard(list.SelectedIndex);};
        void Sync()
        {
            if(loading || list.SelectedIndex<0 || art.SelectedIndex<0)return;
            int n=list.SelectedIndex;
            cards[n]=cards[n] with { Name=name.Text.Trim(),Price=(int)price.Value,Hp=(int)hp.Value,Ki=(int)ki.Value,
                UseFlag=Optional(flag),Percent=percent.Checked,Artwork=stock[art.SelectedIndex].Id,Pixels=pixels };
            loading=true;
            list.Items[n]=$"   {cards[n].Name}    #{cards[n].Id}";
            loading=false;
        }
        flag.TextChanged+=(_,_)=>Sync();percent.CheckedChanged+=(_,_)=>Sync();
        name.TextChanged+=(_,_)=>Sync();
        foreach(var number in new[]{hp,ki,price}) number.ValueChanged+=(_,_)=>Sync();
        art.SelectedIndexChanged+=(_,_)=>{if(!loading){pixels=null;preview.Invalidate();Sync();}};
        if(cards.Count==0)NewCard();else RefreshCards(0);
        ShowChapter(form);
    }
}
