namespace DbzLotss.RemakeCore.Battle.Actions;

public static class ActionListDisplayIterator
{
    public const int OriginalDisplayOffset = 2;
    public const int OutputSlotStride = 0x80;

    public static ActionListDisplayResult Collect(ActionOptionList list, int outputBase = 0)
    {
        ArgumentNullException.ThrowIfNull(list);

        var outputOffset = outputBase;
        var displayEntries = new List<ActionListDisplayEntry>();
        for (var index = 0; index < list.Entries.Count; index++)
        {
            var entry = list.Entries[index];
            if (!IsDisplaySlotValid(entry))
            {
                continue;
            }

            displayEntries.Add(new ActionListDisplayEntry(
                index,
                OriginalDisplayOffset + index,
                outputOffset,
                entry));
            outputOffset += OutputSlotStride;
        }

        return new ActionListDisplayResult(displayEntries);
    }

    public static bool IsDisplaySlotValid(ActionListEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return entry.IsValid && entry.SelectorKey != 0xFF;
    }
}

public sealed class ActionListDisplayResult
{
    public ActionListDisplayResult(IEnumerable<ActionListDisplayEntry> entries)
    {
        Entries = entries.ToArray();
    }

    public IReadOnlyList<ActionListDisplayEntry> Entries { get; }

    public int ValidOptionCount => Entries.Count;
}

public sealed class ActionListDisplayEntry
{
    public ActionListDisplayEntry(int entryIndex, int sourceOffset, int outputOffset, ActionListEntry entry)
    {
        EntryIndex = entryIndex;
        SourceOffset = sourceOffset;
        OutputOffset = outputOffset;
        Entry = entry ?? throw new ArgumentNullException(nameof(entry));
    }

    public int EntryIndex { get; }

    public int SourceOffset { get; }

    public int OutputOffset { get; }

    public ActionListEntry Entry { get; }
}
