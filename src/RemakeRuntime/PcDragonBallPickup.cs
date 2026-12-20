namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSession
{
    // Script1D (86:D71F) sets quest6 before messageD9. Its native1D
    // (83:BEA0 -> BC33) removes the loaded type4 actor only after the
    // receipt, including any full-bag replacement wait. A later field
    // reconstruction still uses quest6 to omit the collected ball.
    private bool DragonBallPickupVisible(PcNpcPlacement npc) =>
        State.Map==11&&State.RoomDoor is null&&npc is{Id:75,Type:4}&&
        State.Story is{Stage:PcStoryStage.NamekCaveQuest,CaveQuest.Script:29};
}
