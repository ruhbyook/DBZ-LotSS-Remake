namespace DbzLotss.RemakeCore.Content.Presentation;

public sealed class LocalSelectorState
{
    public byte Selector { get; private set; }

    public byte Page { get; private set; }

    public byte Bound { get; private set; }

    public void Set(byte selector, byte page = 0, byte bound = 0)
    {
        Selector = selector;
        Page = page;
        Bound = bound;
    }

    public void SetBound(byte bound)
    {
        Bound = bound;
    }

    public void ClearSelectorPair()
    {
        Selector = 0;
        Page = 0;
    }

    public void ClearAfterQueueCopy()
    {
        Selector = 0;
    }

    public void MoveForwardBounded()
    {
        if (Bound == 0)
        {
            Selector = 0;
            return;
        }

        Selector = (byte)(Selector + 1 >= Bound ? 0 : Selector + 1);
    }

    public void MoveBackwardBounded()
    {
        if (Bound == 0)
        {
            Selector = 0;
            return;
        }

        Selector = Selector == 0 ? (byte)(Bound - 1) : (byte)(Selector - 1);
    }

    public void MoveForwardFixed(byte size)
    {
        if (size == 0)
        {
            Selector = 0;
            return;
        }

        Selector = (byte)(Selector + 1 >= size ? 0 : Selector + 1);
    }

    public void MoveBackwardFixed(byte size)
    {
        if (size == 0)
        {
            Selector = 0;
            return;
        }

        Selector = Selector == 0 ? (byte)(size - 1) : (byte)(Selector - 1);
    }

    public void AdvancePageToBoundTail(byte maxPage)
    {
        Page = Page >= maxPage ? maxPage : (byte)(Page + 1);
        Selector = Bound == 0 ? (byte)0 : (byte)(Bound - 1);
    }

    public void DecrementPageOrClear(byte selectorWhenPageRemains)
    {
        if (Page == 0)
        {
            ClearSelectorPair();
            return;
        }

        Page--;
        Selector = selectorWhenPageRemains;
    }

    public LocalSelectorSnapshot Save()
    {
        return new LocalSelectorSnapshot(Selector, Page, Bound);
    }

    public void Restore(LocalSelectorSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        Selector = snapshot.Selector;
        Page = snapshot.Page;
        Bound = snapshot.Bound;
    }
}

public sealed class LocalSelectorSnapshot
{
    public LocalSelectorSnapshot(byte selector, byte page, byte bound)
    {
        Selector = selector;
        Page = page;
        Bound = bound;
    }

    public byte Selector { get; }

    public byte Page { get; }

    public byte Bound { get; }
}
