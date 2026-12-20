using DbzLotss.RemakeCore.Battle.Events;

namespace DbzLotss.RemakeCore.Battle;

public static class BodySwitchPresentationIdentity
{
    private const int OriginalBodySwitchStagedState = 2;

    public static byte ResolveCardId(BattleState state, BattleActorRef actor, byte liveCardId)
    {
        ArgumentNullException.ThrowIfNull(state);

        if (state.BodySwitchState != OriginalBodySwitchStagedState ||
            state.BodySwitchSourceSnapshot is null ||
            state.BodySwitchTargetSnapshot is null)
        {
            return liveCardId;
        }

        if (state.BodySwitchSourceSide == actor.Side &&
            state.BodySwitchSourceIndex == actor.Index)
        {
            return state.BodySwitchSourceSnapshot.CardId;
        }

        if (state.BodySwitchTargetSide == actor.Side &&
            state.BodySwitchTargetIndex == actor.Index)
        {
            return state.BodySwitchTargetSnapshot.CardId;
        }

        return liveCardId;
    }
}
