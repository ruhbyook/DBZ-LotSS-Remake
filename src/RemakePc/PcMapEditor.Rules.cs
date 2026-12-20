using DbzLotss.RemakeRuntime;
using System.Windows.Forms;
using System.Drawing;
using static DbzLotss.RemakePc.StudioUi;

namespace DbzLotss.RemakePc;

internal sealed partial class PcMapEditor
{
    private PcSequence? Rules(Form owner,PcSequence? old,string[] labels)
    {
        var rules=(old?.Rules??[]).ToList();var answers=(old?.Answers??[]).ToList();
        var list=new ListBox {BackColor=Ink,ForeColor=TextColor,Height=138,IntegralHeight=false};
        var choices=new ListBox {BackColor=Ink,ForeColor=TextColor,Height=92,IntegralHeight=false};
        var people=PartyChoices();
        void Fill()
        {
            list.Items.Clear();choices.Items.Clear();
            foreach(var r in rules)
            {
                string name=r.Kind is "Member" or "Level at least" or "Train" or "Rest" or "Recover"?
                    people.FirstOrDefault(x=>x.Curve.ToString()==r.Name)?.Label??r.Name:r.Name;
                list.Items.Add($"{r.Kind}   {name}   {r.Value}");
            }
            foreach(var a in answers)choices.Items.Add(a.Text+"    >    "+a.To);
        }
        void Rule(int i)
        {
            var r=i<0?null:rules[i];
            var kind=Pick(255,"Flag set","Flag clear","Member","Level at least","At least","Below","Equals","Timer running",
                "Timer expired","Set","Add","Subtract","Start timer","Train","Rest","Recover","Start quest","Advance quest","Finish quest","Quest stage","Apply status","Remove status","Has status");
            kind.SelectedItem=r?.Kind??"Flag set";
            var name=Box(255,r?.Name??"");
            var who=Options(people.Select(p=>p.Label),people.FirstOrDefault(p=>p.Curve.ToString()==r?.Name)?.Label,"Party");
            var resource=Pick(255);
            var amount=Number(0,16777215,r?.Value??1);
            var hint=Note("");
            void Describe()
            {
                who.Enabled=kind.Text is "Train" or "Rest" or "Recover" or "Member" or "Level at least";
                bool status=kind.Text.EndsWith("status");
                resource.Enabled=status || kind.Text.Contains("quest",StringComparison.OrdinalIgnoreCase);
                resource.Items.Clear();
                if(resource.Enabled)
                {
                    resource.Items.AddRange(status?(Saga.Conditions??[]).Select(c=>c.Id).ToArray():(Saga.Quests??[]).Select(q=>q.Id).ToArray());
                    if(resource.Items.Count>0)resource.SelectedIndex=Math.Max(0,resource.Items.IndexOf(r?.Name??""));
                }
                if(status){who.Enabled=true;who.SelectedIndex=1+Array.FindIndex(people,p=>p.Curve==r?.Value);}
                name.Enabled=!who.Enabled && !resource.Enabled;
                amount.Enabled=kind.Text is not ("Timer running" or "Timer expired" or "Flag set" or "Flag clear" or "Rest" or "Recover" or "Member");
                if(resource.Enabled)amount.Enabled=kind.Text=="Quest stage";
                hint.Text=kind.Text switch{
                    "Quest stage"=>"Minimum stage. Start at 1.",
                    "Start quest" or "Finish quest" or "Advance quest"=>"Define objectives in Story > Quests.",
                    "Apply status" or "Remove status" or "Has status"=>"Pick the status and a single member.",
                    "Start timer"=>"Seconds of game ticks. Save keeps the timer.",
                    "Train"=>"EXP awarded to living participants.",
                    "Rest"=>"Restore HP and KI of living participants.",
                    "Recover"=>"Restore HP and KI, including KOs on the selected team.",
                    "Set" or "Add" or "Subtract"=>"Change a saved counter, e.g. days.",
                    _=>"A failed check takes the fallback route."};
            }
            Describe();kind.SelectedIndexChanged+=(_,_)=>Describe();
            using var form=Prompt("Condition or action",("Rule",kind),("Quest or status",resource),("Flag or variable",name),("Participant",who),("Amount",amount),("",hint));
            string Key()=>resource.Enabled?resource.Text:who.Enabled ? who.SelectedIndex<=0?"Party":people[who.SelectedIndex-1].Curve.ToString():name.Text.Trim();
            BeforeApply(form,kind,()=>{
                if(kind.Text.EndsWith("status") && who.SelectedIndex<1)throw new InvalidDataException("Select a party member.");
                string key=Key();
                if(!PcModFiles.ValidId(key) || key=="Party" && kind.Text is "Member" or "Level at least")throw new InvalidDataException("Choose a member or a valid variable name.");
            });
            if(form.ShowDialog(list.FindForm())!=DialogResult.OK)return;
            bool status=kind.Text.EndsWith("status");
            string key=Key();
            var next=new PcInstruction(kind.Text,key,status?people[who.SelectedIndex-1].Curve:(int)amount.Value);
            if(i<0)rules.Add(next);else rules[i]=next;Fill();
        }
        void Response(int i)
        {
            var a=i<0?null:answers[i];
            var line=Box(260,a?.Text??"");line.MaxLength=16;
            var target=Options(labels,a?.To??"end");
            using var dialog=Prompt("Player response",("Text",line),("Jump to",target));
            BeforeApply(dialog, line, () =>
            {
                if(string.IsNullOrWhiteSpace(line.Text))throw new InvalidDataException("Write the response.");
            });
            if(dialog.ShowDialog(list.FindForm())!=DialogResult.OK)return;
            var item=new PcResponse(line.Text.Trim(),Value(target)??"end");
            if(i<0)answers.Add(item);else answers[i]=item;Fill();
        }
        Control Actions(ListBox box,Action<int> change,Action<int> remove)
        {
            void Edit(){if(box.SelectedIndex>=0)change(box.SelectedIndex);}
            box.DoubleClick+=(_,_)=>Edit();
            var bar=Bar(Tool("Add",()=>change(-1),Blue),Tool("Edit",Edit),Tool("Remove",()=>{if(box.SelectedIndex>=0){remove(box.SelectedIndex);Fill();}}));
            bar.Dock=DockStyle.None;bar.AutoSize=false;bar.Height=38;return bar;
        }
        Fill();
        var fail=Options(labels,old?.Failure,"Stop and allow retry");
        using var panel=Prompt("Rules and choices",("All checks first",list),("",Actions(list,Rule,rules.RemoveAt)),("If any fail",fail),
            ("Then run actions",Note("Actions run in order before dialogue.")),("Answers",choices),("",Actions(choices,Response,answers.RemoveAt)),
            ("2 to 8 answers",Note("Clear Yes, No and Next. Use short text.")));
        BeforeApply(panel,choices,()=>{
            if(answers.Count is 1 or >8)throw new InvalidDataException("Use 2 to 8 answers or remove all answers.");
        });
        if((inspectChapter==null?panel.ShowDialog(owner):ShowChapter(panel))!=DialogResult.OK)return old;
        return rules.Count+answers.Count==0?null:new([..rules],Value(fail),[..answers]);
    }

