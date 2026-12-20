namespace DbzLotss.RemakeCore.Battle.Actions;

public interface IActionResolver
{
    byte ResolveAction(BattleSide side, BattleRecord record, ActionListEntry entry);
}
