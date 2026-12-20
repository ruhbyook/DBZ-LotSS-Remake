namespace DbzLotss.RemakeRuntime;

// Named travel checkpoints retained by source scene entry, healing interiors
// and ordinary warps. They are game state, not a serialized original memory map.
public sealed class PcFieldTravel
{
    public int X { get; set; }
    public int Y { get; set; }
    public int BaseX { get; set; }
    public int BaseY { get; set; }
    public int PreviousMap { get; set; }
    public int EntryMap { get; set; }
}
public static class PcFieldTravelRules
{
    // Resolved high-bit classification of the original48 map records.
    public static bool Alternate(int map)=>map is 2 or 3 or 4 or 6 or 8 or 10 or >=12 and <=15 or 17 or 19 or 21 or >=26 and <=46;
    public static bool HealerRoom(int map)=>map is 51 or 53 or 55;
    public static PcSpawn Escape(int map,PcFieldTravel travel)
    {
        // Native42 (03:CA2D), after an interior has selected its exterior.
        if(map is 8 or 15 or 12 or 26 or 19 or 34)
            return travel.EntryMap==19?new(19,128,480,1):new(travel.EntryMap,1664,1504,1);
        return new(map is >=32 and <48?travel.PreviousMap:map,travel.X&~7,travel.Y&~7,1);
    }
}
public sealed partial class PcSession
{
    private void SeedFieldTravel(int map)
    {
        State.SearchObjects=null;
        if(map<32)State.TrainingAllowance=new(){Map=map,Remaining=PcOptionalTrainingRules.Allowance(map)};
        var entry=Data.Map(map);
        if(entry.SpawnX>=entry.Width||entry.SpawnY>=entry.Height)return;
        State.FieldTravel=new(){X=entry.SpawnX,Y=entry.SpawnY,BaseX=entry.SpawnX,BaseY=entry.SpawnY,
            EntryMap=PcFieldTravelRules.Alternate(map)?State.FieldTravel?.EntryMap??0:map};
    }
    private static void RepairPiccoloTravel(PcSave state,PcGameData data)
    {
        // Map1 has only King Kai's ordinary house, no checkpoint-healer or
        // cave warp. Its chapter initializer is therefore the known source
        // checkpoint, including in older saves that retained Namek travel.
        // An already active Escape is validated rather than repaired.
        if(state.PiccoloField is null||state.Story?.Stage==PcStoryStage.FieldEscape||state.FieldTravel?.EntryMap==1)return;
        ValidateFieldTravel(data,state); // Do not repair malformed checkpoint values.
        var map=data.Map(1);
        state.FieldTravel=new(){EntryMap=1,X=map.SpawnX,Y=map.SpawnY,BaseX=map.SpawnX,BaseY=map.SpawnY};
    }
    private void RememberHealingEntrance(PcRoom room)
    {
        if(!PcFieldTravelRules.HealerRoom(room.Map))return;
        State.FieldTravel??=new(){EntryMap=room.ExteriorMap};
        State.FieldTravel.X=State.FieldTravel.BaseX=State.X;
        State.FieldTravel.Y=State.FieldTravel.BaseY=State.Y;
    }
    private void CompleteFieldWarp(int previous)
    {
        if(State.FieldTravel is not{} travel)return; // An old save has no invented history.
        travel.PreviousMap=previous;
        // 06:ECF5 tests the PREVIOUS map flags before reconstruction.
        // Entering a cave from a world field retains that cave entry map.
        if(!PcFieldTravelRules.Alternate(previous))travel.EntryMap=State.Map;
        // 02:D844 uses destination flags. Crank rooms retain the outer entry;
        // leaving one retires its recent-map selector without replacing it.
        if(PcFieldTravelRules.Alternate(State.Map))
        {
            if(previous is >=32 and <48)travel.PreviousMap=0;
            else if(State.Map is not(>=32 and <48)){travel.X=State.X;travel.Y=State.Y;}
        }
        else {travel.X=travel.BaseX;travel.Y=travel.BaseY;}
    }
    private static void ValidateFieldTravel(PcGameData data,PcSave state)
    {
        if(state.FieldTravel is not{} t)return;
        if(new[]{t.X,t.Y,t.BaseX,t.BaseY}.Any(x=>x is <0 or >65535)||t.PreviousMap is <0 or >=48||
            t.EntryMap is <0 or >=48||!data.Maps.Any(m=>m.Id==t.EntryMap))throw new InvalidDataException("Invalid field travel checkpoints.");
    }
}
