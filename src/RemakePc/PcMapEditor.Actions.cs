using System.Drawing;
using System.Windows.Forms;
using DbzLotss.RemakeRuntime;
using static DbzLotss.RemakePc.StudioUi;

namespace DbzLotss.RemakePc;

internal sealed partial class PcMapEditor
{
    private sealed record PartyChoice(int Curve,int Actor,string Label,int[] Levels);
    private PartyChoice[] PartyChoices()
    {
        var data=content.CampaignData;
        int[] actors=[0,9,1,10,11,12,13,15];
        var result=new List<PartyChoice>();
        foreach (var c in data.Curves.Where(c=>c.Id<actors.Length || c.Id==11))
        {
            int actor=c.Id==11 ? 97 : actors[c.Id];
            var levels=c.Levels.Where(l=>l.Hp>0 && l.Level<=Math.Max(1,(int)data.Combat.LevelCaps[c.Id])).Select(l=>l.Level).ToArray();
            if (levels.Length>0) result.Add(new(c.Id,actor,data.Actor(actor).Name,levels));
        }
        foreach (var h in story.Heroes)
        {
            // Different transformations often share the same in-game name.
            var label=h.Fighter!=null && story.Heroes.Count(other=>other.Name==h.Name)>1
                ? $"{h.Name}   /   {h.Fighter}" : h.Name;
            result.Add(new(h.Curve,10,label,h.Levels.Select(l=>l.Level).ToArray()));
        }
        var duplicates=result.GroupBy(p=>p.Label).Where(g=>g.Count()>1).Select(g=>g.Key).ToHashSet();
        return result.Select(p=>duplicates.Contains(p.Label) ? p with {Label=$"{p.Label}   /   {p.Curve}"} : p)
            .OrderBy(p=>p.Curve).Select(p=>Saga.Growth.FirstOrDefault(g=>g.Curve==p.Curve) is {} growth ?
            p with {Levels=growth.Rows.Select(l=>l.Level).ToArray()} : p).ToArray();
    }

    private PcModAlly? PickAlly(IWin32Window owner,PcModAlly? current=null)
    {
        var people=PartyChoices();
        var actor=Pick(250,people.Select(p=>p.Label).ToArray());
        var level=Pick(250);
        var bodies=content.CampaignData.Actors.OrderBy(a=>a.Id).ToArray();
        var body=Pick(250,bodies.Select(a=>a.Name+"   #"+a.Id).ToArray());
        void RefreshPerson()
        {
            var p=people[actor.SelectedIndex];
            level.Items.Clear();
            level.Items.AddRange(p.Levels.Select(l=>l.ToString()).ToArray());
            level.SelectedIndex=0;
            body.SelectedIndex=Array.FindIndex(bodies,b=>b.Id==p.Actor);
        }
        actor.SelectedIndex=Math.Max(0,Array.FindIndex(people,p=>p.Curve==current?.Curve));
        RefreshPerson();
        actor.SelectedIndexChanged+=(_,_)=>RefreshPerson();
        if (current!=null)
        {
            level.SelectedItem=current.Level.ToString();
            body.SelectedIndex=Array.FindIndex(bodies,a=>a.Id==current.Actor);
        }
        using var form=Prompt("Party member",("Fighter",actor),("Starting level",level),("Battle body",body),
            ("Returning ally",Note("Keeps their previous level and stats.")));
        if (form.ShowDialog(owner)!=DialogResult.OK) return null;
        return new(bodies[body.SelectedIndex].Id,people[actor.SelectedIndex].Curve,int.Parse(level.Text));
    }

