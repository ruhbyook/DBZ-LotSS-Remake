using DbzLotss.RemakeCore.Battle.Actions;
using DbzLotss.RemakeCore.Battle.Events;
using DbzLotss.RemakeCore.Random;

namespace DbzLotss.RemakeCore.Content;

public sealed class ContentActionExecutionOptions
{
    public BattleActorRef? Target { get; set; }

    public IActionResolver? ActionResolver { get; set; }

    public IRandomSource? Random { get; set; }

    public int AttackCount { get; set; } = 1;
}
