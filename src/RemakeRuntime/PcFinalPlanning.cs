using System.Text.Json.Serialization;
namespace DbzLotss.RemakeRuntime;

public sealed class PcFinalPlanningData
{
    public byte[][] Pictures {get;set;}=[];
    public PcGokuReturnSegment Entry {get;set;}=new();
    public void Validate()
    {
        if(Pictures is not{Length:>0 and<=36}||Pictures.Any(p=>p.Length!=256*239*4||Enumerable.Range(0,256*239).Any(i=>p[i*4+3]!=255))||
            Entry.Frames is not{Length:36}||Entry.Clock is not{Length:36}||Entry.Counter is not{Length:36}||Entry.Clock.Any(v=>v>1)||Entry.Counter.Any(v=>v>4)||Entry.Frames.Any(i=>(uint)i>=Pictures.Length))throw new InvalidDataException("Invalid final battle planning entrance artwork.");
    }
}
public sealed class PcFinalPlanningState {public int Frame {get;set;}}
public sealed class PcPlanningCursorState {public int HoldTicks {get;set;}}
public sealed partial class PcBattleState
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public PcFinalPlanningState? FinalPlanning {get;set;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public PcPlanningCursorState? PlanningCursor {get;set;}
}
public sealed partial class PcSession
{
    public bool FinalPlanningActive=>State.Battle?.FinalPlanning is not null;
    internal bool PlanningCursorVisible=>State.Battle?.PlanningCursor is not{HoldTicks:>0}&&!FinalPlanningActive;
    internal ushort PlanningCursorClock=>State.Battle?.PlanningCursor is not null?unchecked((ushort)(FrameCounter-2)):FrameCounter;
    public void TickFinalPlanning()
    {
        if(State.Battle?.FinalPlanning is not{} p)throw new InvalidOperationException("No final battle planning entrance.");
        var art=Data.FinalApproach!.Planning!;
        if(p.Frame<36)
        {
            var clock=FieldDrawClock;var counter=FrameCounter;State.Ticks++;
            State.FieldClockOffset=checked((int)(clock+art.Entry.Clock[p.Frame]-State.Ticks));
            var next=art.Entry.Counter[p.Frame] switch{0=>counter,1=>unchecked((ushort)(counter+1)),2=>(ushort)(counter&0xff00),3=>(ushort)((counter&0xff00)|1),_=>(ushort)((counter&0xff00)|2)};
            State.FrameCounterOffset=unchecked((ushort)(next-State.Ticks));
        }
        else TickBattleClock();
        if(++p.Frame==54)
        {
            State.Battle.FinalPlanning=null;
            // Cursor updates only on the next eight-frame poll and its queued
            // upload becomes visible a frame later. New controls are live now.
            State.Battle.PlanningCursor=new(){HoldTicks=((8-(FrameCounter&7))&7)+2};
        }
    }
    internal byte[]? RenderFinalPlanning()
    {
        if(State.Battle?.FinalPlanning is not{Frame:<36} p)return null;
        var art=Data.FinalApproach!.Planning!;return art.Pictures[art.Entry.Frames[p.Frame]].ToArray();
    }
    private static void ValidateFinalPlanning(PcSave s,PcGameData data)
    {
        if(s.Battle?.PlanningCursor is{HoldTicks:<0 or>9})throw new InvalidDataException("Invalid queued planning cursor.");
        if(s.Battle?.FinalPlanning is not{} p)return;
        if(p.Frame is<0 or>=54||data.FinalApproach?.Planning is null||s.Phase!=PcPhase.Battle||s.Story?.FinalFrieza is not{Phase:PcFinalFriezaPhase.Battle,Ending:null}||s.Battle.Encounter!=86||s.Battle.Presentation is not null||s.Battle.Events.Count!=0||s.Battle.ScouterScan is not null||s.Battle.Introduction is not null||s.Battle.PlanningCursor is not null)throw new InvalidDataException("Invalid saved final planning entrance.");
    }
}