    private PcModStoryStep PartyAction(Form owner,PcModStoryStep step)
    {
        var people=PartyChoices();
        var join=step.Join;
        var recruit=Tool("",()=>{join=PickAlly(owner,join) ?? join;},Blue);
        var leave=Options(people.Select(p=>p.Label),people.FirstOrDefault(p=>p.Curve==step.Leave)?.Label);
        var permanent=Toggle("Keep changes after the event",step.Permanent);
        void RefreshJoin() => recruit.Text=join==null ? "Choose a fighter" :
            (people.FirstOrDefault(p=>p.Curve==join.Curve)?.Label ?? join.Curve.ToString())+"    Lv "+join.Level;
        recruit.Click+=(_,_)=>RefreshJoin();
        RefreshJoin();
        var clear=Tool("Clear recruit",()=>{join=null;RefreshJoin();});
        using var form=Prompt("Party changes before dialogue",("Recruit",recruit),("",clear),("Leave",leave),
            ("Duration",permanent),("One event",Note("Use the same duration on every step.")));
        BeforeApply(form, leave, () =>
        {
            int? leaving=leave.SelectedIndex>0 ? people[leave.SelectedIndex-1].Curve : null;
            if (leaving!=null && (join?.Curve==leaving || step.Transform?.Curve==leaving)) throw new InvalidDataException("A departing fighter cannot also join or transform.");
        });
        if (form.ShowDialog(owner)!=DialogResult.OK) return step;
        int? leaving=leave.SelectedIndex>0 ? people[leave.SelectedIndex-1].Curve : null;
        return step with { Join=join, Leave=leaving, Permanent=permanent.Checked && (join!=null || leaving!=null || step.Transform!=null) };
    }

    private PcModStoryStep FormAction(Form owner,PcModStoryStep step,string[] labels)
    {
        var people=PartyChoices();
        var bodies=content.CampaignData.Actors.OrderBy(a=>a.Id).ToArray();
        var old=step.Transform;
        var who=Options(people.Select(p=>p.Label),people.FirstOrDefault(p=>p.Curve==old?.Curve)?.Label,"No transformation");
        var body=Pick(250,bodies.Select(a=>a.Name+"   #"+a.Id).ToArray());
        var heroes=story.Heroes.Where(h=>h.Fighter!=null).ToArray();
        var sprite=Options(heroes.Select(h=>h.Name+" / "+h.Fighter),null,"Use regular sprites and moves");
        sprite.SelectedIndex=Array.FindIndex(heroes,h=>h.Curve==old?.SpriteCurve)+1;
        body.SelectedIndex=Math.Max(0,Array.FindIndex(bodies,a=>a.Id==old?.Actor));
        who.SelectedIndexChanged+=(_,_)=>{
            if(who.SelectedIndex>0)body.SelectedIndex=Math.Max(0,Array.FindIndex(bodies,a=>a.Id==people[who.SelectedIndex-1].Actor));
        };
        var hp=Number(0,9999,old?.Hp??0);
        var ki=Number(0,9999,old?.Ki??0);
        var bp=Number(0,999999999,old?.Bp??0);
        var level=Number(0,99,old?.MinLevel??1);
        var failure=Options(labels,old?.Failure??"end");
        var permanent=Toggle("Keep changes after the event",step.Permanent);
        using var dialog=Prompt("Transformation",("Party member",who),("Battle body",body),("Sprites and moves",sprite),
            ("Custom sprites",Note("Use Story > Add a hero to add a set.")),("Extra max HP",hp),("Extra max KI",ki),("Extra BP",bp),
            ("Required level",level),("Missing / too low",failure),("Story condition",Note("Set Needs flag on the event step.")),("Duration",permanent),
            ("Reset a form",Note("Pick the base body with zero bonuses.")));
        BeforeApply(dialog,who,()=>{
            if(who.SelectedIndex>0 && step.Leave==people[who.SelectedIndex-1].Curve)
                throw new InvalidDataException("A departing fighter cannot transform.");
        });
        if(ShowChapter(dialog)!=DialogResult.OK)return step;
        if(who.SelectedIndex==0)return step with {Transform=null,Permanent=step.Permanent && (step.Join!=null || step.Leave!=null)};
        int curve=people[who.SelectedIndex-1].Curve;
        return step with {Permanent=permanent.Checked,Transform=new(curve,bodies[body.SelectedIndex].Id){
            Hp=(int)hp.Value,Ki=(int)ki.Value,Bp=(int)bp.Value,MinLevel=(int)level.Value,Failure=Value(failure)??"end",
            SpriteCurve=sprite.SelectedIndex>0 ? heroes[sprite.SelectedIndex-1].Curve : null}};
    }

