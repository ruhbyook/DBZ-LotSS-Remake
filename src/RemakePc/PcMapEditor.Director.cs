using DbzLotss.RemakeRuntime;
using System.Windows.Forms;
using System.Drawing;
using static DbzLotss.RemakePc.StudioUi;

namespace DbzLotss.RemakePc;

internal sealed partial class PcMapEditor
{
    private PcIntervention? Intervention(Form owner,PcIntervention? old,bool battle)
    {
        var people=PartyChoices();
        StudioPicker Person(int? curve)
        {
            var p=Pick(258,people.Select(x=>x.Label).ToArray());
            p.SelectedIndex=Math.Max(0,Array.FindIndex(people,x=>x.Curve==curve));return p;
        }
        var mode=Pick(258,"None","Join","Leave","Sacrifice","Transform","Fuse");
        if(battle)mode.Items.Add("Absorb");
        mode.SelectedItem=old?.Action??"None";
        var who=Person(old?.Subject);var donor=Person(old?.Partner);
        var share=Number(0,100,old?.Share??100);
        var level=Number(1,99,old?.Ally?.Level??1);
        var form=old?.Form;
        var hint=Note("");
        var choose=Tool("Choose form",()=>{
            var result=FormAction(mode.FindForm()!,new(["Change"]){Transform=form,Permanent=true},["end"]);
            form=result.Transform;
            if(form!=null)who.SelectedIndex=Array.FindIndex(people,x=>x.Curve==form.Curve);
        });
        void ShowFields()
        {
            who.Enabled=mode.SelectedIndex>0;donor.Enabled=mode.Text=="Fuse";level.Enabled=mode.Text=="Join";
            choose.Enabled=mode.Text is "Transform" or "Fuse";share.Enabled=mode.Text is "Absorb" or "Fuse";
            hint.Text=mode.Text switch{
                "Join"=>"Returning members keep their stats.",
                "Sacrifice"=>"Set HP to zero. Keep a survivor.",
                "Fuse"=>"Consume the partner and add their stats.",
                "Absorb"=>"Boss consumes the selected party member.",
                "Transform"=>"Choose a form for the selected member.",
                "Leave"=>"Send this member to reserve.",_=>"Leave the party unchanged."};
        }
        mode.SelectedIndexChanged+=(_,_)=>ShowFields();ShowFields();
        using var dialog=Prompt("Party action",("Action",mode),("Member",who),("Starting level",level),("Fusion partner",donor),
            ("Inherit HP, KI, BP %",share),("New body",choose),("Permanent",hint));
        BeforeApply(dialog,who,()=>{
            if(mode.SelectedIndex==0)return;
            var p=people[who.SelectedIndex];
            if(mode.Text=="Transform" && form==null || choose.Enabled && form!=null && form.Curve!=p.Curve)
                throw new InvalidDataException("Choose a form for this member.");
            if(mode.Text=="Fuse" && who.SelectedIndex==donor.SelectedIndex)
                throw new InvalidDataException("Pick two different party members.");
        });
        if(dialog.ShowDialog(owner)!=DialogResult.OK)return old;
        if(mode.SelectedIndex==0)return null;
        var p=people[who.SelectedIndex];
        if(!choose.Enabled)form=null;
        return new(mode.Text,level.Enabled?new(p.Actor,p.Curve,(int)level.Value):null,p.Curve,people[donor.SelectedIndex].Curve,(int)share.Value,form);
    }

    private PcGoal? Objective(Form owner,PcGoal? old)
    {
        var kind=Pick(260,"Defeat all","Survive","Protect","Defeat target","Deadline","Escape");
        kind.SelectedItem=old?.Kind??"Defeat all";
        var count=Number(1,99,old?.Round??3);
        var slot=Number(1,5,old?.Kind=="Defeat target"?old.Target+1:1);
        var people=PartyChoices();
        var member=Pick(258,people.Select(p=>p.Label).ToArray());
        member.SelectedIndex=Math.Max(0,Array.FindIndex(people,p=>p.Curve==old?.Target));
        void ToggleFields(){
            count.Enabled=kind.Text is "Survive" or "Deadline" or "Escape";
            member.Enabled=kind.Text=="Protect";slot.Enabled=kind.Text=="Defeat target";
        }
        ToggleFields();kind.SelectedIndexChanged+=(_,_)=>ToggleFields();
        using var form=Prompt("Battle objective",("Goal",kind),("Rounds",count),("Keep alive",member),("Enemy number",slot),
            ("Escape",Note("Leave automatically after surviving.")),("Deadline",Note("Defeat all before the round limit ends.")),
            ("Early exit",Note("Continue to Next without kill rewards.")));
        if(form.ShowDialog(owner)!=DialogResult.OK)return old;
        return kind.SelectedIndex==0?null:new(kind.Text,(int)count.Value,member.Enabled?people[member.SelectedIndex].Curve:(int)slot.Value-1);
    }

    private void Abilities()
    {
        var people=PartyChoices();
        var target=Pick(260,people.Select(x=>"Party   "+x.Label).Concat(cast.Select(x=>"Enemy   "+x.Id)).ToArray());
        var infinite=Toggle("Restore KI each round",false);
        var guard=Pick(260,"None","KI","Physical");
        var heal=Number(0,100,0);var threshold=Number(1,100,100);var bp=Number(0,500,0);
        var defense=Number(2,255,30);
        var customDefense=Toggle("Override the fighter's normal defense",false);
        customDefense.CheckedChanged+=(_,_)=>defense.Enabled=customDefense.Checked;
        string Enemy()=>target.SelectedIndex<people.Length?"":cast.ElementAt(target.SelectedIndex-people.Length).Id;
        int Curve()=>target.SelectedIndex<people.Length?people[target.SelectedIndex].Curve:-1;
        bool Match(PcAbility a)=>a.Fighter==Enemy() && (a.Fighter.Length!=0 || a.Curve==Curve());
        void Fill()
        {
            var a=Saga.Abilities.FirstOrDefault(Match);
            guard.SelectedItem=a?.Guard??"None";heal.Value=a?.Regen??0;threshold.Value=a?.Below??100;
            bp.Value=a?.Power??0;infinite.Checked=a?.Infinite??false;
            customDefense.Checked=defense.Enabled=a is {Defense:>0};
            defense.Value=a is {Defense:>0}?a.Defense:30;
        }
        Fill();target.SelectedIndexChanged+=(_,_)=>Fill();
        using var form=Prompt("Passive abilities",("Fighter",target),("Unlimited KI",infinite),("Block damage",guard),
            ("Heal % per round",heal),("At HP % or less",threshold),("Combat BP bonus %",bp),
            ("Defense",customDefense),("Defense value",defense));
        if(ShowChapter(form)!=DialogResult.OK)return;
        var entries=Saga.Abilities.Where(a=>!Match(a)).ToList();
        if(infinite.Checked || guard.SelectedIndex>0 || heal.Value+bp.Value>0 || customDefense.Checked)
            entries.Add(new(Enemy(),Curve(),infinite.Checked,guard.Text,(int)heal.Value,(int)threshold.Value,(int)bp.Value){Defense=customDefense.Checked?(int)defense.Value:0});
        SaveSaga(Saga with {Abilities=entries.ToArray()});
    }
}
