namespace DbzLotss.RemakeCore.Battle.Actions;

public sealed class ActionSelectionCatalog
{
    private readonly Dictionary<byte, ActionOptionList> lists;

    public ActionSelectionCatalog(IEnumerable<ActionOptionList> lists)
    {
        this.lists = lists.ToDictionary(item => item.CardId);
    }

    public ActionOptionList GetList(byte cardId)
    {
        if (!lists.TryGetValue(cardId, out var list))
        {
            throw new KeyNotFoundException($"No action option list registered for card id ${cardId:X2}.");
        }

        return list;
    }
}
