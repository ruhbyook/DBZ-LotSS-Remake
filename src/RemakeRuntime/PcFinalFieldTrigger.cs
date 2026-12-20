namespace DbzLotss.RemakeRuntime;
public sealed partial class PcSession
{
    private bool TryFinalFieldTrigger()
    {
        // 03:F561: the final encounter begins on entering block08/0A,
        // independently of touching either visible combatant.
        if(State.Map!=24||State.RoomDoor is not null||State.Flying||!QuestFlag(8)||
            (State.X>>8)!=8||(State.Y>>8)!=10||State.LateFriezaField is null||
            State.Party is not{Count:1}||State.Party[0] is not{Hp:>0} goku||(goku.RosterIdentity??goku.Curve)!=0)return false;
        return AutomaticFieldRequest(64);
    }
}
