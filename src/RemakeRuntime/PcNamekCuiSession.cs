namespace DbzLotss.RemakeRuntime;

public enum PcNamekCuiPhase { Appearance, Pause, Dialogue, Battle, Vanishing, ContactPause }
public sealed class PcNamekCuiState
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool Contact { get; set; }
    public PcNamekCuiPhase Phase { get; set; }
    public int Timer { get; set; }
    public int OriginX { get; set; }
    public int OriginY { get; set; }
}

public sealed partial class PcSession
{
    private bool CuiNeedsTicks=>State.Story?.Stage==PcStoryStage.NamekCui&&State.Story.Cui?.Phase is PcNamekCuiPhase.Appearance or PcNamekCuiPhase.Pause or PcNamekCuiPhase.Vanishing or PcNamekCuiPhase.ContactPause;
    private void BeginNamekCui()
    {
        if(State.Map!=9||State.RoomDoor is not null||State.Flying||!QuestFlag(0)||!QuestFlag(30)||QuestFlag(29))
            throw new InvalidOperationException("Cui needs the earned Namek field request.");
        State.PendingFieldScript=null;
        State.Story=new(){Stage=PcStoryStage.NamekCui,Cui=new(){OriginX=State.X,OriginY=State.Y}};
    }
    private void TickNamekCui()
    {
        State.Ticks++;var owner=State.Story!.Cui!;
        if(++owner.Timer<(owner.Phase is PcNamekCuiPhase.Pause or PcNamekCuiPhase.ContactPause?24:15))return;
        owner.Timer=0;
        switch(owner.Phase)
        {
            case PcNamekCuiPhase.Appearance:owner.Phase=PcNamekCuiPhase.Pause;break;
            case PcNamekCuiPhase.Pause:owner.Phase=PcNamekCuiPhase.Dialogue;StartMessage(0xCE);break;
            case PcNamekCuiPhase.ContactPause:owner.Phase=PcNamekCuiPhase.Vanishing;break;
            case PcNamekCuiPhase.Vanishing:QuestFlag(29,true);State.Story=null;break;
        }
    }
    private void ContinueNamekCuiDialogue()
    {
        var owner=State.Story!.Cui!;
        if(owner.Phase!=PcNamekCuiPhase.Dialogue)throw new InvalidOperationException("Unexpected Cui dialogue.");
        owner.Phase=PcNamekCuiPhase.Battle;BeginBattleCore(36);
    }
    private void ReturnFromCuiVictory()
    {
        CleanupNamekBattleParty();var owner=State.Story!.Cui!;owner.Timer=0;
        if(owner.Contact)
        {
            // Script17hex sets both bits before its24-tick wait,15-frame
            // resource1B fade and native21 interaction-list rebuild.
            QuestFlag(30,true);QuestFlag(29,true);owner.Phase=PcNamekCuiPhase.ContactPause;
        }
        else owner.Phase=PcNamekCuiPhase.Vanishing;
    }
    private void CleanupNamekBattleParty()
    {
        // Ordinary field cleanup stores removed identities before compacting
        // their physical records. XP and earned level gains have already run.
        foreach(var p in State.Party)
        {
            p.Status=0;p.ActionCursor=0;
            p.BattleDefense=checked((byte)Data.Actor(p.Id).Defense);
            p.BattleFavorite=checked((byte)Data.Actor(p.Id).Favorite);
            if(p.Hp>0&&!p.Unavailable)continue;
            p.Unavailable=true;State.StoredParty.RemoveAll(s=>s.Curve==p.Curve);State.StoredParty.Add(CloneFighter(p));
        }
        State.Party.RemoveAll(p=>p.Hp==0||p.Unavailable);
    }
    private static void ValidateNamekCui(PcSave state)
    {
        var story=state.Story!;var owner=story.Cui;
        if(owner is null||!Enum.IsDefined(owner.Phase)||state.Map!=9||state.RoomDoor is not null||state.Flying||state.PendingFieldScript is not null||
            story.Scene is not null||story.Child is not null||story.Village is not null||story.Survivors is not null||story.Namek is not null||story.Saiyan is not null||story.Recruitment is not null||story.RemainingTicks!=0||
            owner.OriginX!=state.X||owner.OriginY!=state.Y||
            (owner.Contact?
                owner.Phase is not(PcNamekCuiPhase.Battle or PcNamekCuiPhase.ContactPause or PcNamekCuiPhase.Vanishing)||
                (owner.Phase==PcNamekCuiPhase.Battle?state.StoryFlags.Contains("quest:30"):!state.StoryFlags.Contains("quest:30")||!state.StoryFlags.Contains("quest:29")):
                owner.Phase==PcNamekCuiPhase.ContactPause||!state.StoryFlags.Contains("quest:0")||!state.StoryFlags.Contains("quest:30")||state.StoryFlags.Contains("quest:29")))
            throw new InvalidDataException("Invalid Cui story owner.");
        var battle=owner.Phase==PcNamekCuiPhase.Battle;
        if(battle?(state.Phase is not(PcPhase.Battle or PcPhase.Victory or PcPhase.Defeat)||state.Battle is not{Encounter:36} fight||fight.Enemies.Count!=1||fight.Enemies[0].Id!=24):state.Phase!=PcPhase.Field||state.Battle is not null)
            throw new InvalidDataException("Invalid retained Cui battle.");
        var limit=owner.Phase switch{PcNamekCuiPhase.Appearance or PcNamekCuiPhase.Vanishing=>15,PcNamekCuiPhase.Pause or PcNamekCuiPhase.ContactPause=>24,_=>1};
        if(owner.Timer<0||owner.Timer>=limit||(owner.Phase==PcNamekCuiPhase.Dialogue?state.Dialogue?.Script!=0xCE:state.Dialogue is not null))
            throw new InvalidDataException("Invalid Cui timer/dialogue.");
    }
}
