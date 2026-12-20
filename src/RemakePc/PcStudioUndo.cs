namespace DbzLotss.RemakePc;

// Undo steps for one Studio page, oldest first. Each step is a snapshot of the
// page's edits. Typing in one field merges into a single step until something
// else happens. A snapshot with the same data only replaces the stored view, so
// choosing another fighter or move never adds a step.
internal sealed class EditHistory<T> where T : class
{
    internal const int Limit = 100;
    private readonly List<T> steps = [];
    private readonly Func<T, T, bool> same;
    private int cursor, saved;
    private string? merging;

    internal EditHistory(T start, Func<T, T, bool> same)
    {
        steps.Add(start);
        this.same = same;
    }

    internal T Current => steps[cursor];
    internal bool Dirty => cursor != saved;
    internal bool CanUndo => cursor > 0;
    internal bool CanRedo => cursor < steps.Count - 1;

    // Returns false when the data did not change.
    internal bool Record(T next, string? merge = null)
    {
        if (same(steps[cursor], next))
        {
            steps[cursor] = next;
            if (merge != merging) merging = null;
            return false;
        }
        steps.RemoveRange(cursor + 1, steps.Count - cursor - 1);
        if (saved > cursor) saved = -1;
        if (merge != null && merge == merging && cursor > 0 && saved != cursor)
        {
            // Typing back to the earlier value removes the step.
            if (same(steps[cursor - 1], next)) { steps.RemoveAt(cursor--); merging = null; }
            else steps[cursor] = next;
            return true;
        }
        steps.Add(next);
        cursor++;
        merging = merge;
        if (steps.Count > Limit) { steps.RemoveAt(0); cursor--; saved--; }
        return true;
    }

    internal T? Step(bool redo)
    {
        int target = cursor + (redo ? 1 : -1);
        if ((uint)target >= (uint)steps.Count) return null;
        merging = null;
        return steps[cursor = target];
    }

    // Ends the current typing step, so the next edit starts a new one.
    internal void Break() => merging = null;

    internal void Saved()
    {
        saved = cursor;
        merging = null;
    }
}
