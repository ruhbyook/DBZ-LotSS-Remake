namespace DbzLotss.RemakeRuntime;

public enum PcFieldEscapePhase { Wait,Takeoff,Depart,BeforeReturn,FadeOut,FadeIn,Landing,AfterLanding }
public sealed class PcFieldEscape
{
    public PcFieldEscapePhase Phase { get; set; }
    public int Timer { get; set; }
    public int DeparturePixels { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool SourceRouteFrames { get; set; }
    public bool WasFlying { get; set; }
    public bool SkipTakeoff { get; set; }
    public int OriginMap { get; set; }
    public int OriginX { get; set; }
    public int OriginY { get; set; }
    public int OriginFacing { get; set; }
    public int? OriginDoor { get; set; }
    public PcSpawn Destination { get; set; }=new(0,0,0,1);
    public PcFlightTransition? Transition { get; set; }
}
public sealed partial class PcSession
{
    public bool CanUseEscape(int slot)=>CanOpenFieldItems&&(uint)slot<State.Inventory.Count&&State.Inventory[slot].Id==22&&EscapeDestination() is not null;
    private PcSpawn? EscapeDestination()
    {
        // Ship reconstruction selects the opposite room and its scripted spawn;
        // its coordinates do not use the retained outdoor checkpoint.
        if(State.GokuShipField is not null)return State.RoomDoor is 158 or 159?ShipEscapeDestination(State.RoomDoor.Value):null;
        if(State.FieldTravel is null||State.PiccoloField is not null&&State.FieldTravel.EntryMap!=1)return null;
        var map=State.RoomDoor is{} door?Data.Rooms.Single(r=>r.Door==door).ExteriorMap:State.Map;
        var goal=PcFieldTravelRules.Escape(map,State.FieldTravel);
        var destination=Data.Maps.SingleOrDefault(m=>m.Id==goal.Map);
        return destination is not null&&goal.X>=0&&goal.Y>=0&&goal.X<destination.Width&&goal.Y<destination.Height?goal:null;
    }
    private void BeginFieldEscape(int slot)
    {
        var goal=EscapeDestination()??throw new InvalidOperationException("No retained field return point is available.");
        var n=new PcFieldEscape{SourceRouteFrames=true,OriginMap=State.Map,OriginX=State.X,OriginY=State.Y,OriginFacing=State.Facing,OriginDoor=State.RoomDoor,WasFlying=State.Flying,SkipTakeoff=State.Flying||QuestFlag(32),Destination=goal};
        State.Inventory.RemoveAt(slot);if(n.WasFlying)QuestFlag(32,true);
        State.Story=new(){Stage=PcStoryStage.FieldEscape,Escape=n};
    }
    private void TickFieldEscape()
    {
        var n=State.Story!.Escape!;var clock=FieldDrawClock;State.Ticks++;
        void Next(PcFieldEscapePhase phase){n.Phase=phase;n.Timer=0;}
        switch(n.Phase)
        {
            case PcFieldEscapePhase.Wait:
                if(++n.Timer==32)
                {
                    if(n.SkipTakeoff)Next(PcFieldEscapePhase.Depart);
                    else {Next(PcFieldEscapePhase.Takeoff);n.Transition=new(){Pose=State.LastMovedTick>=0?Data.WalkingPoses[State.Facing]+((State.LastMovedTick&8)!=0?1:0):Data.StandingPoses[State.Facing]};}
                }break;
            case PcFieldEscapePhase.Takeoff:
                if(n.Transition!.Advance(Data,State.Facing,unchecked((int)clock))){n.Transition=null;Next(PcFieldEscapePhase.Depart);}break;
            case PcFieldEscapePhase.Depart:
                // 03:B0C6 first selects the route, then reads its segment.
                // The final decrement andFF read also keep the last picture.
                if(!n.SourceRouteFrames||n.Timer is >=2 and <49){State.Facing=1;n.DeparturePixels+=6;}
                if(++n.Timer==(n.SourceRouteFrames?51:47))Next(PcFieldEscapePhase.BeforeReturn);break;
            case PcFieldEscapePhase.BeforeReturn:if(++n.Timer==16)Next(PcFieldEscapePhase.FadeOut);break;
            case PcFieldEscapePhase.FadeOut:
                if(++n.Timer==33)
                {
                    RememberRadarWarpOrigin(n.Destination.Map);
                    CleanEscapeFieldRecords();State.SearchObjects=null;
                    var originField=n.OriginDoor is{} door?Data.Rooms.Single(r=>r.Door==door).ExteriorMap:n.OriginMap;
                    if(originField!=n.Destination.Map)State.NamekField=null;
                    State.Map=n.Destination.Map;State.X=n.Destination.X;State.Y=n.Destination.Y;State.Facing=1;
                    State.RoomDoor=EscapeDestinationDoor(State);State.CardExchangeRoomOpen=false;State.GuruRoom=null;State.Flying=true;State.LastMovedTick=-1;
                    State.CaveBoulder=null;State.Region=0; State.FieldEncounterInitialized=false;State.EncounterRate=0;State.EncounterDelay=59;
                    // Field reconstruction clears the low byte of004F. Keep the
                    // independent elapsed clock and0051 counter unchanged.
                    State.FieldClockOffset=checked((int)((FieldDrawClock&~255L)-State.Ticks));
                    State.CaveProgress=State.Map==11?new():null;n.DeparturePixels=0;Next(PcFieldEscapePhase.FadeIn);
                }break;
            case PcFieldEscapePhase.FadeIn:
                if(++n.Timer==33){Next(PcFieldEscapePhase.Landing);n.Transition=new(){Landing=true,Pose=Data.StandingPoses[1]};}break;
            case PcFieldEscapePhase.Landing:
                if(n.Transition!.Advance(Data,1,unchecked((int)clock))){n.Transition=null;State.Flying=false;Next(PcFieldEscapePhase.AfterLanding);}break;
            case PcFieldEscapePhase.AfterLanding:
                if(++n.Timer==8){QuestFlag(32,false);State.Story=null;}break;
            default:throw new InvalidDataException("Invalid Escape phase.");
        }
    }
    private void CleanEscapeFieldRecords()
    {
        // 06:E837 restores ready physical rows,keeps low C7 presence/form bits,
        // clears action/status and stores occupied KO bodies. No XP or heal.
        foreach(var p in State.Party)
        {
            var flags=p.ToRecord(Data).SlotFlags;
            if((flags&64)!=0){p.BattleDefense=null;p.BattleFavorite=null;p.BattleRage=null;if(p.Curve==7&&p.Level<17)p.Level=17;}
            if(p.BodyFlags is not null)p.BodyFlags=(byte)(flags&0xC7);
            p.Status=0;p.QueuedAction=0;p.ActionCursor=0;p.StatusGate=0;p.PowerCard=null;p.Kaioken=null;p.BattlePowerBackup=null;
            if(p.Id==58)p.Id=57;
            if((flags&0xC0)==0x80&&p.Curve is not null)
            {p.Unavailable=true;StoreFallenFighter(CloneFighter(p));}
        }
        State.Party.RemoveAll(p=>p.Id==74||p.Curve is not null&&(p.ToRecord(Data).SlotFlags&0xC0)==0x80);
        State.Inventory=State.Inventory.Select(item=>{var flags=Data.Items.Single(i=>i.Id==item.Id).Attributes;return item with{Attributes=(byte)(flags|((flags&0xC0)==0x80?1:0))};}).ToList();
    }
    private static void ValidateFieldEscape(PcGameData data,PcSave state)
    {
        var story=state.Story!;var n=story.Escape;
        if(n is null||n.Destination is null||!Enum.IsDefined(n.Phase)||state.Phase!=PcPhase.Field||state.Battle is not null||state.Dialogue is not null||state.PendingFieldScript is not null||state.FieldTravel is null&&state.GokuShipField is null||story.RemainingTicks!=0||
            typeof(PcStoryState).GetProperties().Any(p=>p.Name is not(nameof(PcStoryState.Stage) or nameof(PcStoryState.Escape) or nameof(PcStoryState.RemainingTicks))&&p.GetValue(story) is not null))throw new InvalidDataException("Invalid Escape owner.");
        var origin=data.Maps.SingleOrDefault(m=>m.Id==n.OriginMap);var goal=data.Maps.SingleOrDefault(m=>m.Id==n.Destination.Map);
        if(origin is null||goal is null||n.OriginX<0||n.OriginY<0||n.OriginX>=origin.Width||n.OriginY>=origin.Height||n.OriginFacing is <0 or >3||
            n.Destination.X<0||n.Destination.Y<0||n.Destination.X>=goal.Width||n.Destination.Y>=goal.Height||n.Destination.Facing!=1||
            n.OriginDoor is{} door&&!data.Rooms.Any(r=>r.Door==door&&r.Map==n.OriginMap)||n.WasFlying&&n.OriginDoor is not null)throw new InvalidDataException("Invalid Escape origin/destination.");
        var map=n.OriginDoor is{} building?data.Rooms.Single(r=>r.Door==building).ExteriorMap:n.OriginMap;
        if(state.GokuShipField is not null)
        {
            if(n.OriginDoor is not(158 or 159)||ShipEscapeDestination(n.OriginDoor.Value)!=n.Destination)
                throw new InvalidDataException("Escape destination differs from the ship return.");
        }
        else if(state.PiccoloField is not null&&state.FieldTravel!.EntryMap!=1||PcFieldTravelRules.Escape(map,state.FieldTravel!)!=n.Destination)
            throw new InvalidDataException("Escape destination differs from retained travel.");
        var returned=n.Phase>=PcFieldEscapePhase.FadeIn;
        var maximum=n.Phase switch{PcFieldEscapePhase.Wait=>31,PcFieldEscapePhase.Depart=>n.SourceRouteFrames?50:46,PcFieldEscapePhase.BeforeReturn=>15,PcFieldEscapePhase.FadeOut or PcFieldEscapePhase.FadeIn=>32,PcFieldEscapePhase.AfterLanding=>7,_=>0};
        var pixels=returned?0:n.Phase==PcFieldEscapePhase.Depart?(n.SourceRouteFrames?Math.Clamp(n.Timer-2,0,47):n.Timer)*6:n.Phase>=PcFieldEscapePhase.BeforeReturn?282:0;
        if(n.Timer<0||n.Timer>maximum||n.DeparturePixels!=pixels||state.Map!=(returned?n.Destination.Map:n.OriginMap)||state.X!=(returned?n.Destination.X:n.OriginX)||state.Y!=(returned?n.Destination.Y:n.OriginY)||state.RoomDoor!=(returned?EscapeDestinationDoor(state):n.OriginDoor)||
            state.Flying!=(returned?n.Phase!=PcFieldEscapePhase.AfterLanding:n.WasFlying)||state.Facing!=(n.DeparturePixels>0||returned?1:n.OriginFacing))throw new InvalidDataException("Invalid Escape continuation.");
        var transitioning=n.Phase is PcFieldEscapePhase.Takeoff or PcFieldEscapePhase.Landing;
        if(transitioning!=(n.Transition is not null)||n.Phase==PcFieldEscapePhase.Takeoff&&n.SkipTakeoff||n.SkipTakeoff!=state.StoryFlags.Contains("quest:32"))throw new InvalidDataException("Invalid Escape flight ownership.");
        if(n.Transition is{} t&&(t.Landing!=(n.Phase==PcFieldEscapePhase.Landing)||t.Stage is not(0 or 1 or 2 or 4 or 5 or 6)||t.Wait is <0 or >15||t.Offset is <0 or >26||t.Pose is <0 or >24))throw new InvalidDataException("Invalid Escape flight transition.");
    }
}
