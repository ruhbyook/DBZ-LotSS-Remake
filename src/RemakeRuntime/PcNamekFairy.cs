namespace DbzLotss.RemakeRuntime;
public enum PcNamekFairyPhase { Appearance, BeforeGreeting, Greeting, Instructions, Solved, BeforeOpening, Reload, Closing, Pause, Vanishing }
public sealed class PcNamekFairyState
{
    public bool Healing { get; set; }
    public PcNamekFairyPhase Phase { get; set; }
    public int Timer { get; set; }
    public bool Healed { get; set; }
    public bool Opened { get; set; }
    public int AnchorX { get; set; }
    public int AnchorY { get; set; }
    public int AnchorFacing { get; set; }
}
public sealed partial class PcSession
{
    private bool FairyNeedsTicks=>State.Story?.Fairy is{}&&State.Dialogue?.WaitTicks is not >0;
    private void BeginNamekFairy()
    {
        if(State.Map!=12||State.RoomDoor is not null||State.Flying||State.PendingFieldScript is not(31 or 32))throw new InvalidOperationException("No cave fairy request.");
        var healing=State.PendingFieldScript==31;State.PendingFieldScript=null;
        State.Story=new(){Stage=PcStoryStage.NamekFairy,Fairy=new(){Healing=healing,AnchorX=State.X,AnchorY=State.Y,AnchorFacing=State.Facing}};
        if(healing)QuestFlag(16,true);
    }
    private void TickNamekFairy()
    {
        var n=State.Story!.Fairy!;State.Ticks++;
        switch(n.Phase)
        {
            case PcNamekFairyPhase.Appearance:if(++n.Timer==15){n.Timer=0;n.Phase=PcNamekFairyPhase.BeforeGreeting;}break;
            case PcNamekFairyPhase.BeforeGreeting:if(++n.Timer==64){n.Timer=0;n.Phase=PcNamekFairyPhase.Greeting;StartMessage(n.Healing?219:220);}break;
            case PcNamekFairyPhase.Greeting:case PcNamekFairyPhase.Instructions:case PcNamekFairyPhase.Solved:case PcNamekFairyPhase.Closing:break;
            case PcNamekFairyPhase.BeforeOpening:
                if(++n.Timer==64){n.Timer=0;QuestFlag(159,true);n.Opened=true;n.Phase=PcNamekFairyPhase.Reload;}break;
            case PcNamekFairyPhase.Reload:
                // Native1C retains current position/camera;native07 rebuilds
                // the field. EC12 then selects physical1A after flag159.
                ReloadNamekFairyField();
                n.Phase=PcNamekFairyPhase.Closing;StartMessage(223);break;
            case PcNamekFairyPhase.Pause:if(++n.Timer==16){n.Timer=0;n.Phase=PcNamekFairyPhase.Vanishing;}break;
            case PcNamekFairyPhase.Vanishing:if(++n.Timer==15)State.Story=null;break;
            default:throw new InvalidOperationException("No fairy phase.");
        }
    }
    private void ContinueNamekFairyDialogue()
    {
        var n=State.Story!.Fairy!;
        if(n.Phase==PcNamekFairyPhase.Greeting&&!n.Healing)
        {n.Phase=QuestFlag(4)?PcNamekFairyPhase.Solved:PcNamekFairyPhase.Instructions;StartMessage(QuestFlag(4)?222:221);}
        else if(n.Phase==PcNamekFairyPhase.Solved){n.Phase=PcNamekFairyPhase.BeforeOpening;n.Timer=0;}
        else if(n.Phase is PcNamekFairyPhase.Greeting or PcNamekFairyPhase.Instructions or PcNamekFairyPhase.Closing){n.Phase=PcNamekFairyPhase.Pause;n.Timer=0;}
        else throw new InvalidOperationException("Unexpected fairy narration.");
    }
    private void ReloadNamekFairyField()
    {
        CleanupNamekFieldRecords();
        State.SearchObjects=null;State.Map=26;State.Region=0; State.FieldEncounterInitialized=false;State.EncounterRate=0;State.NamekField=null;State.LastMovedTick=-1;
    }
    private void CleanupNamekFieldRecords()
    {
        // Scene00 calls06:E837/03:EF29 before restoring the exact1AA/1AC
        // position. It clears temporary record state,not earned HP/Ki/XP/BP.
        foreach(var p in State.Party)
        {
            if(p.Hp>0&&!p.Unavailable)
            {p.BattleDefense=null;p.BattleFavorite=null;if(p.Curve==7&&p.Level<17)p.Level=17;}
            if(p.BodyFlags is{} bodyFlags)
            {p.Unavailable|=(bodyFlags&0xC0)==0x80;p.BodyFlags=(byte)(bodyFlags&0xC0);}
            p.BattleRage=null;p.Status=0;p.ActionCursor=0;p.PowerCard=null;p.Kaioken=null;p.BattlePowerBackup=null;
            if(p.Id==58)p.Id=57;
        }
        foreach(var p in State.Party.Where(p=>p.Curve is not null&&(p.Hp==0||p.Unavailable)))
        {State.StoredParty.RemoveAll(old=>old.Curve==p.Curve);State.StoredParty.Add(CloneFighter(p));}
        State.Party.RemoveAll(p=>p.Id==74||p.Curve is not null&&(p.Hp==0||p.Unavailable));
        State.Inventory=State.Inventory.Select(item=>
        {var attributes=Data.Items.Single(i=>i.Id==item.Id).Attributes;return item with{Attributes=(byte)(attributes|((attributes&0xC0)==0x80?1:0))};}).ToList();
    }
    private void RestoreAvailableParty()
    {
        // 01:D718 copies only HP/Ki words for present C0 records. It does
        // not revive unavailable records,clear status or grant Saiyan growth.
        foreach(var fighter in State.Party.Where(p=>(p.ToRecord(Data).SlotFlags&0xC0)==0xC0)){fighter.Hp=fighter.MaxHp;fighter.Ki=fighter.MaxKi;}
    }
    private static void ValidateNamekFairy(PcSave s,PcGameData data)
    {
        var story=s.Story!;var n=story.Fairy;
        if(n is null||!Enum.IsDefined(n.Phase)||s.Phase!=PcPhase.Field||s.Battle is not null||s.Flying||s.RoomDoor is not null||s.PendingFieldScript is not null||story.RemainingTicks!=0||story.Scene is not null||story.CaveQuest is not null||story.FieldReturn is not null||story.Cutaway is not null||story.Piccolo is not null||story.Gravity is not null||story.GokuShip is not null||story.Dodoria is not null||story.Cui is not null||story.Child is not null||story.Village is not null||story.Survivors is not null||story.Namek is not null||story.Saiyan is not null||story.Recruitment is not null||n.AnchorX!=s.X||n.AnchorY!=s.Y||n.AnchorFacing!=s.Facing||s.Map!=(n.Opened&&n.Phase!=PcNamekFairyPhase.Reload?26:12))throw new InvalidDataException("Invalid fairy owner/field anchor.");
        var solvedPhase=n.Phase is PcNamekFairyPhase.Solved or PcNamekFairyPhase.BeforeOpening or PcNamekFairyPhase.Reload or PcNamekFairyPhase.Closing;
        if(n.Healing?(!s.StoryFlags.Contains("quest:16")||n.Opened||n.Phase is PcNamekFairyPhase.Instructions or PcNamekFairyPhase.Solved or PcNamekFairyPhase.BeforeOpening or PcNamekFairyPhase.Reload or PcNamekFairyPhase.Closing):n.Healed||n.Opened&&!s.StoryFlags.Contains("quest:159")||solvedPhase&&!s.StoryFlags.Contains("quest:4"))throw new InvalidDataException("Invalid fairy quest branch.");
        var limit=n.Phase is PcNamekFairyPhase.Appearance or PcNamekFairyPhase.Vanishing?15:n.Phase is PcNamekFairyPhase.BeforeGreeting or PcNamekFairyPhase.BeforeOpening?64:n.Phase==PcNamekFairyPhase.Pause?16:1;
        var requiresOpen=n.Phase is PcNamekFairyPhase.Reload or PcNamekFairyPhase.Closing;
        var mayBeOpen=requiresOpen||n.Phase is PcNamekFairyPhase.Pause or PcNamekFairyPhase.Vanishing;
        if(n.Timer<0||n.Timer>=limit||requiresOpen&&!n.Opened||!mayBeOpen&&n.Opened)throw new InvalidDataException("Invalid fairy timer/opening stage.");
        var message=n.Phase switch{PcNamekFairyPhase.Greeting=>n.Healing?219:220,PcNamekFairyPhase.Instructions=>221,PcNamekFairyPhase.Solved=>222,PcNamekFairyPhase.Closing=>223,_=>-1};
        if(message<0?s.Dialogue is not null:s.Dialogue?.Script!=message)throw new InvalidDataException("Invalid fairy narration.");
        if(s.Dialogue is{} d)
        {
            var ops=data.Messages.Single(m=>m.Id==message).Operations;
            if(d.Choice is not null||d.PendingGift is not null||d.SourceValue is not null||d.SourceKind is not null||d.TargetValue is not null||d.Npc is not null||d.GiftAttributes is not null||d.Money!=0||d.LastConditionFlag!=0||d.StopBeforeOperation is not null||d.UnportedEvent is not null||d.Operation>ops.Length||d.WaitTicks>0&&(!n.Healing||d.Operation!=ops.Length||d.WaitTicks>96||!n.Healed)||d.WaitTicks==0&&(d.Operation==ops.Length||ops[d.Operation].Kind!="text"))throw new InvalidDataException("Invalid fairy dialogue service/cursor.");
        }
        if(n.Healing&&(n.Healed!=(n.Phase is PcNamekFairyPhase.Pause or PcNamekFairyPhase.Vanishing||s.Dialogue?.WaitTicks>0)))throw new InvalidDataException("Invalid fairy recovery stage.");
    }
}
