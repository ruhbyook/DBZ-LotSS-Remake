using System.Drawing;
using System.Windows.Forms;
using DbzLotss.RemakeRuntime;
using static DbzLotss.RemakePc.StudioUi;

namespace DbzLotss.RemakePc;

internal sealed partial class PcMapEditor
{
    private Form? campaignHub;
    private PcSaga Saga=>story.Saga??new();
    private static string[] MoveIds(PcModCharacter actor)=>actor.Levels
        .SelectMany(row=>new[]{row.Attack}.Concat(row.OtherAttacks??[])).Distinct().Order().ToArray();
    private string[] AllMoves()=>cast.SelectMany(MoveIds).Distinct().Order().ToArray();
    private void SaveSaga(PcSaga next)
    {
        var changed=story with {Saga=next};
        library.SaveStory(root,file,changed,validateOnly:true);
        Commit(changed);
        Status.Text="Campaign updated. Save the project to playtest.";
    }

    private void CampaignTools()
    {
        using var form=new StudioForm {Text="Campaign",ClientSize=new(578,614),Font=Body,BackColor=Ink,
            ForeColor=TextColor,StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,
            MaximizeBox=false,MinimizeBox=false,ShowInTaskbar=false};
        int y=16;
        void Link(string name,string hint,Action open)
        {
            var button=Tool(name,open,Blue);
            button.AutoSize=false;button.SetBounds(14,y,148,34);
            var label=Note(hint);label.Location=new(176,y+8);
            form.Controls.AddRange([button,label]);y+=45;
        }
        Link("Quests","Define objectives and show progress with F10.",()=>JournalEditor(false));
        Link("Status effects","Create timed effects and choose cures.",()=>JournalEditor(true));
        Link("New game","Start on a project map with a party and opening event.",Opening);
        Link("World states","Switch terrain and walls when a story flag is set.",WorldState);
        Link("Field sprites","Import standing, walking and flying poses.",FieldSprites);
        Link("Growth","Edit level stats and extend the level cap.",Growth);
        Link("Learn moves","Set the level for an equipped hero special.",Lessons);
        Link("Attack effects","Give a custom move a second effect.",Techniques);
        Link("Enemy tactics","Pick targets, low HP moves and passive abilities.",Strategies);
        Link("Abilities","Give heroes and enemies passive benefits.",Abilities);
        Link("Battle background","Choose the artwork for fights on this map.",Arena);
        var help=Note("Edit step > Team / ending changes groups, adds chapter titles and credits.\nUse Boss battle for triggers, Cards for items and Cutscenes for shot effects.");
        help.Location=new(16,y+7);
        var close=Tool("Done",()=>form.DialogResult=DialogResult.OK);
        close.Location=new(491,570);form.CancelButton=close;
        var suite=Bar(Tool("Flowchart",()=>{form.Hide();campaignHub=null;Flowchart();form.Close();},Blue),Tool("Templates",()=>{form.Hide();campaignHub=null;Templates();form.Close();}),Tool("Assets",()=>{form.Hide();campaignHub=null;Dependencies();form.Close();}));
        suite.Dock=DockStyle.None;suite.Location=new(12,564);suite.AutoSize=true;
        form.Controls.AddRange([help,close,suite]);
        campaignHub=form;
        try{ShowChapter(form);}finally{campaignHub=null;}
    }

    private void Lessons()
    {
        var heroes=story.Heroes.Where(h=>cast.Any(c=>c.Id==h.Fighter)).ToArray();
        if(heroes.Length==0)throw new InvalidDataException("Use Story > Add a hero to make a custom fighter playable first.");
        var fighter=Pick(290,heroes.Select(h=>h.Name+" / "+h.Curve).ToArray());
        var manifest=PcModFiles.Read<PcModManifest>(root,"mod.json");
        var specials=PcModFiles.Read<PcModAnimation[]>(root,manifest.Animations!).Where(m=>m.KiCost>0).Select(m=>m.Id).ToHashSet();
        var move=Pick(290);
        var level=Number(1,99,1);
        void ReadLevel()
        {
            level.Value=Saga.Lessons.FirstOrDefault(l=>l.Curve==heroes[fighter.SelectedIndex].Curve && l.Move==move.Text)?.Level??1;
        }
        void Fill()
        {
            var hero=heroes[fighter.SelectedIndex];
            move.Items.Clear();move.Items.AddRange(MoveIds(cast.First(c=>c.Id==hero.Fighter)).Where(specials.Contains).ToArray());
            if(move.Items.Count>0)move.SelectedIndex=0;
            ReadLevel();
        }
        Fill();move.SelectedIndexChanged+=(_,_)=>ReadLevel();fighter.SelectedIndexChanged+=(_,_)=>Fill();
        using var form=Prompt("Learn moves",("Playable fighter",fighter),("Special",move),("Minimum level",level),
            ("Level 1",Note("Use the move as soon as the rank equips it.")));
        BeforeApply(form, move, () =>
        {
            if(move.SelectedIndex<0)throw new InvalidDataException("Equip a special with a KI cost in Characters first.");
            int curve=heroes[fighter.SelectedIndex].Curve;
            var rows=Saga.Lessons.Where(l=>l.Curve!=curve || l.Move!=move.Text).ToList();
            if(level.Value>1)rows.Add(new(curve,move.Text,(int)level.Value));
            SaveSaga(Saga with {Lessons=rows.ToArray()});
        });
        ShowChapter(form);
    }

