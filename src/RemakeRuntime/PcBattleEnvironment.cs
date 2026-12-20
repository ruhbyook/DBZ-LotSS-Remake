namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSession
{
    // Original00:8E76/scene01 keeps the exterior's1E7 flags when1A0
    // becomes the room-map identity. Room-map56's table byte03 belongs
    // to another field context; it must not select training graphics here.
    internal int BattleVisualMap => VisualMap(Data, State);
    private static int VisualMap(PcGameData data, PcSave state)
    {
        if (state.ModLocation is {} location && data.ModAreas?.GetValueOrDefault(location.Id) is {} area &&
            !data.Map(area.Source).Interior) return area.Source;
        return state.RoomDoor is {} door ? data.Rooms.Single(r=>r.Door==door).ExteriorMap : state.Map;
    }

    // Mod coordinates belong to the painted area. Resolve the cell back to
    // its source tile before asking for a terrain or a combat backdrop.
    internal byte BattleTerrain
    {
        get
        {
            if (State.ModLocation == null) return Data.Map(State.Map).TerrainAt(State.X,State.Y);
            var area = ModMap;
            var map = Data.Map(area.Source);
            int tile = area.Tiles[State.Y/16*area.Width+State.X/16], columns = map.Width/16;
            return map.TerrainAt(tile%columns*16+(State.X&15),tile/columns*16+(State.Y&15));
        }
    }
    public int CombatBackgroundIndex(int terrain,bool training=false)
        => ScriptedBattleBackground ?? Data.BattleArtwork!.BackgroundIndex(BattleVisualMap,terrain,training);
    private byte BattleVisualFlags => BattleVisualFlagsFor(Data,State);
    private static byte BattleVisualFlagsFor(PcGameData data,PcSave state)
    {
        var map=VisualMap(data,state);
        return data.BattleArtwork!.MapFlags[map];
    }
    private static bool MatchesBattleVisualFlags(PcGameData data,PcSave state,int flags)
        =>flags==BattleVisualFlagsFor(data,state)||flags==data.BattleArtwork!.MapFlags[state.Map];

    private void RepairKnownBattleEnvironment()
    {
        // The old Nail selector3 and correct18 resolve to the same source
        // group3/palette/tiles. Retain those active checkpoints unchanged.
        var raditz=State.Story?.Stage==PcStoryStage.RaditzBattle&&State.Battle?.Encounter==5;
        if (!(CaveGuardBattleActive||raditz) || State.Battle is not {NativeSkills:{} requests} battle) return;
        var expected=Data.BattleArtwork!.BackgroundIndex(BattleVisualMap,Data.Map(State.Map).TerrainAt(State.X,State.Y));
        var previous=raditz?0:3;
        if(previous==expected)return;
        var changed=requests.Where(pair=>pair.Value.Environment.ArenaIndex==previous).Select(pair=>pair.Key).ToHashSet();
        if(changed.Count==0)return;
        foreach(var index in changed)
        {
            var request=requests[index];
            requests[index]=request with{Environment=request.Environment with{ArenaIndex=expected}};
        }
        // Re-enter only the current visual action. Combat results/resources
        // were already resolved and must never be applied a second time.
        if(battle.EventCursor>=battle.Events.Count)return;
        var header=battle.EventCursor;
        while(header>0&&requests.GetValueOrDefault(header)?.Header is null)header--;
        if(!changed.Any(index=>index>=header&&index<=battle.EventCursor))return;
        battle.EventCursor=header;battle.Presentation=null;
        battle.NativeGraphicsResidency=null;battle.NativeGraphicsResidencyUnavailable=null;
    }

    private void RepairPopoBattleEnvironment()
    {
        if(State is not {Map:56,RoomDoor:4,Story.Stage:PcStoryStage.PopoBattle,Battle:{Encounter:8,NativeSkills:{} requests} battle}||
            !requests.Values.Any(r=>r.Environment is{Map:56,Flags:0 or 3,ArenaIndex:0,Encounter:8}))return;
        // The old typed capture is validated before this one-time repair.
        // Only the already-resolved round's visual records change. Replay at
        // most the current action's header; never resolve attacks/rewards again.
        foreach(var index in requests.Keys.ToArray())
        {
            var request=requests[index];
            if(request.Environment is{Map:56,Flags:0 or 3,ArenaIndex:0,Encounter:8})
                requests[index]=request with{Environment=request.Environment with{Flags=BattleVisualFlags,ArenaIndex=7}};
        }
        if(battle.PhysicalVisuals is{} physical)
            foreach(var index in physical.Keys.ToArray())if(physical[index].Flags==3)physical[index]=physical[index] with{Flags=BattleVisualFlags};
        if(battle.SkillVisuals is{} skills)
            foreach(var index in skills.Keys.ToArray())if(skills[index].Flags==3)skills[index]=skills[index] with{Flags=BattleVisualFlags};
        if(battle.EventCursor<battle.Events.Count)
        {
            var header=battle.EventCursor;
            while(header>0&&(!requests.TryGetValue(header,out var request)||request.Header is null))header--;
            battle.EventCursor=header;
        }
        battle.Presentation=null;
        battle.NativeGraphicsResidency=null;
        battle.NativeGraphicsResidencyUnavailable=null;
    }
}
