using DbzLotss.RemakeCore.Battle.Events;

namespace DbzLotss.RemakeCore.Content;

public sealed class ContentTargetChoice
{
    public ContentTargetChoice(BattleActorRef actor, bool isDefault)
    {
        Actor = actor;
        IsDefault = isDefault;
    }

    public BattleActorRef Actor { get; }

    public bool IsDefault { get; }
}