    private void Growth()
    {
        var people=PartyChoices();
        var actor=Pick(260,people.Select(p=>p.Label).ToArray());
        using var choose=Prompt("Growth",("Character",actor),("Level range",Note("Edit existing rows or extend up to level 99.")));
        if(ShowChapter(choose)!=DialogResult.OK)return;
        EditGrowth(people[actor.SelectedIndex]);
    }

    private void EditGrowth(PartyChoice actor)
    {
        int id=actor.Curve;
        var data=content.CampaignData;
        var original=story.Heroes.FirstOrDefault(h=>h.Curve==id)?.Levels ??
            data.Curves.Single(c=>c.Id==id).Levels.Where(l=>l.Level>0 && l.Level<=data.Combat.LevelCaps[id]).ToArray();
        if(original.Length==0)throw new InvalidDataException("This character has no normal growth table.");
        var levels=Saga.Growth.FirstOrDefault(g=>g.Curve==id)?.Rows ?? original;
        using var form=new StudioForm{Text="Growth   /   "+actor.Label,ClientSize=new(730,487),Font=Body,BackColor=Ink,
            ForeColor=TextColor,StartPosition=FormStartPosition.CenterParent,ShowInTaskbar=false};
        var table=Table("Level","Max HP","KI gain","BP gain","Total EXP","Rage");
        table.Columns[0].ReadOnly=true;
        foreach(var l in levels)table.Rows.Add(l.Level,l.Hp,l.Ki,l.Bp,l.Experience,l.Rage);
        int Read(int row,int col)=>int.TryParse(table[col,row].Value?.ToString(),out var result)?result:
            throw new InvalidDataException($"Enter a number on row {row+1}.");
        void Apply(bool reset)
        {
            table.EndEdit();
            var curves=Saga.Growth.Where(g=>g.Curve!=id).ToList();
            if(!reset)curves.Add(new(id,Enumerable.Range(0,table.RowCount)
                .Select(i=>new PcLevel(i+1,Read(i,1),Read(i,2),Read(i,3),Read(i,4),Read(i,5))).ToArray()));
            SaveSaga(Saga with {Growth=curves.ToArray()});form.DialogResult=DialogResult.OK;
        }
        var buttons=Bar(Tool("+ Level",()=>{
            table.EndEdit();int i=table.RowCount-1;
            if(i>=98)throw new InvalidDataException("The level cap is 99.");
            int gain=Math.Max(1,i>0 ? Read(i,4)-Read(i-1,4) : 100);
            int next=table.Rows.Add(i+2,Read(i,1),Read(i,2),Read(i,3),Read(i,4)+gain,Read(i,5));
            table.CurrentCell=table[1,next];
        }),Tool("Remove last",()=>{if(table.RowCount>original.Length)table.Rows.RemoveAt(table.RowCount-1);}),
            Tool("Restore original",()=>Apply(true)),Tool("Apply growth",()=>Apply(false),Blue));
        buttons.Dock=DockStyle.Bottom;
        form.Controls.AddRange([table,Heading("Level 1 uses starting KI and BP. Later rows add to them. EXP must increase."),buttons]);
        ShowChapter(form);
    }

