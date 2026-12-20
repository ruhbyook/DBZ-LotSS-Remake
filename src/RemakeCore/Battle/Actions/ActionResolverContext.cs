using DbzLotss.RemakeCore.Random;

namespace DbzLotss.RemakeCore.Battle.Actions;

public sealed class ActionResolverContext
{
    public ActionResolverContext(
        IRandomSource random,
        BattleState? battleState = null,
        ActionResolverState? selectorState = null,
        Func<byte, int>? getActionKiCost = null)
    {
        Random = random ?? throw new ArgumentNullException(nameof(random));
        BattleState = battleState;
        SelectorState = selectorState ?? new ActionResolverState();
        GetActionKiCost = getActionKiCost ?? (_ => 0);
    }

    public BattleState? BattleState { get; }

    public IRandomSource Random { get; }

    public ActionResolverState SelectorState { get; }

    public Func<byte, int> GetActionKiCost { get; }

    public Func<BattleRecord, bool> CanUseFavoritePowerUp { get; set; } =
        record => record.Mode == 7 || record.Mode == record.FavoriteCardStyle;

    public int OpponentRosterGateCount { get; set; } = 4;
}
