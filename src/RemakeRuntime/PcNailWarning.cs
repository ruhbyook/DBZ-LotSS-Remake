namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSession
{
    private bool TryPreArrivalNailWarning()
    {
        // Script37 calls native33, then returns through message253 while q1
        // is clear. Dende's map22 return exposes Nail before Piccolo arrives.
        if(State.PendingFieldScript!=55||State.Map!=22||State.Phase!=PcPhase.Field||
           State.RoomDoor is not null||State.Flying||State.Story is not null||
           State.Dialogue is not null||State.FirstFriezaField is not null||
           QuestFlag(1)||QuestFlag(28)||
           State.Party.Any(p=>p.ToRecord(Data).SlotFlags>=128&&(p.RosterIdentity??p.Curve)==2))
            return false;
        State.PendingFieldScript=null;
        StartMessage(253);
        return true;
    }
}
