using DbzLotss.RemakeCore.Battle.Actions;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Events;
using DbzLotss.RemakeCore.Random;

namespace DbzLotss.RemakeCore.Content;

public sealed class ContentBattleSessionOptions
{
    public IActionResolver? ActionResolver { get; set; }

    public IRandomSource? Random { get; set; }

    /// <summary>
    /// Optional per-actor override for attack repeat count (e.g., for editor cheats or scenarios).
    /// </summary>
    public Func<BattleActorRef, int>? AttackCountResolver { get; set; }
}
