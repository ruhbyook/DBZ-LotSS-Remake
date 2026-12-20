namespace DbzLotss.RemakeRuntime;
public sealed class PcGuruData
{
    public string FlashAtlas { get; set; }="story/guru/flash-atlas";
    public byte[] PoweredIdentities { get; set; }=[];
    public PcFighter? Nail { get; set; }
}
public sealed class PcGuruRoomState { public bool GuruTurned { get; set; } }
public enum PcGuruPhase { EntryDialogue, EnterHouse, LowerFade, Lift, UpperFade, Gift, BeforePower, PowerDialogue, Flash, AfterFlash, Grant, Farewell, Descend, LowerReturnFade, WorldReturnFade, Departure }
public sealed class PcGuruState
{
    public PcGuruPhase Phase { get; set; }
    public int Timer { get; set; }
    public int OriginX { get; set; }
    public int OriginY { get; set; }
    public int LiftY { get; set; }
    public bool GiftGiven { get; set; }
    public bool Granted { get; set; }
    public bool Dende { get; set; }
    public bool Child { get; set; }
    public int Dialogue { get; set; }
}
public sealed partial class PcSession
{
    private bool GuruNeedsTicks=>State.Story?.Guru is{} n&&n.Phase is not(PcGuruPhase.EntryDialogue or PcGuruPhase.Gift or PcGuruPhase.PowerDialogue or PcGuruPhase.Farewell or PcGuruPhase.Departure);
    private void BeginGuruRequest()
    {
        var script=State.PendingFieldScript;State.PendingFieldScript=null;
        var n=new PcGuruState{OriginX=State.X,OriginY=State.Y};State.Story=new(){Stage=PcStoryStage.NamekGuru,Guru=n};
        if(script==44&&State.Map==11&&State.RoomDoor is null)
        {if(QuestFlag(3)){n.Phase=PcGuruPhase.EntryDialogue;GuruMessage(231);}else n.Phase=PcGuruPhase.EnterHouse;}
        else if(script==42&&State.RoomDoor==63){n.Phase=PcGuruPhase.Lift;n.LiftY=State.Y;State.Facing=1;State.GuruRoom??=new();}
        else if(script==43&&State.RoomDoor==50)n.Phase=PcGuruPhase.Descend;
        else if(script==45&&State.RoomDoor==50&&!QuestFlag(2))BeginGuruGift();
        else if(script==81&&State.Map==11&&State.RoomDoor is null&&QuestFlag(2)&&!QuestFlag(27))BeginGuruDeparture();
        else throw new InvalidOperationException("No matching Guru request.");
    }
    private void GuruMessage(int id,int? source=null,string? kind=null,int? target=null)
    {State.Story!.Guru!.Dialogue=id;State.Dialogue=new(){Script=id,SourceValue=source,SourceKind=kind,TargetValue=target};PumpDialogue();}
    private void SetGuruRoom(int door,bool reload=false)
    {
        if(reload)CleanupNamekFieldRecords();
        var room=Data.Rooms.Single(r=>r.Door==door);if(State.RoomDoor is null){RememberRadarOrigin();RememberHealingEntrance(room);}State.Map=room.Map;State.RoomDoor=door;State.X=room.SpawnX;State.Y=room.SpawnY;State.Facing=1;
        State.Flying=false;State.Region=0; State.FieldEncounterInitialized=false;State.EncounterRate=0;State.LastMovedTick=-1;State.NamekField=null;State.GuruRoom=new(){GuruTurned=door==50&&QuestFlag(2)};
    }
    private bool TryGuruFieldEvent()
    {
        if(State.Story is not null||State.Dialogue is not null||State.Flying)return false;
        int? script=State.RoomDoor==63&&State.X is >=120 and <136&&State.Y is >=108 and <120?42:
            State.RoomDoor==50&&!QuestFlag(2)&&State.X is >=120 and <136&&State.Y<122?45:
            State.RoomDoor is null&&State.Map==11&&QuestFlag(2)&&!QuestFlag(27)?81:null;
        return script is int id && AutomaticFieldRequest(id);
    }
    private bool TryGuruTerrain(int direction,int x,int y)
    {
        if(State.RoomDoor!=50||State.Flying)return false;
        var map=Data.Map(State.Map);var points=direction is 2 or 3?new[]{(x+(direction==2?-8:8),y)}:new[]{(x+4,y+(direction==0?4:-4)),(x-4,y+(direction==0?4:-4))};
        if(!points.Any(p=>(uint)p.Item1<map.Width&&(uint)p.Item2<map.Height&&map.TerrainAt(p.Item1,p.Item2)==0x42))return false;
        State.PendingFieldScript=43;StartPendingStory();return true;
    }
    private bool TryGuruExit()
    {
        if(State.RoomDoor==50){State.PendingFieldScript=43;StartPendingStory();return true;}
        if(State.RoomDoor!=63)return false;
        CleanupNamekFieldRecords();
        var room=Data.Rooms.Single(r=>r.Door==63);State.Map=11;State.RoomDoor=null;State.X=room.ReturnX;State.Y=room.ReturnY;State.Flying=false;State.Facing=0;State.Region=0; State.FieldEncounterInitialized=false;State.EncounterRate=0;State.GuruRoom=null;State.CaveProgress=new();
        State.Story=new(){Stage=PcStoryStage.NamekGuru,Guru=new(){Phase=PcGuruPhase.WorldReturnFade,OriginX=State.X,OriginY=State.Y}};return true;
    }
    private void BeginGuruGift()
    {
        var n=State.Story!.Guru!;n.Phase=PcGuruPhase.Gift;
        GuruMessage(232,33,"item");
    }
    private void TickGuru()
    {
        var n=State.Story!.Guru!;State.Ticks++;
        switch(n.Phase)
        {
            case PcGuruPhase.EnterHouse:SetGuruRoom(63);n.Phase=PcGuruPhase.LowerFade;n.Timer=0;break;
            case PcGuruPhase.LowerFade:case PcGuruPhase.LowerReturnFade:if(++n.Timer==33)State.Story=null;break;
            case PcGuruPhase.Lift:
                if(--n.LiftY<4){SetGuruRoom(50,true);n.Phase=PcGuruPhase.UpperFade;n.Timer=0;}break;
            case PcGuruPhase.UpperFade:
                if(++n.Timer==33){n.Timer=0;if(QuestFlag(2))State.Story=null;else BeginGuruGift();}break;
            case PcGuruPhase.BeforePower:if(++n.Timer==32){n.Timer=0;n.Phase=PcGuruPhase.PowerDialogue;GuruMessage(233);}break;
            case PcGuruPhase.Flash:if(++n.Timer==113){n.Timer=0;n.Phase=PcGuruPhase.AfterFlash;}break;
            case PcGuruPhase.AfterFlash:if(++n.Timer==16){n.Timer=0;n.Phase=PcGuruPhase.Grant;}break;
            case PcGuruPhase.Grant:ApplyGuruGrant();break;
            case PcGuruPhase.Descend:SetGuruRoom(63,true);n.Phase=PcGuruPhase.LowerReturnFade;n.Timer=0;break;
            case PcGuruPhase.WorldReturnFade:
                if(++n.Timer==33){n.Timer=0;if(QuestFlag(2)&&!QuestFlag(27))BeginGuruDeparture();else State.Story=null;}break;
            default:throw new InvalidOperationException("No timed Guru phase.");
        }
    }
    private void ContinueGuruDialogue()
    {
        var n=State.Story!.Guru!;n.Dialogue=0;
        switch(n.Phase)
        {
            case PcGuruPhase.EntryDialogue:n.Phase=PcGuruPhase.EnterHouse;break;
            case PcGuruPhase.Gift:n.GiftGiven=true;State.GuruRoom!.GuruTurned=true;n.Phase=PcGuruPhase.BeforePower;n.Timer=0;break;
            case PcGuruPhase.PowerDialogue:n.Phase=PcGuruPhase.Flash;n.Timer=0;break;
            case PcGuruPhase.Farewell:
                if(!QuestFlag(3)){QuestFlag(3,true);PlaceConstructedStoryFighter(Data.Guru.Nail!);}
                State.Story=null;break;
            case PcGuruPhase.Departure:RemoveGuruCompanion(8);QuestFlag(27,true);State.Story=null;break;
            default:throw new InvalidOperationException("Unexpected Guru narration.");
        }
    }
    // The cartridge can leave no active record when Nail was the sole
    // survivor. Keep this terminal field state loadable and use the existing
    // defeat flow instead of leaving an empty, unusable campaign/save.
    private static bool EmptyGuruDeparture(PcSave s)=>s.Phase==PcPhase.Field&&s.Battle is null&&s.Story is null&&
        s.Dialogue is null&&s.Map==11&&s.RoomDoor is null&&s.Party.Count==0&&
        new[]{2,3,27}.All(flag=>s.StoryFlags.Contains("quest:"+flag))&&
        s.StoredParty.Any(p=>p.Curve is >=0 and <=6&&p.Hp==0);
    private void RemoveGuruCompanion(int curve)
    {
        StoreActiveParty();var at=State.Party.FindIndex(p=>p.Curve==curve&&p.Hp>0&&!p.Unavailable);if(at>=0)State.Party.RemoveAt(at);
    }
    private void ApplyGuruGrant()
    {
        var n=State.Story!.Guru!;if(n.Granted||QuestFlag(2))throw new InvalidOperationException("Guru grant already applied.");
        n.Dende=State.Party.Any(p=>p.Curve==11&&p.Hp>0&&!p.Unavailable);n.Child=State.Party.Any(p=>p.Curve==12&&p.Hp>0&&!p.Unavailable);
        QuestFlag(2,true);RemoveGuruCompanion(11);RemoveGuruCompanion(12);
        foreach(var p in State.Party.Where(p=>p.Curve is >=0 and <=10&&p.Curve!=8))
        {
            var previous=p.ToRecord(Data);p.BattleDefense=(byte)previous.DefenseScale;p.BattleFavorite=previous.FavoriteCardStyle;
            if(p.Hp==0)p.Unavailable=true;
            // 03:CFBA scans identities0..10 except Nail. Its form table has
            // only seven entries:indices7/9/10 read adjacent instructions.
            // Keep those existing valid forms instead of reproducing the
            // cartridge's out-of-table identities. Original level caps and
            // grants still apply;fixed Nameks have cap0 and gain no levels.
            if(p.Curve!.Value<Data.Guru.PoweredIdentities.Length)p.Id=Data.Guru.PoweredIdentities[p.Curve.Value];
            GrantScriptedLevels(p,2);
            if(!p.Unavailable&&p.Hp>0){p.BattleDefense=(byte)Data.Actor(p.Id).Defense;p.BattleFavorite=(byte)Data.Actor(p.Id).Favorite;}
        }
        QuestFlag(157,true);var krillin=State.Party.Any(p=>p.Curve==3&&p.Hp>0&&!p.Unavailable);QuestFlag(24,krillin);
        n.Granted=true;n.Phase=PcGuruPhase.Farewell;GuruMessage(krillin?234:309,97,"actor",84);
    }
    private void BeginGuruDeparture()
    {var n=State.Story!.Guru!;n.Phase=PcGuruPhase.Departure;GuruMessage(354,34,"actor",82);}
    private static void ValidateGuru(PcSave s,PcGameData data)
    {
        var n=s.Story!.Guru;if(n is null||!Enum.IsDefined(n.Phase)||s.Phase!=PcPhase.Field||s.Battle is not null||s.Flying||s.PendingFieldScript is not null||s.Story.RemainingTicks!=0||s.Story.Scene is not null||s.Story.Bobo is not null||s.Story.Fairy is not null||s.Story.CaveQuest is not null||s.Story.FieldReturn is not null||s.Story.Cutaway is not null||s.Story.Piccolo is not null||s.Story.Gravity is not null||s.Story.GokuShip is not null||s.Story.Dodoria is not null||s.Story.Cui is not null||s.Story.Child is not null||s.Story.Village is not null||s.Story.Survivors is not null||s.Story.Namek is not null||s.Story.Saiyan is not null||s.Story.Recruitment is not null)throw new InvalidDataException("Invalid Guru owner.");
        var world=n.Phase is PcGuruPhase.EntryDialogue or PcGuruPhase.EnterHouse or PcGuruPhase.WorldReturnFade or PcGuruPhase.Departure;
        var lower=n.Phase is PcGuruPhase.LowerFade or PcGuruPhase.Lift or PcGuruPhase.LowerReturnFade;
        if(world?(s.Map!=11||s.RoomDoor is not null||s.GuruRoom is not null||s.X!=n.OriginX||s.Y!=n.OriginY):s.RoomDoor!=(lower?63:50)||s.Map!=(lower?51:52)||s.GuruRoom is null)throw new InvalidDataException("Invalid Guru room anchor.");
        var limit=n.Phase switch{PcGuruPhase.LowerFade or PcGuruPhase.UpperFade or PcGuruPhase.LowerReturnFade or PcGuruPhase.WorldReturnFade=>33,PcGuruPhase.BeforePower=>32,PcGuruPhase.Flash=>113,PcGuruPhase.AfterFlash=>16,_=>1};
        if(n.Timer<0||n.Timer>=limit||n.Phase==PcGuruPhase.Lift&&(n.LiftY<4||n.LiftY>s.Y)||n.Granted!=(n.Phase==PcGuruPhase.Farewell)||n.Granted&&!s.StoryFlags.Contains("quest:2")||n.GiftGiven!=(n.Phase is PcGuruPhase.BeforePower or PcGuruPhase.PowerDialogue or PcGuruPhase.Flash or PcGuruPhase.AfterFlash or PcGuruPhase.Grant or PcGuruPhase.Farewell))throw new InvalidDataException("Invalid Guru timing/grant stage.");
        var message=n.Phase switch{PcGuruPhase.EntryDialogue=>231,PcGuruPhase.Gift=>232,PcGuruPhase.PowerDialogue=>233,PcGuruPhase.Farewell=>s.StoryFlags.Contains("quest:24")?234:309,PcGuruPhase.Departure=>354,_=>0};
        if(n.Phase==PcGuruPhase.EntryDialogue&&!s.StoryFlags.Contains("quest:3")||n.Phase==PcGuruPhase.Departure&&(!s.StoryFlags.Contains("quest:2")||s.StoryFlags.Contains("quest:27"))||n.Phase is PcGuruPhase.Gift or PcGuruPhase.BeforePower or PcGuruPhase.PowerDialogue or PcGuruPhase.Flash or PcGuruPhase.AfterFlash or PcGuruPhase.Grant&&s.StoryFlags.Contains("quest:2"))throw new InvalidDataException("Invalid Guru quest stage.");
        if(message==0?(s.Dialogue is not null||n.Dialogue!=0):s.Dialogue?.Script!=message||n.Dialogue!=message)throw new InvalidDataException("Invalid Guru narration.");
        if(s.Dialogue is{} d&&(d.WaitTicks!=0||d.Choice is not null||d.UnportedEvent is not null||d.StopBeforeOperation is not null||d.Npc is not null||d.Money!=0||d.LastConditionFlag!=0||d.SourceValue!=(message==232?33:message==354?34:message is 234 or 309?97:(int?)null)||d.SourceKind!=(message==232?"item":message is 234 or 309 or 354?"actor":null)||d.TargetValue!=(message==354?82:message is 234 or 309?84:(int?)null)||d.PendingGift is not null&&(message!=232||d.PendingGift!=33)))throw new InvalidDataException("Invalid Guru dialogue context.");
    }
    private static void ValidateGuruRoom(PcSave s)
    {if(s.GuruRoom is not null&&(s.RoomDoor is not(50 or 63)||s.Map!=(s.RoomDoor==50?52:51)||s.RoomDoor==63&&s.GuruRoom.GuruTurned))throw new InvalidDataException("Orphaned Guru room state.");}
}
