using System.Windows.Forms;
using System.Drawing;
using DbzLotss.RemakeRuntime;
using static DbzLotss.RemakePc.StudioUi;

namespace DbzLotss.RemakePc;

internal sealed partial class PcMapEditor
{
    internal PcModTrial? ChooseTrial(PcModTrial? recent=null)
    {
        bool eventReady=CurrentEvent!=null || EventId==PcModStoryBook.Ending || Hook!=null || SelectedNpc is {Custom:true};
        var sequence=eventReady ? Sequence : [];
        var target=Pick(266,"Map start");
        if (eventReady && (sequence.Length>0 || CurrentEvent?.Shop!=null || CurrentEvent?.Training!=null)) target.Items.Add("Full event    /    "+EventId);
        var battleRows=sequence.Select((s,i)=>(s,i)).Where(x=>x.s.Encounter!=null || x.s.Opponent!=null).ToArray();
        target.DropDownWidth=550;
        foreach (var (s,i) in battleRows) target.Items.Add($"Fight only    /    Step {i+1}    /    {BattleName(s)}");
        if (target.Items.Count>1) target.SelectedIndex=1;
        var party=Saga.Opening?.Team is {Length:>0} initial ? initial.ToList() : [new PcModAlly(0,0,1),new PcModAlly(1,2,1)];
        var roster=new ListBox { Height=113,BackColor=Ink, ForeColor=TextColor };
        var people=PartyChoices();
        if(recent!=null && recent.Party.Any(m=>!people.Any(p=>p.Curve==m.Curve && p.Levels.Contains(m.Level))))recent=null;
        if(recent!=null)party=recent.Party.ToList();
        void Fill(int n)
        {
            roster.Items.Clear();
            foreach (var p in party) roster.Items.Add(people.First(c=>c.Curve==p.Curve).Label+"     Lv "+p.Level);
            roster.SelectedIndex=Math.Clamp(n,0,party.Count-1);
        }
        Fill(0);
        void Change(int index)
        {
            var next=PickAlly(roster.FindForm()!,index<0 ? null : party[index]);
            if (next==null) return;
            if (party.Where((_,i)=>i!=index).Any(p=>p.Curve==next.Curve) || index<0 && party.Count>=9)
                throw new InvalidDataException("Choose up to nine different fighters.");
            if (index<0) party.Add(next); else party[index]=next;
            Fill(index<0 ? party.Count-1 : index);
        }
        var buttons=Bar(Tool("Add",()=>Change(-1)),Tool("Edit",()=>Change(roster.SelectedIndex)),
            Tool("Remove",()=>{if (party.Count>1 && roster.SelectedIndex>=0){party.RemoveAt(roster.SelectedIndex);Fill(0);}}));
        buttons.AutoSize=false;buttons.Dock=DockStyle.None;buttons.Height=40;
        var cards=CardsForProject();
        var bag=new CheckedListBox { Height=96,BackColor=Ink,ForeColor=TextColor,CheckOnClick=true };
        bag.Items.AddRange(cards.Select(i=>i.Name+"   #"+i.Id).ToArray());
        var flags=Box(260);
        var money=Number(0,999,recent?.Zeni??500);
        if(recent!=null)
        {
            flags.Text=string.Join(",",recent.Flags);
            for(int i=0;i<cards.Length;i++)bag.SetItemChecked(i,recent.Bag.Contains(cards[i].Id));
        }
        // Personal scenarios live outside the project and exported ZIPs.
        string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DBZ-LotSS-Remake","trials",
            Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(Path.GetFullPath(root).ToUpperInvariant())))[..24]);
        var presets=Pick(260,"Current selection");
        if(Directory.Exists(folder))presets.Items.AddRange(Directory.GetFiles(folder,"*.json").Select(f=>Path.GetFileNameWithoutExtension(f)).Where(PcModFiles.ValidId).Order().ToArray());
        var saveAs=Box(260);
        var use=Toggle("Launch saved start and party",false);
        var details=Note(recent!=null ? "Reusing your last test party, bag and flags." :
            Saga.Opening!=null ? "Using the project's starting team." : "Default test party. Adjust levels below.");
        PcModTrial? saved=null;
        presets.SelectedIndexChanged+=(_,_)=>Guard(()=>{
            saved=null;use.Checked=false;
            if(presets.SelectedIndex<=0){details.Text="Using the current location and party below.";return;}
            var t=System.Text.Json.JsonSerializer.Deserialize<PcModTrial>(File.ReadAllText(Path.Combine(folder,presets.Text+".json")))
                ??throw new InvalidDataException("Invalid scenario.");
            if(t.Battle && t.Event is {} key)
            {
                var scene=story.Field.FirstOrDefault(e=>e.Id==key)?.Steps ?? story.Campaign.FirstOrDefault(e=>e.Id==key)?.Steps ??
                    (key==PcModStoryBook.Ending?story.AfterNamek:story.Residents?.FirstOrDefault(e=>e.Key==key)?.Steps);
                if(scene?.ElementAtOrDefault(t.Step) is not {} step || step.Encounter==null && step.Opponent==null)
                    throw new InvalidDataException("That battle step changed. Choose a new starting point.");
            }
            if(t.Party.Any(m=>!people.Any(p=>p.Curve==m.Curve && p.Levels.Contains(m.Level))) ||
               t.Location!=null && !story.Maps.Any(m=>m.Id==t.Location) || t.Event!=null && t.Event!=PcModStoryBook.Ending &&
               !story.Field.Any(e=>e.Id==t.Event) && !story.Campaign.Any(e=>e.Id==t.Event) && !(story.Residents??[]).Any(e=>e.Key==t.Event))
                throw new InvalidDataException("A scenario resource has changed. Choose a new starting point.");
            saved=t;use.Checked=true;saveAs.Clear();
            details.Text=$"{t.Location??"Map "+t.Map} / {t.Event??"Start"} / Step {t.Step+1}";
            party=t.Party.ToList();Fill(0);money.Value=t.Zeni;flags.Text=string.Join(",",t.Flags);
            for(int i=0;i<cards.Length;i++)bag.SetItemChecked(i,t.Bag.Contains(cards[i].Id));
        });
        use.Text="Keep saved start. Edit party below.";
        var info=Note("");
        void Explain()
        {
            use.Enabled=saved!=null;
            target.Enabled=!use.Checked;
            int mode=use.Checked && saved!=null ? saved.Battle ? 2 : saved.Event!=null ? 1 : 0 : target.SelectedIndex;
            info.Text=mode==2 ? "Fight only skips earlier steps and rewards." :
                mode==1 ? "Start at step one and follow story choices." : "Explore from the map's starting point.";
        }
        use.CheckedChanged+=(_,_)=>Explain();
        presets.SelectedIndexChanged+=(_,_)=>Explain();
        target.SelectedIndexChanged+=(_,_)=>Explain();
        Explain();
        using var form=Prompt("Test here    /    "+maps.Text,("Saved scenario",presets),("",details),("Location",use),("Start at",target),("",info),("Party",roster),("",buttons),("Bag",bag),
            ("Zeni",money),("Flags (comma list)",flags),("Save as (optional)",saveAs),("Test session",Note("F6 Inspect   F7 Skip   F8 Retry battle")));
        ((Button)form.AcceptButton!).Text=Dirty ? "Save + run" : "Run test";
        BeforeApply(form,bag,()=>{if(bag.CheckedIndices.Count>24)throw new InvalidDataException("Choose up to 24 item cards.");});
        BeforeApply(form,saveAs,()=>{
            if(saveAs.Text.Trim() is {Length:>0} name && !PcModFiles.ValidId(name))
                throw new InvalidDataException("Use letters, digits, - or _ in a scenario name.");
        });
        if (ShowChapter(form)!=DialogResult.OK) return null;
        var start=TrialOrigin(target.SelectedIndex>0);
        bool battle=target.SelectedIndex>=2;
        var trial=new PcModTrial(Field?.Id ?? content.CampaignData.InitialSpawn.Map,Door,Field==null ? Area.Id : null,start.X,start.Y,
            target.SelectedIndex==0 ? null : SelectedNpc?.Key ?? EventId,battle ? battleRows[target.SelectedIndex-2].i : 0,
            battle,party.ToArray(),flags.Text.Split(',',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries),
            bag.CheckedIndices.Cast<int>().Select(i=>cards[i].Id).ToArray(),(int)money.Value);
        if(use.Checked && saved!=null)trial=saved with {Party=trial.Party,Flags=trial.Flags,Bag=trial.Bag,Zeni=trial.Zeni};
        if(saveAs.Text.Trim() is {Length:>0} key)
        {
            Directory.CreateDirectory(folder);
            string path=Path.Combine(folder,key+".json");
            if(!File.Exists(path) || MessageBox.Show(this,"Replace this scenario?",key,MessageBoxButtons.YesNo)==DialogResult.Yes)
                File.WriteAllText(path,System.Text.Json.JsonSerializer.Serialize(trial));
        }
        return trial;
    }

    private PcModWorldOrigin TrialOrigin(bool useEvent)
    {
        var start=Field is {} map ? CampaignStart(map) : new PcModWorldOrigin(Area.StartX,Area.StartY);
        if(Room is {} room) start=new(room.SpawnX,room.SpawnY);
        if(useEvent && CurrentEvent is {} e)
        {
            var points=new[]{(0,16),(0,-16),(16,0),(-16,0)};
            foreach(var (dx,dy) in points)
            {
                int x=e.X+dx,y=e.Y+dy;
                if(Field!=null ? x>=8 && y>=8 && x<Field.Width-8 && y<Field.Height-8 : Area.Open(x,y))
                {start=new(x,y);break;}
            }
        }
        return start;
    }

    internal void MakeHero()
    {
        if (cast.Length==0) throw new InvalidDataException("Open Characters first to create a fighter.");
        var available=cast.Where(c=>!story.Heroes.Any(h=>h.Fighter==c.Id)).ToArray();
        if (available.Length==0) throw new InvalidDataException("Every project fighter already has a party entry.");
        var fighter=Pick(270,available.Select(c=>c.Id).ToArray());
        var people=PartyChoices().Where(p=>p.Curve<8).ToArray();
        var copy=Pick(260,people.Select(p=>p.Label).ToArray());
        using var form=Prompt("Make a fighter playable",("Character",fighter),("Copy growth from",copy),
            ("Next",Note("Recruit them using Party on an event step.")));
        if (ShowChapter(form)!=DialogResult.OK) return;
        var source=people[copy.SelectedIndex];
        var levels=content.CampaignData.Curves.Single(c=>c.Id==source.Curve).Levels.Where(l=>source.Levels.Contains(l.Level)).ToArray();
        int curve=Enumerable.Range(128,64).FirstOrDefault(i=>story.Heroes.All(h=>h.Curve!=i));
        if(curve==0) throw new InvalidDataException("All 64 hero slots are in use.");
        var actor=available[fighter.SelectedIndex];
        var next=story with { Heroes=[..story.Heroes,new(curve,actor.Name,levels,source.Curve,actor.Id)] };
        library.SaveStory(root,file,next,validateOnly:true);
        Commit(next);
        Status.Text=actor.Name+" can now join through Party in an event step.";
    }
}