    private PcItemDefinition[] CardsForProject() => PcModCard.Catalog(content.CampaignData,story.Cards).Items
        .Where(i=>PcModDropRule.CanDrop(i.Id)).OrderBy(i=>i.Name).ToArray();

    private PcModReward? RewardAction(Form owner,PcModReward? r,string[] labels)
    {
        var cards=CardsForProject();
        string Name(PcItemDefinition i) => i.Name+"    #"+i.Id;
        StudioPicker Card(int? id)=>Options(cards.Select(Name),cards.Where(i=>i.Id==id).Select(Name).FirstOrDefault());
        int? Id(StudioPicker p)=>p.SelectedIndex>0 ? cards[p.SelectedIndex-1].Id : null;
        var need=Card(r?.Need); var take=Card(r?.Take); var give=Card(r?.Give);
        var failure=Options(labels,r?.Failure ?? "end");
        var zeni=Number(0,999,r?.Zeni ?? 0); var xp=Number(0,16777215,r?.Xp ?? 0);
        using var form=Prompt("Quest rewards before dialogue",("Require card",need),("Take one",take),("Give one",give),
            ("Award Zeni",zeni),("Party EXP",xp),("If unable",failure),("Missing / full bag",Note("Skip this step without taking anything.")));
        using var pointer = Guide is { Guiding: true, Step: PcStudioTutorial.Lesson.Payout } && EventId == "exit"
            ? new StudioPointer(form, () => zeni.Value == 0 ? new(zeni, "Enter 50 Zeni") : new((Button)form.AcceptButton!, "Confirm payment")) : null;
        if ((inspectChapter == null ? form.ShowDialog(owner) : ShowChapter(form))!=DialogResult.OK) return r;
        if (Id(need)==null && Id(take)==null && Id(give)==null && zeni.Value+xp.Value==0) return null;
        return new(Id(need),Id(take),Id(give),(int)zeni.Value,(int)xp.Value,Value(failure) ?? "end");
    }

