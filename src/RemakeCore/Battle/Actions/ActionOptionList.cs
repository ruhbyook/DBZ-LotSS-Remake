namespace DbzLotss.RemakeCore.Battle.Actions;

public sealed class ActionOptionList
{
    public ActionOptionList(byte cardId, IEnumerable<ActionListEntry> entries)
    {
        CardId = cardId;
        Entries = entries.ToArray();
        if (Entries.Count == 0)
        {
            throw new ArgumentException("Action option lists require at least one entry.", nameof(entries));
        }
    }

    public byte CardId { get; }

    public IReadOnlyList<ActionListEntry> Entries { get; }
}