    private PcPatrol? Movement(Form owner,PcPatrol? old)
    {
        var kind=Pick(260,"Stationary","Loop","Chase","Flee");kind.SelectedItem=old?.Mode??"Stationary";
        var delay=Number(0,36000,old?.Delay??0);var speed=Number(1,3600,old?.Speed??60);
        var points=(old?.Points??[]).ToList();
        var list=new ListBox{Height=100,BackColor=Ink,ForeColor=TextColor};
        void Fill(){list.Items.Clear();foreach(var pt in points)list.Items.Add($"X {pt.X}     Y {pt.Y}");}
        var x=Number(-4096,4096,0);var y=Number(-4096,4096,0);
        var buttons=Bar(Tool("Add point",()=>{points.Add(new((int)x.Value,(int)y.Value));Fill();}),
            Tool("Remove",()=>{if(list.SelectedIndex>=0){points.RemoveAt(list.SelectedIndex);Fill();}}));
        buttons.Dock=DockStyle.None;buttons.AutoSize=false;buttons.Height=38;Fill();
        var hint=Note("");
        void Mode(){
            hint.Text=kind.Text=="Loop"?"Ticks per segment. Returns to start.":"Ticks per pixel. Start with 1 or 2.";
            list.Enabled=buttons.Enabled=x.Enabled=y.Enabled=kind.Text=="Loop";
        }
        kind.SelectedIndexChanged+=(_,_)=>{speed.Value=kind.Text=="Loop"?60:1;Mode();};Mode();
        using var form=Prompt("Movement on project map",("Path",kind),("Timing",speed),("",hint),("Initial delay",delay),
            ("Offsets in pixels",list),("X from start",x),("Y from start",y),("",buttons),("Terrain",Note("Loops use straight lines. Check walls.")));
        if(form.ShowDialog(owner)!=DialogResult.OK)return old;
        return kind.SelectedIndex==0?null:new(kind.Text,(int)speed.Value,(int)delay.Value,kind.Text=="Loop"?[..points]:[]);
    }

    private void Arena()
    {
        var map=maps.Text;
        if(!story.Maps.Any(m=>m.Id==map) && !content.CampaignData.Maps.Any(m=>"Campaign "+m.Id==map))
            throw new InvalidDataException("Select an outdoor or project map.");
        byte[]? pixels=Saga.Arenas.FirstOrDefault(a=>a.Map==map)?.Pixels;
        var panel=new StudioCanvas{Height=174};
        panel.Paint+=(_,e)=>{if(pixels==null)return;using var bmp=BitmapOf(pixels,256,168);Pixels(e.Graphics);e.Graphics.DrawImage(bmp,0,0,S(256),S(168));};
        var import=Tool("Import PNG",()=>{
            using var file=new OpenFileDialog{Filter="PNG image|*.png"};
            if(file.ShowDialog(panel.FindForm())==DialogResult.OK){pixels=PcModTools.ReadPng(file.FileName,256,168);panel.Invalidate();}
        },Blue);
        using var form=Prompt("Battle background",("Selected map",Note(map)),("256 x 168 PNG",panel),("Static backdrop",import),
            ("Restore default",Tool("Clear",()=>{pixels=null;panel.Invalidate();})));
        if(ShowChapter(form)!=DialogResult.OK)return;
        var entries=Saga.Arenas.Where(a=>a.Map!=map).ToList();if(pixels!=null)entries.Add(new(map,pixels));
        SaveSaga(Saga with {Arenas=entries.ToArray()});
    }
}
