using System.Drawing;
using System.Windows.Forms;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakePc;

internal sealed partial class PcMapEditor
{
    private void VerifyWheel(Action<bool,string> check)
    {
        bool full = false;
        void Repaint(object? sender,InvalidateEventArgs e) => full |= e.InvalidRect.Contains(canvas.ClientRectangle);
        canvas.Invalidated += Repaint;
        int y = canvas.AutoScrollPosition.Y;
        var wheel = typeof(StudioCanvas).GetMethod("OnMouseWheel",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        wheel.Invoke(canvas,[new MouseEventArgs(MouseButtons.None,0,10,40,120)]);
        canvas.Invalidated -= Repaint;
        check(canvas.AutoScrollPosition.Y > y && full,"Wheel up did not repaint the full map viewport.");
    }

    private void VerifyDropEditing(string output,string fighter,Action<bool,string> check)
    {
        using var dialog = new PcDropDialog(content.CampaignData,cast,null);
        void Prepare(Control c)
        {
            _ = c.Handle;
            foreach (Control child in c.Controls) Prepare(child);
            c.PerformLayout();
        }
        Prepare(dialog);
        var names = dialog.Controls.OfType<ListBox>().Single(l => l.SelectionMode != SelectionMode.None);
        var custom = dialog.Controls.OfType<CheckBox>().Single();
        var cards = dialog.Controls.OfType<StudioPicker>().OrderBy(c => c.Top).ToArray();
        var odds = dialog.Controls.OfType<NumericUpDown>().OrderBy(n => n.Top).ToArray();
        void Choose(string suffix)
        {
            names.SelectedIndex = Enumerable.Range(0,names.Items.Count).Single(i =>
                names.Items[i]!.ToString()!.EndsWith(suffix,StringComparison.Ordinal));
        }
        void Pick(int row,int id)
        {
            cards[row].SelectedIndex = Enumerable.Range(1,cards[row].Items.Count-1)
                .Single(i => cards[row].Items[i]!.ToString()!.EndsWith("#"+id,StringComparison.Ordinal));
        }
        Choose("/   "+fighter);
        custom.Checked = true;
        Pick(0,8);
        Choose("#3");
        custom.Checked = true;
        Pick(0,4);
        odds[0].Value = 55;
        Pick(1,1);
        odds[1].Value = 50;
        check(!names.Enabled,"Drop chances over 100% were allowed.");
        odds[1].Value = 15;
        Pick(1,4);
        check(!names.Enabled,"Duplicate item cards were allowed.");
        Pick(1,1);
        check(names.Enabled && dialog.Result.Length == 2,"Missing custom or original enemy rule.");
        var rule = dialog.Result.Single(r => r.Actor == 3);
        check(rule.Pick(54)==4 && rule.Pick(55)==1 && rule.Pick(69)==1 && rule.Pick(70)==null,"Invalid drop boundaries.");
        using var bmp = new Bitmap(dialog.Width,dialog.Height);
        dialog.DrawToBitmap(bmp,new(Point.Empty,dialog.Size));
        bmp.Save(Path.Combine(output,"item-drops.png"));
        custom.Checked = false;
        check(dialog.Result.Length==1,"Group fallback failed.");
        custom.Checked = true;
        cards[1].SelectedIndex = 0;
        odds[0].Value = 100;
        Choose("#4");
        custom.Checked = true;
        StoreDrops([..dialog.Result,rule with { Actor=6 }]);
        Undo(false);
        check(story.Drops == null,"Undo left behind drop rules.");
        Undo(true);
        check(story.Drops?.Length == 4,"Redo lost item edits.");
        void Reject(params PcModDropRule[] invalid)
        {
            bool refused = false;
            try { StoreDrops(invalid); }
            catch (InvalidDataException) { refused = true; }
            check(refused,"Invalid drop rule passed validation.");
        }
        Reject(rule,rule);
        Reject(rule with { Items = [new(40,100)] });
        Reject(rule with { Items = [new(2,70),new(1,31)] });
        Reject(rule with { Fighter = "missing", Actor = null });
        Commit(story with { Field = [new("reward-test",0,200,200,content.CampaignData.Images.First(i=>i.Width<=64 && i.Height<=64).Id,
            [new(["Battle"],Opponent:fighter),new(["Done"])])] });
    }

    private string VerifyReceipts(PcContent test,Action<bool,string> check)
    {
        PcSession Win(int id,int filled=0,bool scripted=false,bool fled=false,ushort seed=1)
        {
            var game = PcSession.New(test,skipOpening:true);
            var s = game.State;
            s.TestAssisted = true;
            s.Inventory = Enumerable.Repeat(new PcInventoryItem(0,0),filled).ToList();
            if (scripted) s.ModEvent = new() { Id="reward-test" };
            game.BeginBattle(id);
            foreach (var foe in s.Battle!.Enemies) foe.Hp=0;
            if (fled) s.Battle.Enemies[0].Unavailable=true;
            s.Phase=PcPhase.Victory;
            s.AttackRandom=seed;
            game.CompleteVictory();
            return game;
        }
        var game = Win(1,23);
        var active = game.State.Battle!.RewardReceipt!;
        check(active.Rules is [{Actor:3}],"Receipt did not retain the awarded rule.");
        var copy = PcSession.Restore(test,game.Save());
        check(copy.State.Battle!.RewardReceipt!.Drops is [4],"Drop receipt failed to reload.");
        check(game.State.Battle?.RewardReceipt?.Drops is [4] && game.State.Inventory.Count==24,"Bag limit broken.");
        check(Win(0,24).State.Battle == null,"Full bag blocked victory.");
        check(Win(3).State.Inventory.Count == 0,"Explicit no drops fell back to group.");
        check(Win(1,fled:true).State.Battle?.RewardReceipt?.Drops is [4],"Escaped enemy awarded a card.");
        var outcomes = Enumerable.Range(1,48).Select(n => Win(18,seed:(ushort)n).State.Inventory.FirstOrDefault()?.Id ?? -1);
        check(outcomes.ToHashSet().SetEquals([4,1,-1]),"Missing one of two cards or the no-drop outcome.");
        var native = Win(23);
        check(native.State.Inventory.Select(i=>i.Id).SequenceEqual(test.Data.BattleDropChoices[23][1]),"Untouched reward changed.");
        var solo = Win(test.ModStory!.Events["reward-test"][0].Encounter!.Value,scripted:true);
        check(solo.State.Battle?.RewardReceipt?.Drops is [8],"Scripted fighter inherited the campaign template reward.");
        var pending = solo.Save();
        solo = PcSession.Restore(test,pending);
        solo.AdvanceEvent();
        check(solo.State.ModEvent?.Step==1 && solo.State.Inventory.Count==1,"Scripted drop receipt blocked the next step.");
        return pending;
    }
}
