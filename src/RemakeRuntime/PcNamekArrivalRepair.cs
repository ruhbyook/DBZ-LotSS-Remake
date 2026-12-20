namespace DbzLotss.RemakeRuntime;
public sealed partial class PcSession
{
    private static void RepairNamekArrivalScratch(PcSave state)
    {
        if(state.Story is not{Stage:PcStoryStage.NamekJourney,Scene.Kind:PcEarlySceneKind.NamekFieldEntry}||state.StoryFlags.Contains("namek:arrival-flags-v2"))return;
        if(!state.StoryFlags.Remove("quest:0"))state.StoryFlags.Add("quest:0");
        state.StoryFlags.Add("namek:arrival-flags-v2");
    }
    private void RepairPrematureCargoFlag()
    {
        // Native child construction leaves identity0C in active/stored records,
        // including KO records. Do not infer or rewind ambiguous NPC branches.
        if(State.CartridgeImport is not null||State.LegacyImport is not null||!State.StoryFlags.Contains("chapter:namek")||State.StoryFlags.Contains("namek:arrival-flags-v2")||State.Phase!=PcPhase.Field||State.Story is not null||State.PendingFieldScript is not null||!QuestFlag(3))return;
        var area=State.RoomDoor is{} door?Data.Rooms.Single(r=>r.Door==door).ExteriorMap:State.Map;
        if(area is not(9 or 10)||State.Party.Concat(State.StoredParty).Any(p=>(p.RosterIdentity??p.Curve)==12))return;
        QuestFlag(3,false);State.StoryFlags.Add("namek:arrival-flags-v2");
        State.StoryFlags.Add("namek:repaired-premature-cargo");
    }
}
