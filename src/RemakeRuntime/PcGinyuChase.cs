namespace DbzLotss.RemakeRuntime;

public sealed class PcGinyuChaseState
{
    public bool LandingRequested { get; set; }
    public int InitialFacing { get; set; }
    public int ArrivalFrame { get; set; }
    public int Speaker { get; set; }
    public PcFlightTransition? Landing { get; set; }
}

public static class PcGinyuChaseRules
{
    // Resolved field resource22 fade curve,05:C273. Every bit plane uses
    // the same column mask,so removed palette indices become transparent.
    private static readonly byte[] masks=[255,85,255,85,170,85,170,85,0,85,0,85,0,17,0,17];
    public static byte FadeMask(int frame)=>frame is >=0 and <15?masks[14-frame]:frame==15?(byte)255:throw new ArgumentOutOfRangeException(nameof(frame));
    public static bool ColumnVisible(int frame,int sourceX)=>(FadeMask(frame)&(1<<(7-(sourceX&7))))!=0;
    // Jeice's top tile is centered four pixels into the16-pixel composite.
    // Source masking occurs before OAM assembly,so that tile needs its own
    // column origin. The remaining Jeice/Burter tiles align to eight pixels.
    public static bool ColumnVisible(int frame,int sourceX,int sourceY,int npcType)
        =>ColumnVisible(frame,sourceX-(npcType==36&&sourceY<8?4:0));
}

public sealed partial class PcSession
{
    private static bool GinyuChasePrelude(PcGinyuDuoPhase phase)=>phase is PcGinyuDuoPhase.ChaseLanding or PcGinyuDuoPhase.ChaseArrival or PcGinyuDuoPhase.ChaseDialogue;
    private void BeginGinyuChase()
    {
        if(State.PendingFieldScript!=49||State.Map!=16||State.RoomDoor is not null||QuestFlag(27)||QuestFlag(31)||QuestFlag(33)||!QuestFlag(10)||!QuestFlag(14))throw new InvalidOperationException("No Ginyu boundary chase is ready.");
        var n=new PcGinyuDuoState{OriginX=State.X,OriginY=State.Y,Chase=new(){LandingRequested=QuestFlag(9),InitialFacing=State.Facing}};
        State.PendingFieldScript=null;State.LastMovedTick=-1;State.Story=new(){Stage=PcStoryStage.NamekGinyuDuo,GinyuDuo=n};
        // Script31 tests quest9,not the current movement flag. A remembered
        // flight request still runs native0A even when already on foot.
        if(n.Chase.LandingRequested){n.Phase=PcGinyuDuoPhase.ChaseLanding;n.Chase.Landing=new(){Landing=true,Pose=Data.StandingPoses[State.Facing]};}
        else PrepareGinyuChaseArrival();
    }
    private void PrepareGinyuChaseArrival()
    {
        var n=State.Story!.GinyuDuo!;var chase=n.Chase!;
        State.Flying=false;State.Facing=1;chase.Landing=null;chase.Speaker=QuestFlag(28)?46:43;chase.ArrivalFrame=0;n.Phase=PcGinyuDuoPhase.ChaseArrival;
        // Native28 places the first pair at player X-8/X+8,Y-24. Native69
        // retains those positions. Presentation derives them from this owner.
        // Opcode06/80 is a sound request,not a screen fade. Resource22's
        // actual15-tick sprite dissolve precedes message00EF.
    }
    private void TickGinyuChase()
    {
        var n=State.Story!.GinyuDuo!;var chase=n.Chase!;State.Ticks++;
        if(n.Phase==PcGinyuDuoPhase.ChaseLanding)
        {if(chase.Landing!.Advance(Data,State.Facing,(int)(State.Ticks-1)))PrepareGinyuChaseArrival();return;}
        if(n.Phase!=PcGinyuDuoPhase.ChaseArrival)throw new InvalidOperationException("No timed Ginyu chase phase.");
        if(++chase.ArrivalFrame!=15)return;
        n.Phase=PcGinyuDuoPhase.ChaseDialogue;StartMessage(239);State.Dialogue!.SourceValue=chase.Speaker;State.Dialogue.SourceKind="actor";
    }
    private void ContinueGinyuChaseDialogue()
    {
        if(State.Story?.GinyuDuo is not{Phase:PcGinyuDuoPhase.ChaseDialogue,Chase:not null})throw new InvalidOperationException("No Ginyu chase conversation.");
        // Script31 falls through into script30 after its two extra pages.
        BeginGinyuDuoEncounter();
    }
    private static void ValidateGinyuChase(PcSave s,PcGinyuDuoState n)
    {
        var chase=n.Chase;if(chase is null){if(GinyuChasePrelude(n.Phase))throw new InvalidDataException("Missing Ginyu chase owner.");return;}
        if(chase.InitialFacing is <0 or >3||chase.LandingRequested!=s.StoryFlags.Contains("quest:9"))throw new InvalidDataException("Invalid Ginyu chase entry.");
        if(n.Phase==PcGinyuDuoPhase.ChaseLanding)
        {
            if(!chase.LandingRequested||chase.Landing is not{Landing:true} l||l.Stage is not(0 or 1 or 2 or 4 or 5 or 6)||l.Offset is <0 or >24||l.Wait is <0 or >16||chase.ArrivalFrame!=0||chase.Speaker!=0||s.Facing!=chase.InitialFacing)throw new InvalidDataException("Invalid Ginyu chase landing.");
        }
        else if(chase.Landing is not null||chase.Speaker is not(43 or 46)||chase.ArrivalFrame<0||chase.ArrivalFrame>(n.Phase==PcGinyuDuoPhase.ChaseArrival?14:15)||n.Phase!=PcGinyuDuoPhase.ChaseArrival&&chase.ArrivalFrame!=15||GinyuChasePrelude(n.Phase)&&chase.Speaker!=(s.StoryFlags.Contains("quest:28")?46:43))throw new InvalidDataException("Invalid Ginyu chase arrival.");
    }
}
