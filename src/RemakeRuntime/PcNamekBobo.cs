using System.Text.Json.Serialization;

namespace DbzLotss.RemakeRuntime;
public enum PcNamekBoboPhase { Battle, Vanishing, RestoreGraphics, Returning }
public sealed class PcNamekBoboState
{
    public PcNamekBoboPhase Phase { get; set; }
    public int Timer { get; set; }
    public int OriginX { get; set; }
    public int OriginY { get; set; }
    public int Facing { get; set; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public int? ReturnFrame { get; set; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public PcNativeResultPlayback? ExitCaption { get; set; }
}
public sealed partial class PcSession
{
    private bool BoboNeedsTicks=>State.Story?.Bobo?.Phase==PcNamekBoboPhase.Returning;
    private bool BoboNpcVisible=>State.Story?.Bobo is{Phase:PcNamekBoboPhase.Returning,ReturnFrame:<263};
    internal int? BoboFadeFrame=>State.Story?.Bobo is{Phase:PcNamekBoboPhase.Returning,ReturnFrame:>=221 and <263} n?(n.ReturnFrame.Value-221)/3:null;
    private void RetainBoboExitCaption(PcNativeResultPlayback? caption)
    {if(State.Story?.Bobo is{} n&&caption is not null)n.ExitCaption=caption;}
    private void BeginNamekBobo()
    {
        if(State.Map!=15||State.RoomDoor is not null||State.Flying||State.PendingFieldScript!=40||QuestFlag(30))throw new InvalidOperationException("No western guard encounter request.");
        State.PendingFieldScript=null;
        State.Story=new(){Stage=PcStoryStage.NamekBobo,Bobo=new(){OriginX=State.X,OriginY=State.Y,Facing=State.Facing}};
        // Script28 begins with native12 and encounter6C,without introductory
        // dialogue. The ordinary card battle owns HP,Ki,XP and defeat.
        BeginBattleCore(108);
    }
    private void ReturnFromBoboVictory()
    {
        CleanupNamekFieldRecords();State.LastMovedTick=-1;
        var n=State.Story!.Bobo!;n.Phase=PcNamekBoboPhase.Returning;n.ReturnFrame=0;n.Timer=0;
    }
    private void TickNamekBobo()
    {
        var n=State.Story!.Bobo!;var next=n.ReturnFrame!.Value+1;
        // Script28: native12 rebuilds the field with interrupts stopped,
        // then8F/0F each hold15 auxiliary steps for three video frames.
        var advance=next<=33||next is >=181 and <=217||next is >=263 and <=265||next>=311||
            next is >=218 and <=262&&(next-220)%3==0||next is >=266 and <=310&&(next-268)%3==0;
        if(advance)State.Ticks++;
        if(next==77)
        {
            var counter=FrameCounter;
            // Display clocks retain the observed two logical ticks of OBJ
            // preparation. Reset original004F low; preserve independent0051.
            var reset=((State.Ticks+2)&~255L)-2;if(reset<0)reset+=65536;
            State.Ticks=reset;State.FrameCounterOffset=unchecked((ushort)(counter-State.Ticks));
        }
        n.ReturnFrame=next;
        if(next==216)QuestFlag(30,true);
        if(next==312)State.Story=null;
    }
    private static void RepairBoboReturn(PcSave state)
    {
        if(state.Story?.Bobo is not{ReturnFrame:null,Phase:PcNamekBoboPhase.Vanishing or PcNamekBoboPhase.RestoreGraphics} n||n.Timer is <0 or >=15)return;
        n.ReturnFrame=n.Phase==PcNamekBoboPhase.Vanishing?221+Math.Max(0,n.Timer-1)*3:266+n.Timer*3;
        n.Timer=0;n.Phase=PcNamekBoboPhase.Returning;
    }
    private static void ValidateBoboExitCaption(PcContent content,PcSave state)
    {
        if(state.Story?.Bobo?.ExitCaption is not{} caption)return;
        _=content.ResolveNativeBattleGraphics(caption.Current.ModuleSha256);
        _=caption.Current.Graphics();
    }
    private static void ValidateNamekBobo(PcSave s)
    {
        var story=s.Story!;var n=story.Bobo;
        if(n is null||!Enum.IsDefined(n.Phase)||s.Map!=15||s.RoomDoor is not null||s.Flying||s.PendingFieldScript is not null||s.Dialogue is not null||s.X!=n.OriginX||s.Y!=n.OriginY||s.Facing!=n.Facing||story.RemainingTicks!=0||story.Scene is not null||story.Fairy is not null||story.CaveQuest is not null||story.FieldReturn is not null||story.Cutaway is not null||story.Piccolo is not null||story.Gravity is not null||story.GokuShip is not null||story.Dodoria is not null||story.Cui is not null||story.Child is not null||story.Village is not null||story.Survivors is not null||story.Namek is not null||story.Saiyan is not null||story.Recruitment is not null)throw new InvalidDataException("Invalid western guard owner/anchor.");
        var battle=n.Phase==PcNamekBoboPhase.Battle;
        if(battle?(s.Phase is not(PcPhase.Battle or PcPhase.Victory or PcPhase.Defeat)||s.Battle is not{Encounter:108} b||b.Enemies.Count!=1||b.Enemies[0].Id!=29||s.StoryFlags.Contains("quest:30")):s.Phase!=PcPhase.Field||s.Battle is not null||s.StoryFlags.Contains("quest:30")!=(n.ReturnFrame>=216))throw new InvalidDataException("Invalid western guard result/encounter.");
        if(n.Timer!=0||(battle?(n.ReturnFrame is not null||n.ExitCaption is not null):n.Phase!=PcNamekBoboPhase.Returning||n.ReturnFrame is null or <0 or >=312))
            throw new InvalidDataException("Invalid western guard return clock.");
        if(n.ExitCaption is{} caption)
        {if(caption.Current is null||caption.Steps<0)throw new InvalidDataException("Invalid western guard caption.");_=caption.Current.Graphics();}
    }
}
