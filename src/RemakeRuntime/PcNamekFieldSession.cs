namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSession
{
    // Named field requests from03:F3A1. Following story owners remain separate;
    // a missing owner retains its request rather than silently skipping it.
    // Include the visible hull and its approaches; the original 48px square
    // excludes positions where the player is already standing beside the ship.
    public static bool NearNamekShip(int x,int y)=>Math.Abs(x-336)<=64&&Math.Abs(y-896)<=64;
    private bool TryNamekFieldEvent()
    {
        if(State.Map==16&&State.RoomDoor is null)
        {
            int? script=null;
            if(!QuestFlag(31))
            {
                if((State.X<384||State.X>=1408||State.Y<1536||State.Y>=2560)&&!QuestFlag(33)&&(!State.Flying||Data.Map(16).TerrainAt(State.X,State.Y)==0))
                {if(State.Flying)QuestFlag(9,true);script=49;}
            }
            else if(!QuestFlag(34)&&State.X>=1856&&State.X<2112&&State.Y>=736&&State.Y<992&&(!State.Flying||Data.Map(16).TerrainAt(State.X,State.Y)==0))
            {if(State.Flying)QuestFlag(8,true);script=50;}
            return script is int id && AutomaticFieldRequest(id);
        }
        if(State.Map!=9||State.RoomDoor is not null||State.Flying)return false;
        int? request=null;
        if(!QuestFlag(7)&&State.X>=808&&State.X<960&&State.Y>=256&&State.Y<400)request=22;
        else if(!QuestFlag(29)&&QuestFlag(0)&&QuestFlag(30))request=25;
        else if(QuestFlag(27)&&QuestFlag(0)&&QuestFlag(3)&&QuestFlag(7))
        {
            if(NearNamekShip(State.X,State.Y))
            {if(!QuestFlag(24)){QuestFlag(24,true);request=26;}}
            else
            {
                State.NamekField??=new();
                if(++State.NamekField.ReminderTicks>=128)
                {State.NamekField.ReminderTicks=0;StartMessage(0xD1);return true;}
            }
        }
        return request is int selected && AutomaticFieldRequest(selected);
    }
}
