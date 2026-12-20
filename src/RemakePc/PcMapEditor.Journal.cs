using System.Windows.Forms;
using DbzLotss.RemakeRuntime;
using static DbzLotss.RemakePc.StudioUi;

namespace DbzLotss.RemakePc;

internal sealed partial class PcMapEditor
{
    internal void JournalEditor(bool status)
    {
        var quests=(Saga.Quests??[]).ToList();
        var effects=(Saga.Conditions??[]).ToList();
        var list=Choices();StyleList(list);list.Dock=DockStyle.None;list.Height=210;
        void Fill()
        {
            list.Items.Clear();
            list.Items.AddRange(status?effects.Select(c=>$"{c.Id}    {c.Rounds} rounds").ToArray():
                quests.Select(q=>$"{q.Id}    {q.Title}").ToArray());
        }
        void Edit(int n)
        {
            var id=Box(260);
            if(!status)
            {
                var old=n<0?null:quests[n];
                id.Text=old?.Id??"";
                var title=Box(260,old?.Title??"");
                var steps=Box(260,string.Join(Environment.NewLine,old?.Objectives??[]),145);
                var show=Toggle("Show in journal (F10)",old?.Show??true);
                using var edit=Prompt("Quest",("ID",id),("Title",title),("One goal per line",steps),
                    ("In game",show),("Automatic flags",Note("ID-1, ID-2, ... and ID-done")));
                BeforeApply(edit,id,()=>{
                    if(!PcModFiles.ValidId(id.Text.Trim()) || id.Text.Trim().Length>24 || quests.Where((_,i)=>i!=n).Any(q=>q.Id==id.Text.Trim()))
                        throw new InvalidDataException("Choose a unique quest ID of up to 24 characters.");
                });
                BeforeApply(edit,title,()=>{
                    if(title.Text.Trim().Length is 0 or >55)throw new InvalidDataException("Use a title of 1 to 55 characters.");
                });
                BeforeApply(edit,steps,()=>{
                    var goals=steps.Lines.Select(x=>x.Trim()).Where(x=>x.Length>0).ToArray();
                    if(goals.Length is 0 or >64 || goals.Any(x=>x.Length>78))
                        throw new InvalidDataException("Enter 1 to 64 objectives, up to 78 characters per line.");
                });
                if(edit.ShowDialog(list.FindForm())!=DialogResult.OK)return;
                var entry=new PcQuest(id.Text.Trim(),title.Text.Trim(),steps.Lines.Select(x=>x.Trim()).Where(x=>x.Length>0).ToArray(),show.Checked);
                if(n<0)quests.Add(entry);else quests[n]=entry;
            }
            else
            {
                var old=n<0?null:effects[n];
                id.Text=old?.Id??"";
                var rounds=Number(1,999,old?.Rounds??3);
                var hp=Number(0,100,old?.Hp??0);var ki=Number(0,100,old?.Ki??0);
                var bp=Number(0,99,old?.Weaken??0);
                var skip=Toggle("Skip turn",old?.Paralyze??false);
                var cards=CardsForProject().Where(i=>i.Id is >=0 and <=4 or 8 || i.Id>=128 && story.Cards?.Any(c=>c.Id==i.Id && !c.Key)==true).ToArray();
                var cure=Pick(260,["None",..cards.Select(c=>c.Name+"  #"+c.Id)]);
                cure.SelectedIndex=1+Array.FindIndex(cards,c=>c.Id==old?.Cure);
                var move=Options(AllMoves(),old?.OnHit,"Event only");
                using var edit=Prompt("Party status",("ID",id),("Rounds",rounds),("HP drain %",hp),
                    ("KI drain %",ki),("Power loss %",bp),("Paralysis",skip),("Enemy hit",move),("Party cure",cure),
                    ("Each round",Note("HP drain stops at 1. Use Rules to remove.")));
                BeforeApply(edit,id,()=>{
                    if(!PcModFiles.ValidId(id.Text.Trim()) || effects.Where((_,i)=>i!=n).Any(q=>q.Id==id.Text.Trim()))
                        throw new InvalidDataException("Choose a unique status ID.");
                });
                if(edit.ShowDialog(list.FindForm())!=DialogResult.OK)return;
                var entry=new PcCondition(id.Text.Trim(),(int)rounds.Value,(int)hp.Value,(int)ki.Value,(int)bp.Value,
                    skip.Checked,cure.SelectedIndex>0?cards[cure.SelectedIndex-1].Id:null,Value(move));
                if(n<0)effects.Add(entry);else effects[n]=entry;
            }
            Fill();
        }
        Fill();
        var bar=new FlowLayoutPanel{Height=40};
        bar.Controls.AddRange([Tool("New",()=>Edit(-1),Blue),Tool("Edit",()=>{if(list.SelectedIndex>=0)Edit(list.SelectedIndex);}),
            Tool("Delete",()=>{if(list.SelectedIndex is int n && n>=0){if(status)effects.RemoveAt(n);else quests.RemoveAt(n);Fill();}})]);
        list.DoubleClick+=(_,_)=>{if(list.SelectedIndex>=0)Guard(()=>Edit(list.SelectedIndex));};
        using var form=Prompt(status?"Status effects":"Quests",("Definitions",list),("",bar),
            ("Event steps",Note(status?"Rules > Apply, remove or test a status.":"Rules > Start, advance or finish a quest.")));
        BeforeApply(form,list,()=>SaveSaga(Saga with {Quests=[..quests],Conditions=[..effects]}));
        ShowChapter(form);
    }
}