    private void FieldSprites()
    {
        var people=PartyChoices();
        var member=Pick(260,people.Select(p=>p.Label).ToArray());
        byte[]? pixels=null;
        var panel=new Panel{Height=192,BackColor=Ink};
        void Fill()
        {
            pixels=Saga.Skins.FirstOrDefault(s=>s.Curve==people[member.SelectedIndex].Curve)?.Pixels;
            panel.Invalidate();
        }
        Fill();member.SelectedIndexChanged+=(_,_)=>Fill();
        panel.Paint+=(_,e)=>{
            Pixels(e.Graphics);
            if(pixels!=null)
            {
                using var bmp=BitmapOf(pixels,128,96);
                e.Graphics.DrawImage(bmp,0,0,S(256),S(192));
            }
            for(int i=0;i<12;i++)e.Graphics.DrawRectangle(Pens.SlateGray,i%4*S(64),i/4*S(64),S(64)-1,S(64)-1);
        };
        var buttons=new FlowLayoutPanel{Height=36};
        buttons.Controls.AddRange([Tool("Import PNG",()=>{
            using var file=new OpenFileDialog{Filter="PNG image|*.png"};
            if(file.ShowDialog(panel.FindForm())==DialogResult.OK){pixels=PcModTools.ReadPng(file.FileName,128,96);panel.Invalidate();}
        },Blue),Tool("Clear",()=>{pixels=null;panel.Invalidate();})]);
        using var form=Prompt("Field sprites",("Party leader",member),("128 x 96 PNG",panel),("32 x 32 per pose",buttons),
            ("Columns",Note("Down, up, left, right")),("Rows",Note("Standing, walking, flying. Feet at bottom.")));
        BeforeApply(form, member, () =>
        {
            int curve=people[member.SelectedIndex].Curve;
            var skins=Saga.Skins.Where(s=>s.Curve!=curve).ToList();
            if(pixels!=null)skins.Add(new(curve,pixels));
            SaveSaga(Saga with {Skins=skins.ToArray()});
        });
        ShowChapter(form);
    }

    private static (ListBox List,FlowLayoutPanel Bar,Func<PcModAlly[]> Read) TeamEditor(
        PcMapEditor editor,PcModAlly[]? previous)
    {
        var members=(previous??[]).ToList();
        var list=Choices();StyleList(list);list.Dock=DockStyle.None;list.Height=108;
        var people=editor.PartyChoices();
        void Fill()
        {
            list.Items.Clear();
            foreach(var m in members)
                list.Items.Add((people.FirstOrDefault(p=>p.Curve==m.Curve)?.Label??"?")+"    Lv "+m.Level);
            if(members.Count>0)list.SelectedIndex=members.Count-1;
        }
        Fill();
        var buttons=new FlowLayoutPanel{Height=36};
        buttons.Controls.AddRange([Tool("+ Member",()=>{
            if(members.Count>=9)throw new InvalidDataException("Use up to nine members.");
            var next=editor.PickAlly(list.FindForm()!);
            if(next==null)return;
            if(members.Any(m=>m.Curve==next.Curve))throw new InvalidDataException("Already on this team.");
            members.Add(next);Fill();
        }),Tool("Lead",()=>{
            if(list.SelectedIndex<1)return;
            int n=list.SelectedIndex;var item=members[n];members.RemoveAt(n);members.Insert(0,item);Fill();list.SelectedIndex=0;
        }),Tool("Remove",()=>{if(list.SelectedIndex>=0){members.RemoveAt(list.SelectedIndex);Fill();}})]);
        return (list,buttons,()=>members.ToArray());
    }

    private void Opening()
    {
        var old=Saga.Opening;
        var map=Options(story.Maps.Select(m=>m.Id),old?.Map,"Original campaign");
        var ev=Pick(260);
        void Fill()
        {
            ev.Items.Clear();ev.Items.Add("No opening event");
            if(map.SelectedIndex>0)
                ev.Items.AddRange(story.Field.Where(e=>e.Location==map.Text && e.Steps.Length>0).Select(e=>e.Id).ToArray());
            ev.SelectedIndex=0;
            if(old?.Event!=null && ev.Items.Contains(old.Event))ev.SelectedItem=old.Event;
        }
        Fill();map.SelectedIndexChanged+=(_,_)=>Fill();
        var team=TeamEditor(this,old?.Team??[new(0,0,1),new(1,2,1)]);
        using var form=Prompt("Campaign start",("New game",map),("First event",ev),("Starting team",team.List),("",team.Bar),
            ("Applies to",Note("Also sets the initial Test here party.")));
        BeforeApply(form,map,()=>SaveSaga(Saga with {Opening=map.SelectedIndex<=0 ? null : new(map.Text,Value(ev),team.Read())}));
        ShowChapter(form);
    }

