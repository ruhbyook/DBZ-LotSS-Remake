using DbzLotss.RemakeCore.Battle;
namespace DbzLotss.RemakeRuntime;

public enum PcKiExercisePhase { Instructions,Charging,Reward,Cost,Refused }
public sealed class PcKiExercise
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcNativeKiTraining? Native { get; set; }
    public PcKiExercisePhase Phase { get; set; }
    public int Actor { get; set; }
    public int Identity { get; set; }
    public int Roster { get; set; }
    public int InitialKi { get; set; }
    public int InitialMaxKi { get; set; }
    public int Allowance { get; set; }
    public int Page { get; set; }
    public int Ticks { get; set; }
    public byte Meter { get; set; }
    public bool HeldA { get; set; }
    public bool HeldB { get; set; }
    public bool HeldX { get; set; }
    public bool HeldY { get; set; }
}
public static class PcKiTrainingRules
{
    public static bool Eligible(BattleRecord p)=>(p.SlotFlags&64)!=0&&p.OriginalRosterIndex<8;
    public static bool Admitted(int current,int maximum)=>current>=(maximum>>1);
    public static int Tier(byte meter)=>meter<9?0:meter<21?1:meter<35?2:meter<49?3:4;
    public static int Gain(byte meter)=>new[]{0,1,2,3,5}[Tier(meter)];
    public static int Cost(int maximum,byte meter)=>maximum*(Tier(meter)+1)*10/100;
    public static int GrownMaximum(int maximum,byte meter)=>(maximum+Gain(meter))&65535;
}
public sealed partial class PcSession
{
    public bool InKiExercise=>State.Story?.OptionalTraining?.Phase==PcOptionalTrainingPhase.KiExercise;
    public bool KiExerciseNeedsTicks=>State.Phase==PcPhase.Field&&State.Story?.OptionalTraining?.KiExercise?.Phase==PcKiExercisePhase.Charging;
    public bool CanChooseKiActor(int index)=>State.Story?.OptionalTraining?.Phase==PcOptionalTrainingPhase.KiSelection&&(uint)index<State.Party.Count&&PcKiTrainingRules.Eligible(State.Party[index].ToRecord(Data));
    public void ChooseKiActor(int index)
    {
        if(!CanChooseKiActor(index))throw new InvalidOperationException("Choose a living base-roster character for Ki training.");
        if(State.TrainingAllowance!.Remaining==0)throw new InvalidOperationException("No training sessions remain.");
        var p=State.Party[index];var n=State.Story!.OptionalTraining!;StoreActiveParty();
        n.KiExercise=new(){Actor=index,Identity=p.Id,Roster=p.ToRecord(Data).OriginalRosterIndex,InitialKi=p.Ki,InitialMaxKi=p.MaxKi,Allowance=State.TrainingAllowance.Remaining,
            Phase=PcKiTrainingRules.Admitted(p.Ki,p.MaxKi)?PcKiExercisePhase.Instructions:PcKiExercisePhase.Refused};
        n.MenuCursor=null;n.Phase=PcOptionalTrainingPhase.KiExercise;
    }
    // Source05:CC25 tests new A/B (or X/Y) edges. Multiple buttons on one
    // source tick count once; holding does not auto-repeat. Meter wraps as byte.
    public void TickKiTraining(bool heldA=false,bool heldB=false,bool heldX=false,bool heldY=false)
    {
        if(NativeKiTrainingActive&&!applyingNativeKiMechanics)
            throw new InvalidOperationException("The native Ki exercise owns its current input.");
        if(!KiExerciseNeedsTicks)throw new InvalidOperationException("No active Ki training meter.");
        var k=State.Story!.OptionalTraining!.KiExercise!;
        if(heldA&&!k.HeldA||heldB&&!k.HeldB||heldX&&!k.HeldX||heldY&&!k.HeldY)k.Meter=unchecked((byte)(k.Meter+1));
        k.HeldA=heldA;k.HeldB=heldB;k.HeldX=heldX;k.HeldY=heldY;k.Ticks++;State.Ticks=checked(State.Ticks+1);
        if(k.Ticks==300)k.Phase=PcKiExercisePhase.Reward;
    }
    public void ConfirmKiTraining(bool heldA=false,bool heldB=false,bool heldX=false,bool heldY=false)
    {
        var k=State.Story?.OptionalTraining?.KiExercise??throw new InvalidOperationException("No Ki exercise to acknowledge.");
        if(k.Native is not null&&!applyingNativeKiMechanics)
            throw new InvalidOperationException("The native Ki exercise owns its current input.");
        switch(k.Phase)
        {
            case PcKiExercisePhase.Instructions:
                if(++k.Page==5){k.Page=0;k.HeldA=heldA;k.HeldB=heldB;k.HeldX=heldX;k.HeldY=heldY;k.Phase=PcKiExercisePhase.Charging;}return;
            case PcKiExercisePhase.Reward:
                // Original messageBD displays growth before messageCA charges
                // current Ki. Max-Ki growth and pool debit occur after both.
                State.Party[k.Actor].Ki-=PcKiTrainingRules.Cost(k.InitialMaxKi,k.Meter);k.Phase=PcKiExercisePhase.Cost;return;
            case PcKiExercisePhase.Cost:
                State.Party[k.Actor].MaxKi=PcKiTrainingRules.GrownMaximum(k.InitialMaxKi,k.Meter);State.TrainingAllowance!.Remaining--;FinishKiExercise();return;
            case PcKiExercisePhase.Refused:FinishKiExercise();return;
            default:throw new InvalidOperationException("The Ki meter still owns input.");
        }
    }
    private void FinishKiExercise()
    {
        // The original native57 stores the roster, temporarily selects one
        // actor, then scene00 reconstructs its ready order. Reuse field cleanup
        // for KO storage/status/item availability without healing or XP.
        StoreActiveParty();CleanEscapeFieldRecords();BountyRoomSpawn();EndCourse();
    }
    private static void ValidateKiExercise(PcGameData data,PcSave s,PcKiExercise k)
    {
        if(!Enum.IsDefined(k.Phase)||(uint)k.Actor>=s.Party.Count||s.Dialogue is not null||s.Phase!=PcPhase.Field||s.Battle is not null||k.InitialKi is <0 or >65535||k.InitialMaxKi is <0 or >65535||k.Allowance<1||k.Allowance>PcOptionalTrainingRules.Allowance(s.TrainingAllowance!.Map)||s.TrainingAllowance.Remaining!=k.Allowance||k.Page<0||k.Page>(k.Phase==PcKiExercisePhase.Instructions?4:0)||k.Ticks is <0 or >300||k.Meter>Math.Min(k.Ticks,255))throw new InvalidDataException("Invalid saved Ki exercise.");
        var p=s.Party[k.Actor];var admitted=PcKiTrainingRules.Admitted(k.InitialKi,k.InitialMaxKi);
        if(p.Id!=k.Identity||p.ToRecord(data).OriginalRosterIndex!=k.Roster||!PcKiTrainingRules.Eligible(p.ToRecord(data))||p.MaxKi!=k.InitialMaxKi||p.Ki!=k.InitialKi-(k.Phase==PcKiExercisePhase.Cost?PcKiTrainingRules.Cost(k.InitialMaxKi,k.Meter):0)||admitted==(k.Phase==PcKiExercisePhase.Refused))throw new InvalidDataException("Invalid Ki actor or result receipt.");
        if(k.Phase is PcKiExercisePhase.Instructions or PcKiExercisePhase.Refused?(k.Ticks!=0||k.Meter!=0||k.HeldA||k.HeldB||k.HeldX||k.HeldY):k.Phase==PcKiExercisePhase.Charging?k.Ticks>=300:k.Ticks!=300)throw new InvalidDataException("Invalid Ki exercise cursor.");
    }
}
