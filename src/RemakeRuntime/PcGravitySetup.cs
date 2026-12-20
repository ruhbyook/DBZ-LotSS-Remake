namespace DbzLotss.RemakeRuntime;

public enum PcGravityPhase { Instructions, Entry, Training, Return, PiccoloMapRequest, NamekReturnRequest }

public sealed class PcGravitySetupState
{
    public PcGravityPhase Phase { get; set; }
    public int Timer { get; set; }
    public int StartDay { get; set; }
    public bool Won { get; set; }
    public PcKingKaiMenu Menu { get; set; }
    public int Setting { get; set; }
    public bool SceneRequested { get; set; }
}

public sealed partial class PcSession
{
    public int GokuTravelDays => Enumerable.Range(0,8).Sum(bit=>QuestFlag(128+bit)?1<<bit:0);
    public int SelectedGravity => ((State.Story?.Gravity?.Setting??0)+1)*10;
    public int GravityEncounter => 91+(State.Story?.Gravity?.Setting??0);
    public bool GravitySceneRequested => State.Story?.Gravity?.SceneRequested==true;

    private void BeginGravitySetup()
    {
        if(State.GokuShipField is null||State.RoomDoor!=158||State.Party.Count!=1||State.Party[0].Curve!=0)
            throw new InvalidOperationException("Gravity training needs Goku at the ship machine.");
        State.PendingFieldScript=null;
        State.Story=new(){Stage=PcStoryStage.NamekGravitySetup,Gravity=new()};
        State.Dialogue=new(){Script=293,Money=10-GokuTravelDays};PumpDialogue();
    }

    public void AdjustGravity(int direction)
    {
        if(direction is not(-1 or 1)||State.Story?.Gravity is not{} n||n.SceneRequested||State.Dialogue is not{Script:293,Choice:45} d)
            throw new InvalidOperationException("Choose a gravity setting first.");
        n.Setting=(n.Setting+direction+10)%10;d.Money=SelectedGravity;
    }

    public void ConfirmGravity()
    {
        if(State.Story?.Gravity is not{} n||n.SceneRequested||State.Dialogue is not{Script:293,Choice:45})
            throw new InvalidOperationException("No gravity setting is awaiting confirmation.");
        State.Dialogue=null;n.SceneRequested=true;n.Phase=PcGravityPhase.Entry;n.StartDay=GokuTravelDays;
    }

    private static void ValidateGravitySetup(PcSave state)
    {
        var n=state.Story!.Gravity;
        if(n is null||!Enum.IsDefined(n.Phase)||!Enum.IsDefined(n.Menu)||n.Setting is <0 or >9||n.StartDay is <0 or >255||state.Party.Count!=1||state.Party[0].Curve!=0||state.Party[0].Level is <1 or >47||state.GokuShipField is null||state.RoomDoor!=158||state.Map!=61||state.Story.GokuShip is not null||state.Story.Dodoria is not null||state.Story.Cui is not null||state.Story.Child is not null||state.Story.Village is not null||state.Story.Survivors is not null||state.Story.Namek is not null||state.Story.Saiyan is not null||state.Story.Recruitment is not null||state.Story.Scene is not null||state.Story.RemainingTicks!=0||state.PendingFieldScript is not null)
            throw new InvalidDataException("Invalid gravity owner.");
        var training=n.Phase==PcGravityPhase.Training;
        if(training!=(state.Battle is not null)||(training?state.Phase is not(PcPhase.Battle or PcPhase.Victory or PcPhase.Defeat):state.Phase!=PcPhase.Field))
            throw new InvalidDataException("Invalid gravity battle ownership.");
        if(n.Phase==PcGravityPhase.Instructions)
        {
            if(n.SceneRequested||state.Dialogue is not{Script:293} d||d.Operation>5||d.Choice is not(null or 45)||d.UnportedEvent is not null||n.Timer!=0||n.Menu!=PcKingKaiMenu.Commands||n.Won)
                throw new InvalidDataException("Invalid gravity instructions.");
        }
        else if(!n.SceneRequested||state.Dialogue is not null||n.Timer<0||n.Phase==PcGravityPhase.Entry&&n.Timer>=66||n.Phase==PcGravityPhase.Training&&n.Timer!=0||n.Phase==PcGravityPhase.Return&&n.Timer>=(n.Won&&((n.StartDay+1)&255)>=(state.StoryFlags.Contains("quest:1")?10:5)?50:44))
            throw new InvalidDataException("Invalid gravity transition.");
        if(training&&(state.Battle!.Encounter!=91+n.Setting||state.Battle.Enemies.Count!=1||state.Battle.Enemies[0].Id!=86+n.Setting||state.Battle.RewardsGranted||n.Won))
            throw new InvalidDataException("Invalid gravity machine encounter.");
        var currentDay=Enumerable.Range(0,8).Sum(bit=>state.StoryFlags.Contains($"quest:{128+bit}")?1<<bit:0);
        if(n.Phase!=PcGravityPhase.Instructions)
        {
            var advanced=n.Won&&(n.Phase is PcGravityPhase.PiccoloMapRequest or PcGravityPhase.NamekReturnRequest||n.Phase==PcGravityPhase.Return&&n.Timer>=39);
            if(currentDay!=(advanced?(n.StartDay+1)&255:n.StartDay)||n.Phase!=PcGravityPhase.Training&&n.Menu!=PcKingKaiMenu.Commands||n.Phase==PcGravityPhase.Entry&&n.Won)
                throw new InvalidDataException("Invalid gravity day/menu state.");
            if(n.Phase is PcGravityPhase.PiccoloMapRequest or PcGravityPhase.NamekReturnRequest)
            {
                if(!n.Won||n.Timer!=0||!state.StoryFlags.Contains("quest:0")||currentDay<(state.StoryFlags.Contains("quest:1")?10:5)||(n.Phase==PcGravityPhase.NamekReturnRequest)!=state.StoryFlags.Contains("quest:1"))
                    throw new InvalidDataException("Invalid gravity story request.");
            }
        }
        if(training&&(state.Phase==PcPhase.Victory!=(state.Battle!.Enemies[0].Hp==0)||state.Phase==PcPhase.Defeat!=(state.Party[0].Hp==0)))
            throw new InvalidDataException("Invalid gravity battle result.");
        if(state.Dialogue is{} dialogue)
        {
            var days=Enumerable.Range(0,8).Sum(bit=>state.StoryFlags.Contains($"quest:{128+bit}")?1<<bit:0);
            if(dialogue.Choice==45&&dialogue.Operation!=5||dialogue.WaitTicks>0&&(dialogue.Operation!=4||dialogue.WaitTicks>97)||dialogue.Money!=(dialogue.Operation>=4?(n.Setting+1)*10:10-days))
                throw new InvalidDataException("Invalid gravity selection or day display.");
        }
    }
}
