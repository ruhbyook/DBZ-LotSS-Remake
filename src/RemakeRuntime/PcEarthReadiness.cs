namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSession
{
    private void UpdateEarthReadiness()
    {
        // 03:F247/F300: Piccolo is preferred; Gohan is checked only when
        // no active Piccolo record exists. This is not a two-fighter OR.
        if(State.Map!=5||State.RoomDoor is not null||State.Flying||State.SaiyanField is not null||QuestFlag(29)||QuestFlag(24))return;
        PcFighter? Find(int identity)=>State.Party.FirstOrDefault(p=>(p.RosterIdentity??p.Curve)==identity&&p.ToRecord(Data).SlotFlags>=0xC0);
        var piccolo=Find(2);
        if(piccolo is not null?piccolo.Level<9:Find(1)?.Level is not >=10)return;
        QuestFlag(29,true);
        for(var flag=32;flag<40;flag++)QuestFlag(flag,flag==35);
        for(var i=0;i<4;i++)
        {
            if(!QuestFlag(16+i))QuestFlag(25+i,false);
            QuestFlag(16+i,true);
        }
        // VisibleNpcs derives from these flags, replacing the original reload.
    }
}