    private PcModStoryStep EditBeat(Form? owner,PcModStoryStep step)
    {
        var beat=step.Beat;
        var team=TeamEditor(this,beat?.Team);
        var title=Box(260,beat?.Title??"");
        var end=Toggle("End campaign after this dialogue",beat?.Ending??false);
        var credits=Box(260,string.Join(Environment.NewLine,beat?.Credits??[]),90);
        var post=Options(story.Maps.Select(m=>m.Id),beat?.Postgame,"Stay here");
        void Enable()=>post.Enabled=credits.Enabled=end.Checked;
        Enable();end.CheckedChanged+=(_,_)=>Enable();
        using var form=Prompt("Team and ending",("Title / time skip",title),("Switch team",team.List),("",team.Bar),
            ("Empty team",Note("Keep current party. Returning allies keep stats.")),("Final step",end),
            ("Credits",credits),("One line per page",Note("Finishing sets the campaign-complete flag.")),("Post-game map",post));
        if((owner==null?ShowChapter(form):form.ShowDialog(owner))!=DialogResult.OK)return step;
        var group=team.Read();
        var pages=end.Checked ? credits.Lines.Select(s=>s.Trim()).Where(s=>s.Length>0).ToArray() : [];
        return step with {Beat=group.Length==0 && Optional(title)==null && !end.Checked ? null :
            new(group.Length==0?null:group,Optional(title),end.Checked,pages,end.Checked?Value(post):null)};
    }

