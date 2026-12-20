using System.Globalization;

namespace DbzLotss.RemakeRuntime;

public sealed record PcInventoryItem(int Id, byte Attributes)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcPorungaStock? Porunga { get; init; }
}
// A menu draft is deliberately outside saved game state. Saving keeps the
// untouched bag; loading or changing the selected record invalidates this draft.
public sealed class PcInventoryDropChoice
{
    public int Slot { get; }
    public PcInventoryItem Item { get; }
    internal PcSave Owner { get; }
    internal int Count { get; }
    internal PcPhase Phase { get; }
    internal bool Finished { get; set; }
    internal PcInventoryDropChoice(PcSave owner,int slot)
    {Owner=owner;Slot=slot;Item=owner.Inventory[slot];Count=owner.Inventory.Count;Phase=owner.Phase;}
}
public sealed class PcDialogueState
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? ResidentKey { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcFilmCursor? Film { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool FieldMenuContext {get;set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcDialogueReveal? Reveal { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcShopState? Shop { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcShopState? RetainedShop { get; set; }
    public int Script { get; set; }
    public int Operation { get; set; }
    public int Page { get; set; }
    public int? StopBeforeOperation { get; set; }
    public int? Npc { get; set; }
    public int? SourceValue { get; set; }
    public int? TargetValue { get; set; }
    public string? SourceKind { get; set; }
    public byte? GiftAttributes { get; set; }
    public int Money { get; set; }
    public int LastConditionFlag { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcHealerService? Healer { get; set; }
    public int WaitTicks { get; set; }
    public int? PendingGift { get; set; }
    public int? Choice { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int SelectedChoice { get; set; }
    public string? UnportedEvent { get; set; }
}

public sealed partial class PcSession
{
    public bool QuestFlag(int id) => State.StoryFlags.Contains($"quest:{id}");
    private void QuestFlag(int id, bool value)
    { if (value) State.StoryFlags.Add($"quest:{id}"); else State.StoryFlags.Remove($"quest:{id}"); }
    public IReadOnlyList<PcNpcPlacement> VisibleNpcs => State.ModLocation != null ? StoryModNpcs.ToArray() : (NailDoubleNpcsVisible
        ? new[]{Data.Map(34).Npcs.First(n=>n.Type==39) with{X=128,Y=96,HiddenFlag=null}}
        : State.RoomDoor is {} door ? Data.Rooms.Single(r => r.Door == door).Npcs : Data.Map(State.Map).Npcs).Concat(ModuleNpcs).Concat(StoryModNpcs)
        .Where(n => (n.Edit == null || ResidentVisible(n.Edit)) && (n.HiddenFlag is null || DragonBallPickupVisible(n) || n.HiddenFlag==3&&PopoDissolveVisible || (!QuestFlag(n.HiddenFlag.Value)||State.RoomDoor==62&&n.Id==41&&State.CardExchangeRoomOpen||State.RoomDoor==15&&n.Id==21&&State.OolongRoomOpen||State.Map==17&&State.Story?.CopyFrieza is not null||State.Map==15&&n.Id==76&&BoboNpcVisible) || State.Map==11&&n.Id==74&&State.NamekField?.BulmaReturned==true || State.Story?.Stage==PcStoryStage.NamekCaveBall&&n.Type==4)&&!HealedSurvivorCopy(n)&&!(State.NamekField?.RemovedNpcs.Contains(n.Id)??false)&&!(n.Id==92&&State.Story?.Frieza is{Phase:PcFirstFriezaPhase.Blink,BlinkHidden:true,FusionCadence:0})).Select(n=>State.Map==11&&n.Id==74&&State.NamekField?.BulmaReturned==true?n with{Image="story/namek/field-return/bulma/0/0"}:NamekiansConverted&&n.Type==40?n with{Type=39,Image="field/npc/1/11/39/0"}:State.SaiyanField is not null&&State.Map==5&&State.RoomDoor is null&&n.Id==58?n with{Image="field/vegeta-goku/0"}:EarthReadinessNpc(n))
        .Select(n => n.Edit?.Position(n, State.Ticks) ?? n).ToArray();
    public IReadOnlyList<PcWorldObject> VisibleObjects => State.ModLocation != null ? [] : Data.Map(State.Map).Objects.Where(o => o.HouseEdit?.Removed != true).Where(o=>State.SearchObjects?.Removed?.Contains(o.Id)!=true ||
            Data.Search?.Objects.Any(r=>r.Id==o.Id&&r.Preparation==PcSearchPreparation.DamageTrap)==true)
        .Where(o=>!(State.Map==11&&State.Story?.Zarbon?.Return?.FirstObjectRemoved==true&&o.Id==Data.Map(11).Objects[0].Id))
        .Where(o => !(State.Map==11&&State.NamekField?.ReturnedParty==true&&o.Id==Data.Map(11).Objects[0].Id)).Where(o => o.ConsumedFlag is null || !QuestFlag(o.ConsumedFlag.Value) || State.Story?.Search?.Object==o.Id || o.Id is not (0xC3 or 0xC6 or 0xC9 or 0xCC or 0xD0)).Where(o=>!(State.Map==9&&State.RoomDoor is null&&o.Id==216&&NamekShipDestroyed)).Select(SearchObjectAppearance).ToArray();

    private (int X, int Y) InteractionPoint(int direction, int reach = 0) => direction switch
    { 0 => (State.X, State.Y + 4 + reach), 1 => (State.X, State.Y - 8 - reach),
      2 => (State.X - 4 - reach, State.Y), _ => (State.X + 4 + reach, State.Y) };
    private static bool Overlaps(int x, int y, int ox, int oy, int w, int h) =>
        unchecked((ushort)(ox - x + w)) < ((w * 2) & 255) && unchecked((ushort)(oy - y + h)) < ((h * 2) & 255);

    private bool BlockedByWorld(int direction)
    {
        var (x,y) = InteractionPoint(direction);
        var npc = VisibleNpcs.FirstOrDefault(n => IsResident(n) && Overlaps(x,y,n.X,n.Y,n.HalfWidth,n.HalfHeight));
        if (npc is not null)
        {
            RequestNpcContact(npc);
            return true;
        }
        var obj = VisibleObjects.FirstOrDefault(o => Overlaps(x,y,o.X,o.Y,o.HalfWidth,o.HalfHeight));
        if (obj is null) return false;
        // Source03:96xx allows this final movement step before the special ship-room handoff.
        if(State.GokuShipField is not null&&(obj.Type==25&&(direction&1)!=0||obj.Type==26)){gokuShipExitRequested=true;return false;}
        if (obj.Enterable && direction == 1 && Data.Rooms.Any(r => r.Door == obj.Id)) EnterRoom(obj.Id);
        return true;
    }

    private bool RequestNpcContact(PcNpcPlacement npc)
    {
        if (npc.Edit is { Trigger: "contact" } edit) return InvokeResident(edit);
        // 03:9AE8 Talk reaches the same 03:953E contact request as walking,
        // including its interior, FE and quest-bit guards. The native chapter
        // owns the continuation before the NPC's placeholder dialogue opens.
        if(Data.Map(State.Map).Interior||npc.TriggerScript is not{} script||npc.TriggerCondition==0xFE||
            npc.TriggerCondition is{} condition&&QuestFlag(condition))return false;
        State.PendingFieldScript=script;StartPendingStory();return true;
    }

    private bool TryFieldTransition()
    {
        var map = Data.Map(State.Map);
        if(gokuShipExitRequested){gokuShipExitRequested=false;return TryGokuShipRoomExit();}
        if (State.RoomDoor.HasValue)
        {
            if (map.TerrainAt(State.X,State.Y) == 0x10) { ExitRoom(); return true; }
            return false;
        }
        if (State.Flying) return false;
        if (Content.ModStory?.Tunnels is {} routes) return TryTunnel(routes);
        foreach (var warp in map.Warps)
        {
            if (!FieldWarpHit(map.Id,warp)) continue;
            _ = Data.Map(warp.DestinationMap);
            var destination=PcNamekCaveTravel.IsMap(map.Id)?NamekDestinationMap(warp.DestinationMap):warp.DestinationMap;
            ArriveOnField(destination,warp.DestinationX & ~7,warp.DestinationY & ~7);
            return true;
        }
        return false;
    }

    private bool FieldWarpHit(int map, PcWarp warp)
    {
        // Map 2 also has a south-facing 30 record (strict currentY > warpY).
        return PcNamekCaveTravel.IsMap(map) || map == 2 && warp.Direction == 0x30
            ? PcNamekCaveTravel.Hits(warp,State.X,State.Y)
            : map is 2 or 10 or 17
                ? warp.Direction == 0x20 && State.Y <= warp.Y && unchecked((ushort)(warp.X - State.X + 16)) < 32
                : unchecked((ushort)(warp.X - State.X + 8)) < 16 && unchecked((ushort)(warp.Y - State.Y + 8)) < 16;
    }

    private void ArriveOnField(int destination,int x,int y)
    {
        int previous = State.Map;
        RememberRadarWarpOrigin(destination);
        State.SearchObjects=null;
        State.Map = destination; State.X = x; State.Y = y;
        // Ordinary reconstruction00:9256 clears D59 before drawing the
        // destination; the departing direction is not the arrival pose.
        State.Facing = 0;
        CompleteFieldWarp(previous);
        State.Region = 0; State.FieldEncounterInitialized=false; State.EncounterRate = 0; State.NamekField=null; State.CaveBoulder=null; FinishNamekCaveTravel(previous);
        if(previous==17&&State.Map==16&&QuestFlag(10)&&QuestFlag(12))State.PendingFieldScript=52;
    }

    public void EnterRoom(int door)
    {
        if ((FieldFlightActive||RadarActive||CardUtilityActive) || State.Phase != PcPhase.Field || State.RoomDoor is not null || State.Dialogue is not null || State.Flying || State.PendingFieldScript is not null || State.Story is not null)
            throw new InvalidOperationException("Building entry needs walking field control.");
        var obj = Data.Map(State.Map).Objects.FirstOrDefault(o => o.Id == door && o.Enterable);
        if (obj == null) throw new InvalidOperationException("The building is not on this map.");
        if (obj.HouseEdit is {} edit && edit.Door != door) EnterLinkedHouse(edit);
        else EnterCampaignRoom(door);
    }

    private void EnterCampaignRoom(int door)
    {
        var room = Data.Rooms.Single(r => r.Door == door && r.ExteriorMap == State.Map);
        // 03:96FE intercepts the map0B/type05 entrance before ordinary
        // building entry. Retain script2C instead of entering the ordinary interior.
        if(State.Map==11&&door==63){State.PendingFieldScript=44;StartPendingStory();return;}
        RememberRadarOrigin();
        State.SearchObjects=null;
        RememberHealingEntrance(room);
        // Early survivor/return actors rebuild on reload. Late-map guard completion
        // also owns the subsequent chase gate and must survive ordinary venues.
        if(State.Map!=24)State.NamekField=null;
        State.CardExchangeRoomOpen=door==62&&!QuestFlag(21);
        State.OolongRoomOpen=door==15&&!QuestFlag(14);
        State.RoomDoor = door; State.Map = room.Map; State.X = room.SpawnX; State.Y = room.SpawnY;
        State.Region = 0; State.FieldEncounterInitialized=false; State.EncounterRate = 0;
        if (door is 4 or 9 && !QuestFlag(door == 4 ? 3 : 0))
        { State.PendingFieldScript = door == 4 ? 0 : 4; StartPendingStory(); }
    }

    public void ExitRoom()
    {
        if ((RadarActive||CardUtilityActive) || State.Phase != PcPhase.Field || State.RoomDoor is not {} door || State.Dialogue is not null || State.PendingFieldScript is not null || State.Story is not null)
            throw new InvalidOperationException("No ordinary room exit is ready.");
        if(TryGuruExit()||TryGokuShipRoomExit())return;
        var room = Data.Rooms.Single(r => r.Door == door);
        RememberRadarWarpOrigin(room.ExteriorMap);
        State.SearchObjects=null;
        State.Map = room.ExteriorMap; (State.X, State.Y) = ExteriorPosition(room);
        if (State.ModHouse is { Door: int visited } house && visited == door) LeaveHouse(house);
        State.CardExchangeRoomOpen=false;
        State.OolongRoomOpen=false;
        State.RoomDoor = null; State.Region = 0; State.FieldEncounterInitialized=false; State.EncounterRate = 0; State.Flying = false;
    }

    public void Talk()
    {
        if (ContentModuleActive) return;
        TalkCore();RetainFieldDialogueContext();
    }
    private void TalkCore()
    {
        if((FieldFlightActive||RadarActive||CardUtilityActive))throw new InvalidOperationException("An item owns field control.");
        if(TryRejoinVegeta())return;
        if ((RadarActive||CardUtilityActive) || State.Phase != PcPhase.Field || State.Dialogue is not null || State.Flying || State.PendingFieldScript is not null || State.Story is not null)
            throw new InvalidOperationException("Talk needs walking field control.");
        if (State.ModLocation != null) { TalkOnModMap(); return; }
        var map = Data.Map(State.Map); var (px,py) = InteractionPoint(State.Facing);
        var terrain = (uint)px < map.Width && (uint)py < map.Height ? map.TerrainAt(px,py) : 0;
        var point = InteractionPoint(State.Facing, terrain == 0x44 ? 16 : 0);
        var npc = VisibleNpcs.FirstOrDefault(n => IsResident(n) && Overlaps(point.X, point.Y, n.X, n.Y, n.HalfWidth,n.HalfHeight));
        if (npc is null) { StartMessage(0x31); return; }
        if (npc.Edit is { Trigger: not "original" } edit)
        {
            if (edit.Custom) InvokeResident(edit);
            else StartMessage(0x31);
            return;
        }
        if (TryStartModEvent(npc) || TryTalkContentNpc(npc)) return;
        // A visible Oolong remains a resident of this room instance after his
        // exchange flag changes; older in-room saves acquire the owner on Talk.
        if(State.RoomDoor==15&&npc.Id==21)State.OolongRoomOpen=true;
        if(RequestNpcContact(npc))return;
        if(State.Map==22&&npc.Id==92){State.PendingFieldScript=55;StartPendingStory();return;}
        var definition = Data.Npcs.Single(n => n.Id == npc.Id);
        if(definition.Setup=="unported-setup"&&definition.SourceValue==0x9D26&&definition.Id is 15 or 26 or 30){BeginOptionalTraining();return;}
        if(State.RoomDoor==62&&State.Map==49&&definition.Id==41&&definition.SourceValue==0x9D99){BeginCardExchange();return;}
        if (definition.DirectScript is {} direct) { State.PendingFieldScript = direct; StartPendingStory(); return; }
        if (definition.Setup == "unported-setup"&&!(State.Map==9&&definition.Id is 60 or 61&&definition.SourceValue==0x9DBF)) throw new NotSupportedException("This NPC service setup still needs its PC implementation.");
        // 03:9D32 calls03:F021: test active physical roster identity5,
        // not the current body/growth curve (KO and unavailable records fail).
        if (definition.Setup == "launch-presence") QuestFlag(21,
            !State.Party.Any(p => (p.RosterIdentity ?? p.Curve) == 5 && p.ToRecord(Data).SlotFlags >= 0xC0) && QuestFlag(17));
        if (definition.Setup == "launch-inventory" && State.Inventory.Any(i => i.Id == 9)) QuestFlag(13,true);
        if (definition.Setup == "goku-health") QuestFlag(2, State.Party[0].Hp < 14);
        var cursor = 0; var condition = 0;
        for (var i = 0; i < 128; i++)
        {
            var node = definition.Rules[cursor];
            if (npc.Edit?.RuleFlags.TryGetValue(cursor, out int flag) == true) node = node with { Value = flag };
            if (node.Kind == "if-flag") { condition = node.Value; cursor = QuestFlag(node.Value) ? node.IfSet : node.Next; }
            else if (node.Kind == "set-flag") { QuestFlag(node.Value,true); cursor = node.Next; }
            else if (node.Kind == "message")
            {
                if (node.Value == 65535) return;
                State.Dialogue = new() { Script = node.Value, ResidentKey = npc.Edit?.Key, Npc = definition.Id, SourceValue = definition.Setup=="unported-setup"?null:npc.Edit?.Item ?? definition.SourceValue,
                    SourceKind = definition.SourceKind, Money = npc.Edit?.Money ?? definition.Money, LastConditionFlag = condition };
                PumpDialogue(); return;
            }
            else throw new InvalidDataException("Invalid PC NPC condition.");
        }
        throw new InvalidDataException("PC NPC condition cycle.");
    }

    internal void StartMessage(int script)
    { _ = Data.Messages.Single(m => m.Id == script); State.Dialogue = new() { Script = script }; PumpDialogue(); }

    public PcDialoguePage? CurrentDialoguePage
    {
        get
        {
            if(OpeningHoldingPage)return Data.Messages.Single(m=>m.Id==47).Operations[0].Pages![^1];
            return State.Dialogue is{} state?ResolveDialoguePage(Data,state):null;
        }
    }
    private static PcDialoguePage? ResolveDialoguePage(PcGameData Data,PcDialogueState state)
    {
            if(state.Healer is not null)return null;
            var script = Data.Messages.Single(m => m.Id == state.Script);
            if ((uint)state.Operation >= script.Operations.Length) return null;
            var op = script.Operations[state.Operation];
            if (op.Kind != "text" || op.Pages is null || (uint)state.Page >= op.Pages.Length) return null;
            var page = op.Pages[state.Page];
            if (state.ResidentKey is { } key &&
                Data.LocalLines?.TryGetValue((key, state.Script, state.Operation, state.Page), out var text) == true)
                page = page with { Text = text };
            if (state.Script == 27) page = page with { Text = RestoreShopQuotes(page.Text) };
            var source = state.SourceValue is {} value
                ? state.SourceKind == "item" ? Data.Items.Single(i => i.Id == value).Name : Data.ActorTextNames.GetValueOrDefault(value,Data.Actor(value).Name) : "[source]";
            var target=state.TargetValue is {} targetId?Data.ActorTextNames.GetValueOrDefault(targetId,Data.Actor(targetId).Name):"[target]";
            var number = state.Money.ToString(CultureInfo.InvariantCulture);
            return page with { Text = page.Text.Replace("{source}",source).Replace("{target}",target).Replace("{number1}",number)
                .Replace("{number2}",number).Replace("{number3}",number) };
    }

    // Transient feedback only. Never replay a page turn after loading a save.
    private bool dialogueChime;
    public bool TakeDialogueChime()
    {
        bool pending = dialogueChime;
        dialogueChime = false;
        return pending;
    }

    public void AdvanceDialogue()
    {
        if(HumanTrainingActive){ConfirmHumanTrainingDialogue();return;}
        if(OpeningActive&&!CanAdvanceOpening)throw new InvalidOperationException("The opening transition is still running.");
        var state = State.Dialogue ?? throw new InvalidOperationException("No dialogue is active.");
        if (state.WaitTicks > 0 || state.PendingGift is not null || state.Choice is not null || state.Shop is not null || state.UnportedEvent is not null)
            throw new InvalidOperationException("The dialogue is waiting for an explicit service/choice.");
        var op = Data.Messages.Single(m => m.Id == state.Script).Operations[state.Operation];
        if (op.Kind != "text") throw new InvalidOperationException("No text page is waiting.");
        // Training, guard and cutaway sequences have their own confirmation audio.
        if (GuardCinematicAudio is null && CutawayAudio is null) dialogueChime = true;
        state.Reveal=null;
        if (state.Page + 1 == op.Pages!.Length && (CurrentModStep?.Yes != null || Responses.Length>0))
        {
            state.Choice = 7;
            return;
        }
        var lastPage=state.Page+1>=op.Pages!.Length;state.Page++;
        if (lastPage) { state.Page = 0; state.Operation++; }
        AdvanceOpeningCaptionPage();
        if(TryOpeningDialogue(state,lastPage))return;
        if(TrySuspendGokuShipDialogue(state))return;
        if(TrySuspendNamekDialogue(state,lastPage))return;
        PumpDialogue();
    }

    public void TickDialogue()
    {
        if (State.Dialogue is not {} state || state.WaitTicks == 0) return;
        State.Ticks++;
        if(state.Healer is not null){TickHealerService(state);return;}
        if (--state.WaitTicks == 0) PumpDialogue();
    }

    private void PumpDialogue()
    {
        for (var count = 0; count < 128; count++)
        {
            var state = State.Dialogue; if (state is null) return;
            if (state.WaitTicks > 0 || state.PendingGift.HasValue || state.Choice.HasValue || state.Shop is not null || state.UnportedEvent is not null) return;
            var script = Data.Messages.Single(m => m.Id == state.Script);
            if (state.Operation == script.Operations.Length || state.Operation == state.StopBeforeOperation)
            {
                var retain=state.FieldMenuContext;State.Dialogue=null;
                if (ContinueModDialogue(state.Script)) return;
                ContinueStoryAfterDialogue();
                if(retain)RetainFieldDialogueContext();return;
            }
            var op = script.Operations[state.Operation];
            if (op.Kind == "text" && SkipShopGreeting()) continue;
            if (op.Kind == "text")
            { if (op.Pages!.Length > 0) { if(!OpeningActive)state.Reveal??=new();return; } state.Operation++; continue; }
            if (op.Kind != "event") { state.UnportedEvent = $"message operation {op.Value}"; return; }
            switch (op.Value)
            {
                case 6 or 7 or 42 or 43 or 44 or 49 when State.Story?.Stage==PcStoryStage.OptionalTraining:
                    if(!OptionalTrainingEvent(op.Value))throw new InvalidOperationException("Unexpected optional-training service.");
                    if(State.Dialogue is null||State.Dialogue!=state)return;break;
                case 39 or 40 or 41:
                    if(!HandleSearchEvent(op.Value)){state.UnportedEvent=$"message event {op.Value}";return;}
                    if(State.Dialogue is null)return;break;
                case 5:if(!OpenSearchedObject()){state.UnportedEvent="Search object context";return;}state.Operation++;break;
                case 8:state.Operation++;break; // Original balance HUD;no game-state grant.
                case 9:if(!BeginShop())state.UnportedEvent="Merchant context";return;
                case 51 when State.Story?.Frieza?.Phase==PcFirstFriezaPhase.Caption:
                    // Caption134's original display-return callback. The named
                    // PC chapter owns the following fade and script38 reset.
                    state.Operation++;break;
                case 48:
                    if(State.Story?.CaveQuest?.Script is not(>=33 and <=39)){state.UnportedEvent="Crank sound context";return;}
                    // Original01:DB81 queues sound92,then continues the text.
                    state.Operation++;break;
                case 12:
                    if (state.SourceValue is not {} item || state.SourceKind != "item")
                    { state.UnportedEvent = "gift context"; return; }
                    _ = Data.Items.Single(i => i.Id == item);
                    if (State.Inventory.Count == 24) { state.PendingGift = item; BeginFullBagGift(); return; }
                    State.Inventory.Add(new(item,state.GiftAttributes??Data.Items.Single(i => i.Id == item).Attributes)); state.Operation++; break;
                case 21 or 22:
                    // 01:D812/D81B call D824: remove only the first matching
                    // food09/N.Frog20, compact stock, then continue the receipt.
                    // A missing cost still continues in the original handler.
                    var consumed=State.Inventory.FindIndex(i=>i.Id==(op.Value==21?9:32));
                    if(consumed>=0)State.Inventory.RemoveAt(consumed);
                    state.Operation++;break;
                case 20:
                    State.Zeni = Math.Min((State.Zeni + state.Money) & 65535,999); state.Operation++; break;
                case 13:BeginHealerService(state);return;
                case 14:
                    if(State.Story?.Fairy is{} fairy){if(!fairy.Healing||fairy.Healed)throw new InvalidOperationException("Unexpected fairy recovery.");fairy.Healed=true;}
                    RestoreAvailableParty();
                    state.Operation++; state.WaitTicks = 96; return;
                case 28 or 29 when State.Story?.Search is{CrankPrompt:true}&&state.Script is 227 or 228:
                    state.Choice=op.Value;return;
                case 27 when State.Story?.Stage==PcStoryStage.NamekHealingTank&&state.Script==212:
                    state.Choice=27;return;
                case 26:
                    if(State.Map!=9||State.RoomDoor is not null||state.Script!=0xD1){state.UnportedEvent="Namek reminder context";return;}
                    State.Dialogue=null;return;
                case 47:
                    if(State.Story?.TrainingReturn is not{Phase:PcTrainingReturnPhase.Dialogue}||state.Script!=341){state.UnportedEvent="Final gravity narration context";return;}
                    state.Operation++;state.WaitTicks=97;return;
                case 46:
                    if(State.Story?.Stage!=PcStoryStage.NamekGravitySetup||state.Script!=293){state.UnportedEvent="Gravity day display context";return;}
                    state.Operation++;state.Money=SelectedGravity;state.WaitTicks=97;return;
                case 45:
                    if(State.Story?.Stage!=PcStoryStage.NamekGravitySetup||state.Script!=293){state.UnportedEvent="Gravity choice context";return;}
                    state.Choice=45;return;
                case 37:
                    if(State.GokuShipField is null||State.RoomDoor!=159||state.Script!=291){state.UnportedEvent="Ship food context";return;}
                    state.Choice=37;return;
                case 34 when State.Story?.Chase is{Phase:PcNamekChasePhase.Escape}&&state.Script==274:
                    state.Operation++;break;
                case 32 when State.Story?.Guards is{Phase:PcNamekGuardPhase.Transformation}&&state.Script==276:
                case 33 when State.Story?.Guards is{Phase:PcNamekGuardPhase.RunnerEscape}&&state.Script==277:
                    state.Operation++;break;
                case 30:
                    if(State.Map!=24||State.RoomDoor is not null||State.Story is not null||state.Npc is not(95 or 96)){state.UnportedEvent="Namekian fusion request context";return;}
                    State.Dialogue=null;State.PendingFieldScript=60;StartPendingStory();return;
                case 31:
                    if(State.Story?.NamekFusion is not{Phase:PcNamekFusionPhase.DendeOffer}||state.Script!=267){state.UnportedEvent="Dende fusion choice context";return;}
                    state.Choice=31;return;
                case 25:
                    if(State.Story?.Stage!=PcStoryStage.NamekSurvivors||state.Script!=0xC2){state.UnportedEvent="Namek survivor offer context";return;}
                    state.Choice=25;return;
                case 4 or 11: state.Choice = op.Value; return;
                case 0 or 2: State.Dialogue = null; return;
                case 36:
                    if (State.Story?.Stage != PcStoryStage.KingKaiDeparture) { state.UnportedEvent = "Kaio-Ken context"; return; }
                    State.Party.Single(p => p.Curve == 0).Id = 0x39; state.Operation++; break;
                case 50:
                    if(State.Story?.Saiyan?.Phase!=PcSaiyanPhase.VegetaDeparture||State.Story.Scene?.Step!=3||state.Script!=0x4E)
                    {state.UnportedEvent="Moon-card departure context";return;}
                    ContinueIntoVegetaPod(state);return;
                case 15: state.UnportedEvent = "Raditz battle display continuation"; return;
                case 17:
                    State.PendingFieldScript = (state.Script - 0x66) & 255; State.Dialogue = null; StartPendingStory(); return;
                case 19: State.PendingFieldScript = 4; State.Dialogue = null; StartPendingStory(); return;
                case 23 or 24: State.PendingFieldScript = op.Value == 23 ? 0x14 : 0x15; State.Dialogue = null; StartPendingStory(); return;
                default: state.UnportedEvent = $"message event {op.Value}"; return;
            }
        }
        throw new InvalidDataException("PC dialogue operation cycle.");
    }

    public void ChooseDialogue(int selection)
    {
        var state = State.Dialogue ?? throw new InvalidOperationException("No dialogue choice is active.");
        if(state.Choice==7 && State.ModEvent is {} m && Responses.Length>0 && (uint)selection<Responses.Length)
        {
            State.Dialogue=null;
            NextModStep(m,Responses[selection].To);
            return;
        }
        if (selection is < 0 or > 1 || state.Choice is not {} kind) throw new ArgumentException("Select a current dialogue choice.");
        state.SelectedChoice = 0;
        if (kind == 7 && State.ModEvent is {} progress && CurrentModStep is { Yes: {} yes, No: {} no })
        {
            State.Dialogue = null;
            NextModStep(progress, selection == 0 ? yes : no);
            return;
        }
        if(State.Story?.Stage==PcStoryStage.OptionalTraining&&kind is 6 or 7 or 42){ChooseOptionalTrainingDialogue(selection);return;}
        if(kind==37)
        {
            if(State.GokuShipField is null||State.RoomDoor!=159||state.Script!=291||state.Operation!=1)throw new InvalidOperationException("No ship food service is active.");
            if(selection==1){state.Choice=null;state.Operation++;PumpDialogue();return;}
            // 01:D98D -> D701/D718 heals present records,then requests script44/message124.
            state.Choice=null;BeginHealerService(state,gokuShipFood:true);return;
        }
        if(kind is 28 or 29){ChooseCrankPrompt(selection);return;}
        if(kind==27){ChooseHealingTank(selection);return;}
        if(kind==31){ChooseDendeFusion(selection);return;}
        if(kind==25){ChooseNamekOffer(selection);return;}
        if (kind == 11) { StartMessage(selection == 0 ? 0x1C : 0x1B); return; }
        if (kind != 4) throw new InvalidOperationException("Unported dialogue choice.");
        if(selection==1){State.Dialogue=null;ContinueStoryAfterDialogue();return;}
        if (selection == 0 && state.LastConditionFlag != 0) QuestFlag(state.LastConditionFlag,true);
        state.Choice = null; state.Operation++; PumpDialogue();
    }

    // Ordinary Drop (01:8BA5) checks only attribute04. The forced-gift
    // exclusions below belong to a different menu and must not be reused.
    public bool CanDropInventoryItem(int slot)=>(CanOpenFieldItems||CanOpenBattleItems)&&
        (uint)slot<State.Inventory.Count&&(State.Inventory[slot].Attributes&4)==0;
    public PcInventoryDropChoice PrepareInventoryDrop(int slot)
    {
        if(!CanDropInventoryItem(slot))throw new ArgumentException("Choose a card that can be dropped.",nameof(slot));
        return new(State,slot);
    }
    public bool CanConfirmInventoryDrop(PcInventoryDropChoice choice)=>!choice.Finished&&
        ReferenceEquals(choice.Owner,State)&&choice.Phase==State.Phase&&choice.Count==State.Inventory.Count&&
        CanDropInventoryItem(choice.Slot)&&ReferenceEquals(State.Inventory[choice.Slot],choice.Item);
    public bool ConfirmInventoryDrop(PcInventoryDropChoice choice,bool yes)
    {
        ArgumentNullException.ThrowIfNull(choice);
        if(!yes){choice.Finished=true;return false;}
        if(!CanConfirmInventoryDrop(choice))throw new InvalidOperationException("Choose the card again before dropping it.");
        // 01:8E45 calls C5F4/C639 only after Yes. Removing the selected whole
        // entry keeps duplicate identities and each remaining card's metadata.
        State.Inventory.RemoveAt(choice.Slot);choice.Finished=true;return true;
    }
    public static bool CanDiscard(PcInventoryItem item) => item.Id is not (0x16 or 0x17 or 0x18 or 0x1A) &&
        item.Id is not (>=0x21 and <0x28) && (item.Attributes & 4) == 0;

    public bool CanDeclinePendingGift => State.Dialogue is { PendingGift: {} gift } dialogue &&
        CanDiscard(new PcInventoryItem(gift, dialogue.GiftAttributes ?? Data.Items.Single(i => i.Id == gift).Attributes));

    public void DeclinePendingGift()
    {
        if (!CanDeclinePendingGift) throw new InvalidOperationException("This gift needs an inventory replacement.");
        var dialogue = State.Dialogue!;
        // Optional rewards can be thrown away without discarding an existing card.
        // Keep the completed search/story operation so declining cannot repeat its reward.
        State.GiftMenu=null; dialogue.PendingGift = null; dialogue.Operation++; PumpDialogue();
    }

    public void ReplaceForGift(int slot)
    {
        var dialogue = State.Dialogue ?? throw new InvalidOperationException("No gift is active.");
        if (dialogue.PendingGift is not {} item || (uint)slot >= State.Inventory.Count || !CanDiscard(State.Inventory[slot]))
            throw new ArgumentException("Choose a discardable card for the pending gift.");
        State.Inventory.RemoveAt(slot); State.Inventory.Add(new(item,dialogue.GiftAttributes??Data.Items.Single(i => i.Id == item).Attributes));
        State.GiftMenu=null; dialogue.PendingGift = null; dialogue.Operation++; PumpDialogue();
    }

    private static void ValidateWorldSave(PcGameData data, PcSave state)
    {
        if (state.WorldPlayerGroup is <0 or >=24 || state.Facing is <0 or >3 || state.Inventory.Count >24 || state.Zeni is <0 or >999)
            throw new InvalidDataException("Invalid PC field resources.");
        ValidateTrainingAllowance(state);ValidateTextSpeed(data,state);ValidateHealerService(data,state);
        if(state.OolongRoomOpen&&state.RoomDoor!=15)throw new InvalidDataException("Orphaned Oolong room resident.");
        if(state.CardExchangeRoomOpen&&state.RoomDoor!=62)throw new InvalidDataException("Orphaned card-exchange room resident.");
        if (state.RoomDoor is {} door && (!data.Rooms.Any(r => r.Door == door && r.Map == state.Map) || state.Flying&&!EscapeRoomFlight(state)))
            throw new InvalidDataException("Invalid PC room state.");
        for(var inventorySlot=0;inventorySlot<state.Inventory.Count;inventorySlot++)
        {
            var item=state.Inventory[inventorySlot];
            if (!data.Items.Any(i => i.Id == item.Id)) throw new InvalidDataException("Unknown inventory item.");
            // E30E can retain an exhausted Porunga record during its48-frame
            // tail. ValidateHandChange has already authenticated its exact
            // original stock, debit boundary and single selected slot.
            if(!ExhaustedHandChangeStock(state,inventorySlot,item))PcPorungaStock.Validate(item);
        }
        if (state.Dialogue is {} dialogue)
        {
            if(dialogue.TargetValue is {} target)
            {
                var fieldReturn=state.Story?.FieldReturn?.Phase==PcNamekFieldReturnPhase.Farewell;
                var guru=state.Story?.Stage==PcStoryStage.NamekGuru&&state.Story.Guru is{} n&&
                    (n.Phase==PcGuruPhase.Farewell&&dialogue.Script is 234 or 309&&target==84||
                     n.Phase==PcGuruPhase.Departure&&dialogue.Script==354&&target==82);
                if((!fieldReturn&&!guru)||!data.Actors.Any(a=>a.Id==target))throw new InvalidDataException("Invalid dialogue target fragment.");
            }
            var script = data.Messages.SingleOrDefault(m => m.Id == dialogue.Script) ?? throw new InvalidDataException("Unknown saved dialogue.");
            if (dialogue.Operation <0 || dialogue.Operation >script.Operations.Length || dialogue.Page <0 || (dialogue.WaitTicks<0||dialogue.WaitTicks>((dialogue.Script==293&&state.Story?.Stage==PcStoryStage.NamekGravitySetup||dialogue.Script==341&&state.Story?.Stage==PcStoryStage.NamekTrainingReturn)?97:96)) ||
                dialogue.Operation <script.Operations.Length && (script.Operations[dialogue.Operation].Kind != "text" && dialogue.Page != 0 || script.Operations[dialogue.Operation].Pages is {} pages && dialogue.Page >=pages.Length))
                throw new InvalidDataException("Invalid PC dialogue cursor.");
            if (dialogue.StopBeforeOperation is {} end && (!(state.Story?.Stage==PcStoryStage.EarthReturn&&dialogue.Script==0x56&&end==1||state.Story?.Dende is{Phase:PcDendePhase.Gift}&&dialogue.Script==94&&end==2) || dialogue.Operation>=end))
                throw new InvalidDataException("Invalid partial cinematic dialogue.");
            if (dialogue.PendingGift is {} gift && (StateItemMissing(gift) || state.Inventory.Count !=24)) throw new InvalidDataException("Invalid pending gift.");
            bool StateItemMissing(int id) => !data.Items.Any(i => i.Id == id);
        }
    }
}
