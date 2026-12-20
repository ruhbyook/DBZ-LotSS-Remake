using System.Text.Json.Serialization;

namespace DbzLotss.RemakeRuntime;

public enum PcNailDoublePhase { Introduction, Battle, Thanks, Departure, Closing }
public sealed class PcNailDoubleState
{
    public PcNailDoublePhase Phase { get; set; }
    public int X { get; set; }
    public int Y { get; set; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public int? ExitFrame { get; set; }
}
public static class PcNailDoubleRules
{
    // Upper half of05:C273: outgoing15-frame field bit-plane masks.
    private static readonly byte[] masks=[0,17,0,17,0,85,0,85,170,85,170,85,255,85,255,85];
    public static byte FadeMask(int frame)=>frame is >=0 and <15?masks[14-frame]:throw new ArgumentOutOfRangeException(nameof(frame));
    public static bool ColumnVisible(int frame,int x)=>(FadeMask(frame)&(1<<(7-(x&7))))!=0;
}
public sealed partial class PcSession
{
    internal bool NailDoubleNpcsVisible=>State.Map==34&&State.Story?.NailDouble is{} n&&
        (n.Phase==PcNailDoublePhase.Thanks||n.Phase is PcNailDoublePhase.Closing or PcNailDoublePhase.Departure&&n.ExitFrame<91);
    internal int? NailDoubleFadeFrame=>State.Story?.NailDouble is{Phase:PcNailDoublePhase.Departure,ExitFrame:>=49 and <91} n?(n.ExitFrame.Value-49)/3:null;
    private bool NailDoubleBattleActive=>State.Story?.NailDouble?.Phase==PcNailDoublePhase.Battle&&State.Battle is not null;
    private bool NailDoubleNeedsTicks=>State.Story?.NailDouble?.Phase is PcNailDoublePhase.Closing or PcNailDoublePhase.Departure;
    private bool TryNailDoubleFieldEvent()
    {
        // 03:F583, outdoor map34. Y is read in eight-bit mode.
        if(State.Map!=34||State.RoomDoor is not null||State.Flying||QuestFlag(3)||(State.Y&255)>=200)return false;
        return AutomaticFieldRequest(41);
    }
    private void BeginNailDouble()
    {
        State.PendingFieldScript=null;
        State.Story=new(){Stage=PcStoryStage.NailDouble,NailDouble=new(){X=State.X,Y=State.Y}};
        StartMessage(229);
    }
    private void ContinueNailDoubleDialogue()
    {
        var owner=State.Story!.NailDouble!;
        if(owner.Phase==PcNailDoublePhase.Introduction)
        {
            // 06:D7FB constructs identity8/request36;03:CBC8 stores current
            // records and moves identity12 to the end of the ready order.
            PlaceConstructedStoryFighter(Data.Guru.Nail!);
            StoreActiveParty();
            State.Party=State.Party.Where(p=>p.ToRecord(Data).SlotFlags>=0xC0)
                .OrderBy(p=>(p.RosterIdentity??p.Curve)==12?1:0).ToList();
            QuestFlag(3,true);owner.Phase=PcNailDoublePhase.Battle;
            BeginBattleCore(109);
        }
        else if(owner.Phase==PcNailDoublePhase.Thanks)
        {owner.Phase=PcNailDoublePhase.Closing;owner.ExitFrame=0;State.Story.RemainingTicks=112;}
        else throw new InvalidOperationException("No Nail-double dialogue continuation.");
    }
    private void ReturnFromNailDoubleVictory()
    {
        CleanupOrdinaryVictory();
        // Source scene3 rebuilds the chamber around its centred return anchor.
        var owner=State.Story!.NailDouble!;
        owner.X=State.X=128;owner.Y=State.Y=128;
        State.Facing=1;State.LastMovedTick=-1;
        owner.Phase=PcNailDoublePhase.Thanks;
        StartMessage(230);
    }
    private void TickNailDouble()
    {
        var owner=State.Story!.NailDouble!;
        var next=owner.ExitFrame!.Value+1;
        // Original script29: caption clear, wait32, auxiliary24/8F, wait16.
        // The auxiliary holds each mask for three video frames, advancing
        // $004F/$0051 once. Script dispatch and window removal also take time.
        if(next<46||next>90||(next-45)%3==0)State.Ticks++;
        owner.ExitFrame=next;
        if(next==11)owner.Phase=PcNailDoublePhase.Departure;
        if(--State.Story.RemainingTicks==0)State.Story=null;
    }
    private static void RepairNailDoubleReturn(PcSave state)
    {
        if(state.Map!=34||state.RoomDoor is not null||state.Phase!=PcPhase.Field||state.Battle is not null||
            state.Story?.NailDouble is not{Phase:PcNailDoublePhase.Thanks or PcNailDoublePhase.Departure or PcNailDoublePhase.Closing} n)return;
        if(state.X==n.X&&state.Y==n.Y&&(state.X!=128||state.Y!=128))
        {
            n.X=state.X=128;n.Y=state.Y=128;
            state.Facing=1;state.LastMovedTick=-1;
        }
        // Earlier saves counted only32+15+16 logical updates. Resume at the
        // equivalent visual stage; never replay the caption, battle or reward.
        if(n.Phase==PcNailDoublePhase.Departure&&n.ExitFrame is null&&state.Story.RemainingTicks is >=1 and <=63)
        {
            var elapsed=63-state.Story.RemainingTicks;
            n.ExitFrame=elapsed<32?11+elapsed:elapsed<47?49+(elapsed-32)*3:91+elapsed-47;
            state.Story.RemainingTicks=112-n.ExitFrame.Value;
        }
    }
    private static void ValidateNailDouble(PcSave state)
    {
        var story=state.Story!;var owner=story.NailDouble;
        if(owner is null||!Enum.IsDefined(owner.Phase)||state.Map!=34||state.RoomDoor is not null||state.Flying||state.PendingFieldScript is not null||state.X!=owner.X||state.Y!=owner.Y||
            typeof(PcStoryState).GetProperties().Any(p=>p.Name is not(nameof(PcStoryState.NailDouble) or nameof(PcStoryState.Stage) or nameof(PcStoryState.RemainingTicks))&&p.GetValue(story) is not null))
            throw new InvalidDataException("Invalid Nail-double story owner.");
        var battle=owner.Phase==PcNailDoublePhase.Battle;
        if(battle?(state.Phase is not(PcPhase.Battle or PcPhase.Victory or PcPhase.Defeat)||state.Battle?.Encounter!=109):state.Phase!=PcPhase.Field||state.Battle is not null)
            throw new InvalidDataException("Invalid Nail-double battle continuation.");
        var script=owner.Phase==PcNailDoublePhase.Introduction?229:owner.Phase==PcNailDoublePhase.Thanks?230:-1;
        if(script>=0?state.Dialogue?.Script!=script:state.Dialogue is not null)
            throw new InvalidDataException("Invalid Nail-double dialogue.");
        if(state.StoryFlags.Contains("quest:3")!=(owner.Phase!=PcNailDoublePhase.Introduction)||
            (owner.Phase is PcNailDoublePhase.Closing or PcNailDoublePhase.Departure
                ?owner.ExitFrame is null||owner.ExitFrame<0||owner.ExitFrame>=112||story.RemainingTicks!=112-owner.ExitFrame||
                    (owner.Phase==PcNailDoublePhase.Closing?owner.ExitFrame>=11:owner.ExitFrame<11)
                :story.RemainingTicks!=0||owner.ExitFrame is not null))
            throw new InvalidDataException("Invalid Nail-double completion state.");
    }
}
