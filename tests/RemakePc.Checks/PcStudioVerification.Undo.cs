using System.Windows.Forms;

namespace DbzLotss.RemakePc;

// Undo checks for the editor pages other than Maps. Each runs after the Studio
// check has edited the page, and leaves the edits the later save expects.
internal sealed partial class PcCharacterEditor
{
    internal void VerifyUndo(Action<bool, string> check)
    {
        string Hp() => ranks.Rows[0].Cells[1].Value?.ToString() ?? "";
        string original = name.Text;
        check(Dirty && CanUndo && !CanRedo && Hp() == "282", "Fighter edit was not an undo step.");
        name.Text = "Ab"; name.Text = "Abc";
        Undo(false);
        check(name.Text == original && Hp() == "282", "Typing a name was more than one undo step.");
        Undo(false);
        check(Hp() != "282" && !Dirty && !CanUndo, "Undo did not return to the saved fighter.");
        Undo(true);
        check(Hp() == "282" && Dirty, "Redo lost the fighter HP.");
        Undo(true);
        check(name.Text == "Abc" && !CanRedo, "Redo lost the fighter name.");
        Undo(false);
        if (cast.Count < 2) return;
        // Choosing a fighter is not an edit. Undo shows the fighter it changes.
        Navigate(cast[1].Id);
        check(CanRedo && Dirty, "Choosing a fighter added an undo step.");
        string other = Hp();
        ranks.Rows[0].Cells[1].Value = 777;
        Navigate(cast[0].Id);
        Undo(false);
        check(select.SelectedIndex == 1 && Hp() == other && Dirty, "Undo did not show the fighter it changed.");
        Navigate(cast[0].Id);
        check(Hp() == "282", "Undo lost the first fighter's edit.");
    }
}

internal sealed partial class PcAttackEditor
{
    internal void VerifyUndo(Action<bool, string> check)
    {
        int keys = grid.RowCount;
        decimal power = damage.Value;
        Undo(false);
        check(label.Text != "Nova", "Move name did not undo.");
        Undo(false);
        check(grid.RowCount == keys + 1, "Removing a key did not undo.");
        Undo(false);
        var cells = grid.Rows[1].Cells;
        check(cells[7].Value as string == "pulse" && Enumerable.Range(8, 4).All(i => cells[i].Value != null),
            "A shot and its coordinates were separate undo steps.");
        Undo(true); Undo(true); Undo(true);
        check(label.Text == "Nova" && grid.RowCount == keys && !CanRedo, "Redo did not restore the move edits.");
        // Returning a number to its earlier value removes the step.
        damage.Value = power + 50;
        damage.Value = power;
        check(!CanRedo, "Undoing by typing left a redo step.");
        Undo(false);
        check(label.Text != "Nova" && damage.Value == power, "Changing a number back left an empty undo step.");
        Undo(true);
        check(label.Text == "Nova", "Redo lost the move name.");
    }
}

internal sealed partial class PcFilmPreview
{
    internal void VerifyUndo(Action<bool, string> check)
    {
        check(Dirty && CanUndo, "Removing a shot was not an undo step.");
        Undo(false);
        check(!Dirty && Film.Shots.Length == 2 && cuts.Items.Count == 2 && cuts.SelectedIndex == 1, "Shot removal did not undo.");
        Undo(true);
        check(Dirty && Film.Shots.Length == 1 && cuts.Items.Count == 1, "Shot removal did not redo.");
    }
}

internal sealed partial class PcDialogueEditor
{
    internal void VerifyUndo(Action<bool, string> check)
    {
        var line = (Line)list.SelectedItem!;
        string Shown() => draft.Text.Replace("\r", "");
        list.SelectedIndex = list.SelectedIndex == 0 ? 1 : 0;
        Undo(false);
        check(Equals(list.SelectedItem, line) && Shown() == new string('x', 25), "Undo did not show the changed line.");
        Undo(false);
        check(!Dirty && edits.Count == 0 && Shown() == line.Text.Replace("\r", ""), "Dialogue undo did not restore the original.");
        Undo(true); Undo(true);
        check(Dirty && edits.Values.Single().Text == "A second signal!" && !CanRedo, "Dialogue redo failed.");
        draft.Text = "A second signal!!"; draft.Text = "A second signal!!!";
        Undo(false);
        check(Shown() == "A second signal!", "Typing a line was more than one undo step.");
    }
}

internal sealed partial class PcStatsEditor
{
    internal void VerifyUndo(Action<bool, string> check)
    {
        find.Text = "no such actor";
        Undo(false);
        var row = table.CurrentRow!;
        check(find.Text == "" && view.SelectedIndex == 7 && ((Source)row.Tag!).Group == 7 && row.Cells[1].Value?.ToString() != "71",
            "Stats undo did not show the changed level.");
        Undo(true);
        check(table.CurrentRow!.Cells[1].Value?.ToString() == "71" && !CanRedo, "Stats redo failed.");
        view.SelectedIndex = 0;
    }
}
