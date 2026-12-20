namespace DbzLotss.RemakeCore.Battle.Actions;

public sealed class IdentityActionResolver : IActionResolver
{
    public static IdentityActionResolver Instance { get; } = new();

    private IdentityActionResolver()
    {
    }

    public byte ResolveAction(BattleSide side, BattleRecord record, ActionListEntry entry)
    {
        return entry.ActionId;
    }
}
