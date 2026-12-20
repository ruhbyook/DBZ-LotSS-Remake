using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Events;
using DbzLotss.RemakeCore.Random;

namespace DbzLotss.RemakeCore.Content.Effects;

public sealed class ContentEffectContext
{
    public ContentEffectContext(
        BattleState state,
        BattleActorRef source,
        BattleActorRef? target = null,
        IRandomSource? random = null)
    {
        State = state ?? throw new ArgumentNullException(nameof(state));
        Source = source;
        Target = target;
        Random = random;
    }

    public BattleState State { get; }

    public BattleActorRef Source { get; }

    public BattleActorRef? Target { get; }

    public IRandomSource? Random { get; }
}