    private PcModBoss? BossAction(Form owner,PcModBoss? boss,string[] labels)
    {
        var goal=boss?.Goal;
        var opening=boss?.Opening;
        var objective=Tool("Objective",()=>goal=Objective(owner,goal));
        var phases=(boss?.Phases ?? []).ToList();
        var list=new ListBox { BackColor=Ink, ForeColor=TextColor, Height=145, IntegralHeight=false };
        var loss=Options(labels,boss?.Loss,"Normal game over");
        var stop=Number(0,99,boss?.LoseRound ?? 0);
        var foes=cast.SelectMany(f=>f.Levels.Select(l=>(Id:new PcModEnemy(null,f.Id,l.Level),Label:f.Id+"   Lv "+l.Level)))
            .Concat(PcModStoryBook.AvailableEncounters(content.CampaignData).SelectMany(g=>g.Slots.OfType<int>()).Distinct()
                .Select(i=>(Id:new PcModEnemy(i),Label:content.CampaignData.Actor(i).Name+"   #"+i))).ToArray();
        void Fill(int n)
        {
            list.Items.Clear();
            foreach (var p in phases) list.Items.Add($"R{p.Round} {p.When?.Kind}   {(p.Form==null?"":"Form   ")}{(p.Reinforcement==null?"":"+ Ally   ")}{p.Text.Replace('\n',' ')}");
            if (list.Items.Count>0) list.SelectedIndex=Math.Clamp(n,0,list.Items.Count-1);
        }
        Fill(0);
        void Edit(int n)
        {
            var p=n<0 ? null : phases[n];
            var effects=p?.Effects;
            var effectButton=Tool("Absorb / film / flag",()=>{
                var donor=Number(0,5,effects?.Donor??0);
                var hold=Number(0,5,effects?.Protect??0);
                var npc=Options(story.Field.Where(e=>e.Id!=EventId).Select(e=>e.Id),effects?.Npc);
                var stats=Enemy(effects?.NpcStats);
                var share=Number(0,100,effects?.Share??50);
                var flag=Box(255,effects?.Flag??"");
                var film=Options(story.Films.Select(f=>f.Id),effects?.Film);
                using var fx=Prompt("Phase effects",("Play cutscene",film),("Set story flag",flag),
                    ("Protect foe #",hold),("0 = off",Note("Keep at 1 HP until this phase resolves.")),("Consume foe #",donor),("2 to 5 or 0 for off",Note("Leader gains a share of the donor stats.")),
                    ("Or consume NPC",npc),("NPC stat source",stats),("Share %",share),
                    ("Moves and poses",Note("Use Replace leader for the resulting form.")));
                BeforeApply(fx, donor, () =>
                {
                    if(donor.Value==1 || donor.Value>0 && Value(npc)!=null)throw new InvalidDataException("Pick one donor other than the leader.");
                });
                if(fx.ShowDialog(list.FindForm())!=DialogResult.OK)return;
                effects=new((int)donor.Value,Value(npc),(int)share.Value,Value(film),flag.Text.Trim() is {Length:>0} key?key:null,Value(npc)==null?null:Read(stats),(int)hold.Value);
            });
            var action=p?.Action;
            var change=Tool("Party action",()=>action=Intervention(list.FindForm()!,action,true));
            var round=Number(2,99,p?.Round ?? Math.Min(99,(phases.LastOrDefault()?.Round ?? 1)+1));
            var text=Box(260,p?.Text ?? "",80);
            StudioPicker Enemy(PcModEnemy? e)=>Options(foes.Select(f=>f.Label),foes.FirstOrDefault(f=>f.Id==e).Label);
            var form=Enemy(p?.Form); var helper=Enemy(p?.Reinforcement);
            PcModEnemy? Read(StudioPicker picker)=>picker.SelectedIndex>0 ? foes[picker.SelectedIndex-1].Id : null;
            var optional=Toggle("Allow J to decline",p?.Optional??false);
            var condition=Pick(250,"Round only","Member HP %","Boss HP %","Party member","Member down","Enemy down","Custom attack","Game action","Rage","Fatal hit","Foe down","Member hits foe","Item used");
            condition.SelectedItem=p?.When?.Kind??"Round only";
            var number=Number(0,255,p?.When?.Value??50);
            var people=PartyChoices();
            var member=Pick(250,people.Select(p=>p.Label).ToArray());
            member.SelectedIndex=Math.Max(0,Array.FindIndex(people,x=>p?.When?.Kind is "Member HP %" or "Member hits foe" ? x.Curve.ToString()==p.When.Move : x.Curve==p?.When?.Value));
            var move=Options(AllMoves(),p?.When?.Move,"Choose a move");
            void Fields()
            {
                if(condition.Text is "Fatal hit" or "Foe down" or "Member hits foe" && (number.Value<1 || number.Value>5))number.Value=1;
                number.Enabled=condition.Text is "Member HP %" or "Boss HP %" or "Game action" or "Fatal hit" or "Foe down" or "Member hits foe" or "Item used";
                member.Enabled=condition.Text is "Member HP %" or "Party member" or "Member down" or "Member hits foe";
                move.Enabled=condition.Text=="Custom attack";
            }
            Fields();condition.SelectedIndexChanged+=(_,_)=>Fields();
            using var dialog=Prompt("Boss phase",("Earliest round",round),("Also requires",condition),
                ("%, slot or ID",number),("Member",member),("Attack",move),("Dialogue",text),("Replace leader",form),
                ("Party change",change),("Player choice",optional),("Reinforcement",helper),("Phase effects",effectButton));
            BeforeApply(dialog, round, () =>
            {
                if (phases.Where((_,i)=>i!=n).Any(x=>x.Round==round.Value))
                    throw new InvalidDataException("A phase already starts on this round. Choose a different round.");
            });
            BeforeApply(dialog, text, () =>
            {
                if (string.IsNullOrWhiteSpace(text.Text)) throw new InvalidDataException("Write a line for this phase.");
                PcModFiles.FitPage(text.Text.Trim());
            });
            PcPhaseCondition? gate=null;
            BeforeApply(dialog, condition, () =>
            {
                gate=condition.SelectedIndex==0 ? null : new(condition.Text,
                    member.Enabled && !number.Enabled ? people[member.SelectedIndex].Curve : (int)number.Value,condition.Text is "Member HP %" or "Member hits foe" ? people[member.SelectedIndex].Curve.ToString() : move.Enabled ? Value(move) : null);
                if(gate?.Valid()==false)throw new InvalidDataException("Check the HP percentage or choose a move.");
            });
            if (dialog.ShowDialog(list.FindForm())!=DialogResult.OK) return;
            if(n>=0)phases.RemoveAt(n);
            phases.Add(new((int)round.Value,text.Text.Trim(),Read(form),Read(helper)){When=gate,Action=action,Optional=optional.Checked,Effects=effects});
            phases.Sort((a,b)=>a.Round.CompareTo(b.Round));
            Fill(phases.FindIndex(p=>p.Round==round.Value));
        }
        var buttons=Bar(Tool("+ Phase",()=>Edit(-1),Blue),Tool("Edit",()=>{if(list.SelectedIndex>=0)Edit(list.SelectedIndex);}),
            Tool("Remove",()=>{if(list.SelectedIndex>=0){phases.RemoveAt(list.SelectedIndex);Fill(0);}}));
        buttons.Dock=DockStyle.None; buttons.AutoSize=false; buttons.Height=40;
        var summary=Note("");
        summary.AutoSize=false;summary.Height=46;summary.AutoEllipsis=true;
        void Summarize()=>summary.Text=opening==null ? "Uses the base battle." : string.Join(" + ",opening.Members.Select(EnemyName));
        Summarize();
        var lineup=Tool("Edit opening lineup",()=>{
            var slots=Enumerable.Range(0,5).Select(i=>Options(foes.Select(f=>f.Label),
                foes.FirstOrDefault(f=>f.Id==opening?.Members.ElementAtOrDefault(i)).Label,"Empty")).ToArray();
            using var form=Prompt("First round",("Leader",slots[0]),("Foe 2",slots[1]),("Foe 3",slots[2]),("Foe 4",slots[3]),("Foe 5",slots[4]),
                ("Empty lineup",Note("Use the battle chosen in the event step.")));
            if(form.ShowDialog(list.FindForm())!=DialogResult.OK)return;
            var members=slots.Where(s=>s.SelectedIndex>0).Select(s=>foes[s.SelectedIndex-1].Id).ToArray();
            opening=members.Length==0?null:new(1,members);Summarize();
        });
        using var prompt=Prompt("Boss battle",("First round",lineup),("Starts with",summary),("Win condition",objective),("During battle",list),("",buttons),("After defeat",loss),("Force loss round",stop),
            ("0 = play normally",Note("A defeat branch continues with 1 HP.")),("After victory",Note("Use Next to chain another battle step.")));
        BeforeApply(prompt, stop, () =>
        {
            if (stop.Value>0 && (Value(loss)==null || phases.Any(p=>p.Round>=stop.Value)))
                throw new InvalidDataException("Choose a defeat branch and put the loss after all phases.");
        });
        if (prompt.ShowDialog(owner)!=DialogResult.OK) return boss;
        return opening==null && goal==null && phases.Count==0 && Value(loss)==null ? null : new([..phases],Value(loss),(int)stop.Value){Goal=goal,Opening=opening};
    }
}