    private void WorldState()
    {
        if(story.Maps.Length<2)throw new InvalidDataException("Create two project maps of the same size first.");
        var ids=story.Maps.Select(m=>m.Id).ToArray();
        var source=Pick(260,ids);if(source.Items.Contains(maps.Text))source.SelectedItem=maps.Text;
        var rows=Saga.Worlds.ToList();
        var list=Choices();StyleList(list);list.Dock=DockStyle.None;list.Height=136;
        var alt=Pick(260,ids);
        var flag=FlagName(260,null);
        var independent=Toggle("Use its events, houses and encounters",true);
        void Fill()
        {
            list.Items.Clear();
            foreach(var w in rows)list.Items.Add($"{w.Map}   /   {w.Flag}   >   {w.Variant}");
        }
        Fill();
        bool loading=false, pending=false;
        int editing=-1;
        void LoadRow(int index)
        {
            loading=true;
            editing=index;
            if(index>=0)
            {
                var w=rows[index];
                source.SelectedItem=w.Map;alt.SelectedItem=w.Variant;
                flag.Text=w.Flag;independent.Checked=w.Independent;
            }
            else flag.Clear();
            list.SelectedIndex=index;
            loading=false;
            pending=false;
        }
        void Changed(object? sender,EventArgs args) { if(!loading) pending=true; }
        source.SelectedIndexChanged+=Changed;alt.SelectedIndexChanged+=Changed;
        flag.TextChanged+=Changed;independent.CheckedChanged+=Changed;
        bool Discard() => !pending || MessageBox.Show(list.FindForm(),"Discard the changes to this rule?","World states",
            MessageBoxButtons.YesNo, MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes;
        list.SelectedIndexChanged+=(_,_)=>{
            if(loading || list.SelectedIndex==editing)return;
            if(Discard())LoadRow(list.SelectedIndex);
            else {loading=true;list.SelectedIndex=editing;loading=false;}
        };
        void ApplyRow()
        {
            if(source.Text==alt.Text || !PcModFiles.ValidId(flag.Text.Trim()))
                throw new InvalidDataException("Choose two different maps and enter a flag name.");
            if(rows.Where((_,i)=>i!=editing).Any(w=>w.Map==source.Text && w.Flag==flag.Text.Trim()))
                throw new InvalidDataException("This map already uses that flag. Choose a different flag.");
            int n=editing<0 ? rows.Count : editing;
            if(editing>=0)rows.RemoveAt(editing);
            rows.Insert(n,new(source.Text,flag.Text.Trim(),alt.Text){Independent=independent.Checked});
            loading=true;Fill();LoadRow(n);
        }
        var buttons=new FlowLayoutPanel{Height=38};
        buttons.Controls.AddRange([Tool("New rule",()=>{if(pending)ApplyRow();LoadRow(-1);}),
            Tool("Apply rule",ApplyRow,Blue),Tool("Remove",()=>{
                if(editing<0 || !Discard())return;
                rows.RemoveAt(editing);loading=true;Fill();LoadRow(-1);
            })]);
        using var form=Prompt("World states",("Last active wins",list),("Base map",source),("When flag is set",flag),
            ("Alternate map",alt),("Same size",independent),("",buttons),
            ("Apply all",Note("Includes the current rule. Both maps must\nhave the same size.")));
        ((Button)form.AcceptButton!).Text="Apply all";
        BeforeApply(form,flag,()=>{if(pending)ApplyRow();});
        BeforeApply(form,list,()=>SaveSaga(Saga with {Worlds=rows.ToArray()}));
        ShowChapter(form);
    }

    private void Techniques()
    {
        var ids=AllMoves();
        if(ids.Length==0)throw new InvalidDataException("Equip a custom move in Characters first.");
        var move=Pick(280,ids);
        var effect=Pick(280,"Normal","Drain HP","Drain KI","Heal","Stun","Self-destruct");
        var amount=Number(1,100,50);
        var hint=Note("");
        void Describe()
        {
            amount.Enabled=effect.SelectedIndex is 1 or 2 or 3;
            hint.Text=effect.Text switch{
                "Drain HP"=>"Restore a share of the damage dealt.",
                "Drain KI"=>"Steal a share of the target's maximum KI.",
                "Heal"=>"Recover a share of max HP instead of damage.",
                "Stun"=>"A hit makes the target skip an action.",
                "Self-destruct"=>"The user falls after attacking, even on a miss.",
                _=>"Use the move's normal damage."};
        }
        void LoadRow()
        {
            var r=Saga.Skills.FirstOrDefault(s=>s.Move==move.Text);
            effect.SelectedItem=r?.Effect??"Normal"; amount.Value=r?.Percent??50;Describe();
        }
        LoadRow();move.SelectedIndexChanged+=(_,_)=>LoadRow();effect.SelectedIndexChanged+=(_,_)=>Describe();
        using var form=Prompt("Attack effects",("Equipped move",move),("Effect",effect),("Amount (%)",amount),("",hint));
        BeforeApply(form, move, () =>
        {
            var rows=Saga.Skills.Where(s=>s.Move!=move.Text).ToList();
            if(effect.SelectedIndex>0)rows.Add(new(move.Text,effect.Text,(int)amount.Value));
            SaveSaga(Saga with {Skills=rows.ToArray()});
        });
        ShowChapter(form);
    }

    private void Strategies()
    {
        if(cast.Length==0)throw new InvalidDataException("Add a fighter in Characters first.");
        var foe=Pick(260,cast.Select(c=>c.Id).ToArray());
        var target=Pick(260,"Default","Lowest HP","Highest BP","Character");
        var people=PartyChoices();
        var member=Pick(260,people.Select(p=>p.Label).ToArray());
        var move=Pick(260);
        var limit=Number(1,100,25);
        var regen=Number(0,100,0);
        var absorb=Toggle("Absorb damaging KI attacks");
        void LoadRow()
        {
            var ai=Saga.Strategies.FirstOrDefault(r=>r.Fighter==foe.Text);
            target.SelectedItem=ai?.Target??"Default";
            member.SelectedIndex=Math.Max(0,Array.FindIndex(people,p=>p.Curve==ai?.Curve));
            member.Enabled=target.Text=="Character";
            move.Items.Clear();move.Items.Add("Normal AI");move.Items.AddRange(MoveIds(cast[foe.SelectedIndex]));
            move.SelectedIndex=0;if(ai?.Move!=null)move.SelectedItem=ai.Move;
            limit.Value=ai?.Threshold??25;regen.Value=ai?.Regen??0;absorb.Checked=ai?.Absorb??false;
        }
        LoadRow();foe.SelectedIndexChanged+=(_,_)=>LoadRow();
        target.SelectedIndexChanged+=(_,_)=>member.Enabled=target.Text=="Character";
        using var form=Prompt("Enemy tactics",("Enemy",foe),("Target",target),("Prefer",member),("At HP % or less",limit),
            ("Use if affordable",move),("Heal % per round",regen),("Passive",absorb),("Fallback",Note("Uses normal AI if the move is unavailable.")));
        BeforeApply(form, foe, () =>
        {
            var rows=Saga.Strategies.Where(r=>r.Fighter!=foe.Text).ToList();
            if(target.SelectedIndex>0 || move.SelectedIndex>0 || regen.Value>0 || absorb.Checked)
                rows.Add(new(foe.Text,target.Text,people[member.SelectedIndex].Curve,(int)limit.Value,Value(move),(int)regen.Value,absorb.Checked));
            SaveSaga(Saga with {Strategies=rows.ToArray()});
        });
        ShowChapter(form);
    }
}
