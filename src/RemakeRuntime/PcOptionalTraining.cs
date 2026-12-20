using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Power;
namespace DbzLotss.RemakeRuntime;

public sealed class PcTrainingAllowance
{
    public int Map { get; set; }
    public int Remaining { get; set; }
}
public enum PcOptionalTrainingPhase { Offer,Root,FeeIntroduction,FeeConfirmation,ReserveRefusal,Battle,Continue,Cashout,Leaving,Unavailable,KiSelection,KiExercise }
public sealed class PcOptionalTraining
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? Trainer { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcTrainingAllowance? PreviousAllowance { get; set; }
    public PcOptionalTrainingPhase Phase { get; set; }
    public int Door { get; set; }
    public int Npc { get; set; }
    public int X { get; set; }
    public int Y { get; set; }
    public int Facing { get; set; }
    public int Fee { get; set; }
    public int Wave { get; set; }
    public int AdmissionRemaining { get; set; }
    public int Encounter { get; set; }=-1;
    public int Roll { get; set; }
    public int Selection { get; set; }
    public bool ChoosingCards { get; set; }
    public bool Information { get; set; }
    public bool AutomaticCashout { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int KiSelection { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcOptionalTrainingMenuCursor? MenuCursor { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcKiExercise? KiExercise { get; set; }
}
public static class PcOptionalTrainingRules
{
    private static readonly byte[] allowances=[10,0,0,0,0,10,0,0,0,9,0,10,0,0,0,0,12,0,0,0,0,0,12,0,15,0,0,0,0,0,0,0];
    private static readonly int[] doors=[8,17,27,31,34,52,54,71,73,110,111,128];
    public static IReadOnlyList<int> Venues { get; }=Array.AsReadOnly(new[]{8,17,27,31,34,52,54,71,73,90,92,110,111,128,129,146,147});
    private static readonly byte[] encounters=[0,10,10,4,4,9,13,25,4,13,13,25,17,17,15,16,30,30,19,19,42,42,34,32,30,40,31,31,34,41,41,43,30,19,42,42,31,34,34,33,31,31,33,33,41,41,43,43,31,34,33,41,43,44,49,49,54,55,55,62,64,65,66,66,54,50,59,63,63,65,67,67,43,49,51,53,60,48,102,101,43,45,45,47,47,103,101,102,76,76,74,74,71,71,70,72,75,75,73,73,68,68,70,69];
    public static int Allowance(int map)=>(uint)map<32?allowances[map]:throw new ArgumentOutOfRangeException(nameof(map));
    public static int Fee(IEnumerable<BattleRecord> rows)
    {var level=rows.Where(p=>p.SlotFlags>=192).Select(p=>(int)p.Level).DefaultIfEmpty(0).Max();return level<11?10:level<21?20:level<31?30:level<41?40:50;}
    public static int Encounter(int door,int roll)
    {if(!Venues.Contains(door)||(uint)roll>7)throw new ArgumentOutOfRangeException(nameof(door));var at=Array.IndexOf(doors,door);return encounters[(at<0?12:at)*8+roll];}
    // 05:A136 resolves the interior's parent through06:F98D, then the
    // chapter predicate at05:A15F. Training mode40 does not bypass it.
    public static bool Defeated(int exteriorMap,IReadOnlyList<BattleRecord> players)
    {
        var none=players.All(p=>(p.SlotFlags&0xC0)!=0xC0||p.CurrentHp==0);
        bool Down(int kind)
        {var p=players.FirstOrDefault(p=>p.SlotFlags>=128&&(CardBattlePower.GetOriginalCardAttribute(p.CardId)&127)==kind);return p is null?none:(p.SlotFlags&64)==0||p.CurrentHp==0;}
        return exteriorMap switch
        {
            0=>Down(0)||Down(1),5 or 16=>Down(0)||Down(9),
            8 or 9 or 10 or 11 or 12 or 13 or 15 or 17 or 26 or 27=>Down(9),
            20 or 21=>Down(0),22=>Down(9)||Down(1),23=>Down(1),
            24=>PcNamekGuardRules.Defeated(players),25=>Down(0)&&Down(9),
            _=>throw new ArgumentOutOfRangeException(nameof(exteriorMap))
        };
    }
    public static int Payout(int wave,int fee)=>wave*fee/2+fee;
}
public sealed partial class PcSession
{
    public bool InBountyCourse=>State.Story?.OptionalTraining?.Phase==PcOptionalTrainingPhase.Battle;
    private bool CanRunBounty=>InBountyCourse&&State.Phase==PcPhase.Battle&&State.Dialogue is null&&State.Battle is{ScouterScan:null} b&&b.EventCursor==b.Events.Count;
    public bool OptionalTrainingMenuActive=>State.Story?.OptionalTraining is{} n&&
        (State.Phase==PcPhase.Field&&n.Phase is PcOptionalTrainingPhase.Root or PcOptionalTrainingPhase.KiSelection or PcOptionalTrainingPhase.KiExercise||CanRunBounty&&(!n.ChoosingCards||n.Information));
    private void BeginOptionalTraining()
    {
        var room=Data.Rooms.Single(r=>r.Door==State.RoomDoor);
        if(!PcOptionalTrainingRules.Venues.Contains(room.Door))throw new InvalidOperationException("No optional training venue.");
        // Older independent versions could not enter either course. First use
        // can seed their unspent pool. Maps23/25 are later field variants
        // reached without scene-six initialization from chapters22/24.
        var map=room.ExteriorMap switch{23=>22,25=>24,_=>room.ExteriorMap};
        State.TrainingAllowance??=new(){Map=map,Remaining=PcOptionalTrainingRules.Allowance(map)};
        State.Story=new(){Stage=PcStoryStage.OptionalTraining,OptionalTraining=new(){Door=room.Door,Npc=room.Npcs.Single(n=>n.Id is 15 or 26 or 30).Id,X=State.X,Y=State.Y,Facing=State.Facing}};
        StartMessage(29);
    }
    private bool OptionalTrainingEvent(int id)
    {
        var n=State.Story!.OptionalTraining!;var d=State.Dialogue!;
        switch(id)
        {
            case 44:
                if(n.Phase!=PcOptionalTrainingPhase.Offer||d.Script!=29)return false;
                if(State.TrainingAllowance!.Remaining==0){n.Phase=PcOptionalTrainingPhase.Unavailable;StartMessage(334);}else d.Operation++;return true;
            case 6:if(n.Phase!=PcOptionalTrainingPhase.Offer||d.Script!=29)return false;d.Choice=6;return true;
            case 7:
                if(n.Phase!=PcOptionalTrainingPhase.FeeIntroduction||d.Script!=65)return false;
                if(State.Zeni<n.Fee*2){n.Phase=PcOptionalTrainingPhase.ReserveRefusal;d.Operation++;}
                else{n.Phase=PcOptionalTrainingPhase.FeeConfirmation;StartMessage(66);State.Dialogue!.Choice=7;}
                return true;
            case 42:if(n.Phase!=PcOptionalTrainingPhase.Continue||d.Script!=331)return false;d.Choice=42;return true;
            case 43:if(n.Phase!=PcOptionalTrainingPhase.Cashout||d.Script!=331)return false;d.Operation++;return true;
            case 49:if(n.Phase!=PcOptionalTrainingPhase.Cashout||d.Script!=332)return false;d.Operation++;return true;
            default:return false;
        }
    }
    private void ContinueOptionalTrainingDialogue()
    {
        var n=State.Story!.OptionalTraining!;
        if(n.Phase is PcOptionalTrainingPhase.Leaving or PcOptionalTrainingPhase.Unavailable or PcOptionalTrainingPhase.ReserveRefusal or PcOptionalTrainingPhase.Cashout){EndCourse();return;}
        throw new InvalidOperationException("Unexpected optional training dialogue return.");
    }
    private void ChooseOptionalTrainingDialogue(int choice)
    {
        var n=State.Story!.OptionalTraining!;var d=State.Dialogue!;
        if(d.Choice==6&&n.Phase==PcOptionalTrainingPhase.Offer)
        {if(choice==0){State.Dialogue=null;n.Phase=PcOptionalTrainingPhase.Root;ResetOptionalTrainingMenuCursor();}else{n.Phase=PcOptionalTrainingPhase.Leaving;d.Choice=null;d.Operation++;PumpDialogue();}return;}
        if(d.Choice==7&&n.Phase==PcOptionalTrainingPhase.FeeConfirmation)
        {
            if(choice==1){n.Phase=PcOptionalTrainingPhase.Leaving;StartMessage(67);return;}
            if(State.TrainingAllowance!.Remaining==0||State.Zeni<n.Fee)throw new InvalidOperationException("Training admission is no longer available.");
            State.Zeni-=n.Fee;n.AdmissionRemaining=State.TrainingAllowance.Remaining;State.TrainingAllowance.Remaining--;n.Wave=1;State.Dialogue=null;BeginBountyWave();return;
        }
        if(d.Choice==42&&n.Phase==PcOptionalTrainingPhase.Continue)
        {
            if(choice==0){n.Wave++;State.Dialogue=null;BeginBountyWave();}
            else{PayBounty();d.Choice=null;d.Money=PcOptionalTrainingRules.Payout(n.Wave,n.Fee);d.Operation++;PumpDialogue();}
            return;
        }
        throw new InvalidOperationException("No optional training choice.");
    }
    public void ChooseOptionalTraining(int command)
    {
        if(!OptionalTrainingMenuActive||command is <0 or >2)throw new InvalidOperationException("No optional training menu selection.");
        var n=State.Story!.OptionalTraining!;
        if(n.Phase==PcOptionalTrainingPhase.Root)
        {
            if(command==2){LeaveOptionalTraining();return;}
            if(command==1){n.Phase=PcOptionalTrainingPhase.KiSelection;n.KiSelection=0;ResetOptionalTrainingMenuCursor();return;}
            n.MenuCursor=null;
            n.Fee=PcOptionalTrainingRules.Fee(State.Party.Select(p=>p.ToRecord(Data)));n.Phase=PcOptionalTrainingPhase.FeeIntroduction;StartMessage(65);return;
        }
        if(!CanRunBounty)throw new InvalidOperationException("Finish battle presentation first.");
        if(command==0){n.ChoosingCards=true;n.Information=false;return;}
        if(command==1){TryRun();return;}n.Information=true;
    }
    public void LeaveOptionalTraining()
    {
        var n=State.Story?.OptionalTraining??throw new InvalidOperationException("No optional training owner.");
        if(State.Dialogue is not null)throw new InvalidOperationException("Finish the current dialogue first.");
        if(n.Phase==PcOptionalTrainingPhase.KiSelection){n.Phase=PcOptionalTrainingPhase.Root;n.Selection=0;n.KiSelection=0;ResetOptionalTrainingMenuCursor();return;}
        if(CanRunBounty){n.ChoosingCards=false;n.Information=false;return;}
        if(n.Phase!=PcOptionalTrainingPhase.Root)throw new InvalidOperationException("Cannot leave this training phase.");
        n.MenuCursor=null;n.Phase=PcOptionalTrainingPhase.Leaving;StartMessage(330);
    }
    private void BeginBountyWave()
    {
        var n=State.Story!.OptionalTraining!;n.Phase=PcOptionalTrainingPhase.Battle;n.ChoosingCards=false;n.Information=false;n.Selection=0;
        n.Roll=(int)(State.Ticks&7);n.Encounter=PcOptionalTrainingRules.Encounter(n.Door,n.Roll);BeginBattleCore(n.Encounter);
    }
    private void CompleteBountyVictory()
    {
        var n=State.Story!.OptionalTraining!;
        // Source reward mode40 skips XP and drops. Reuse the qualified common
        // field reconstruction (KO storage/status/item-context cleanup).
        FinishRun();BountyRoomSpawn();n.ChoosingCards=false;n.Information=false;
        if(n.Wave==10){n.AutomaticCashout=true;PayBounty();State.Dialogue=new(){Script=332,Money=PcOptionalTrainingRules.Payout(n.Wave,n.Fee)};PumpDialogue();}
        else{n.Phase=PcOptionalTrainingPhase.Continue;StartMessage(331);}
    }
    private void BountyRoomSpawn()
    {if(State.Story!.OptionalTraining!.Trainer!=null)return;var room=Data.Rooms.Single(r=>r.Door==State.Story!.OptionalTraining!.Door);State.X=room.SpawnX;State.Y=room.SpawnY;State.Facing=0;State.Flying=false;State.LastMovedTick=-1;State.SearchObjects=null;}
    private void PayBounty()
    {
        var n=State.Story!.OptionalTraining!;
        if(n.Phase is not(PcOptionalTrainingPhase.Continue or PcOptionalTrainingPhase.Battle))throw new InvalidOperationException("No unpaid course result.");
        State.Zeni=Math.Min((State.Zeni+PcOptionalTrainingRules.Payout(n.Wave,n.Fee))&65535,999);n.Phase=PcOptionalTrainingPhase.Cashout;
    }
    private void FleeBounty()
    {var n=State.Story!.OptionalTraining!;State.Zeni=(State.Zeni-n.Fee)&65535;FinishRun();BountyRoomSpawn();EndCourse();}
    private static void ValidateTrainingAllowance(PcSave s)
    {if(s.TrainingAllowance is{} a&&((uint)a.Map>=32||a.Remaining<0||a.Remaining>PcOptionalTrainingRules.Allowance(a.Map)))throw new InvalidDataException("Invalid optional training allowance.");}
    private static void ValidateOptionalTraining(PcGameData data,PcSave s)
    {
        var story=s.Story!;var n=story.OptionalTraining;var room=n is null?null:data.Rooms.SingleOrDefault(r=>r.Door==n.Door);
        if(n is null||room is null||!Enum.IsDefined(n.Phase)||!PcOptionalTrainingRules.Venues.Contains(n.Door)||n.Trainer==null&&(s.RoomDoor!=n.Door||s.Map!=room.Map)||s.Flying||s.PendingFieldScript is not null||s.TrainingAllowance is null||!room.Npcs.Any(p=>p.Id==n.Npc&&p.Id is 15 or 26 or 30)||n.Fee is not(0 or 10 or 20 or 30 or 40 or 50)||n.Wave is <0 or >10||n.AdmissionRemaining<0||n.Selection is <0 or >2||n.Roll is <0 or >7||n.X<0||n.Trainer==null&&n.X>=data.Map(room.Map).Width||n.Y<0||n.Trainer==null&&n.Y>=data.Map(room.Map).Height||n.Facing is <0 or >3||story.RemainingTicks!=0||typeof(PcStoryState).GetProperties().Any(p=>p.Name is not(nameof(PcStoryState.Stage) or nameof(PcStoryState.OptionalTraining) or nameof(PcStoryState.RemainingTicks))&&p.GetValue(story) is not null))throw new InvalidDataException("Invalid optional training owner.");
        if((n.Phase==PcOptionalTrainingPhase.KiExercise)!=(n.KiExercise is not null)||n.KiSelection is <0 or >8||n.Phase!=PcOptionalTrainingPhase.KiSelection&&n.KiSelection>=s.Party.Count)throw new InvalidDataException("Invalid Ki exercise ownership.");
        ValidateOptionalTrainingMenuCursor(data,s,n);
        var paid=n.Phase is PcOptionalTrainingPhase.Battle or PcOptionalTrainingPhase.Continue or PcOptionalTrainingPhase.Cashout;
        if(n.Phase==PcOptionalTrainingPhase.Continue&&n.Wave==10||paid!=(n.Wave>0)||n.Phase is PcOptionalTrainingPhase.FeeIntroduction or PcOptionalTrainingPhase.FeeConfirmation or PcOptionalTrainingPhase.ReserveRefusal&&n.Fee==0||n.ChoosingCards&&!paid||n.Information&&!paid||n.AutomaticCashout!=(n.Phase==PcOptionalTrainingPhase.Cashout&&n.Wave==10))throw new InvalidDataException("Invalid course phase operands.");
        var battle=n.Phase==PcOptionalTrainingPhase.Battle;
        if(battle?(s.Battle is null||s.Phase is not(PcPhase.Battle or PcPhase.Victory or PcPhase.Defeat)||s.Battle.Encounter!=n.Encounter||n.Encounter!=PcOptionalTrainingRules.Encounter(n.Door,n.Roll)):s.Phase!=PcPhase.Field||s.Battle is not null)throw new InvalidDataException("Invalid bounty battle.");
        if(n.Wave>0?(n.Fee==0||n.AdmissionRemaining==0||s.TrainingAllowance.Remaining!=n.AdmissionRemaining-1):n.AdmissionRemaining!=0||n.Encounter!=-1)throw new InvalidDataException("Invalid bounty admission receipt.");
        if(n.Phase==PcOptionalTrainingPhase.KiExercise){ValidateKiExercise(data,s,n.KiExercise!);return;}
        if(n.Phase is PcOptionalTrainingPhase.Root or PcOptionalTrainingPhase.KiSelection or PcOptionalTrainingPhase.Battle)
        {if(s.Dialogue is not null)throw new InvalidDataException("Conflicting optional training dialogue.");return;}
        var script=n.Phase switch{PcOptionalTrainingPhase.Offer=>29,PcOptionalTrainingPhase.FeeIntroduction or PcOptionalTrainingPhase.ReserveRefusal=>65,PcOptionalTrainingPhase.FeeConfirmation=>66,PcOptionalTrainingPhase.Continue=>331,PcOptionalTrainingPhase.Cashout=>n.AutomaticCashout?332:331,PcOptionalTrainingPhase.Leaving=>-1,_=>334};
        if(s.Dialogue is not{} d||(script==-1?d.Script is not(29 or 67 or 330):d.Script!=script)||d.Npc is not null||d.SourceValue is not null||d.SourceKind is not null||d.TargetValue is not null||d.GiftAttributes is not null||d.WaitTicks!=0||d.PendingGift is not null||d.Shop is not null||d.StopBeforeOperation is not null||d.LastConditionFlag!=0||d.UnportedEvent is not null||d.Money!=(n.Phase==PcOptionalTrainingPhase.Cashout?PcOptionalTrainingRules.Payout(n.Wave,n.Fee):0)||d.Choice is{} choice&&choice!=(n.Phase==PcOptionalTrainingPhase.Offer?6:n.Phase==PcOptionalTrainingPhase.FeeConfirmation?7:n.Phase==PcOptionalTrainingPhase.Continue?42:-1))throw new InvalidDataException("Invalid optional training dialogue.");
        var cursor=n.Phase switch
        {
            PcOptionalTrainingPhase.Offer=>d.Operation==1&&d.Choice is null||d.Operation==2&&d.Choice==6,
            PcOptionalTrainingPhase.FeeIntroduction=>d.Operation is >=0 and <=2&&d.Choice is null,
            PcOptionalTrainingPhase.FeeConfirmation=>d.Operation==0&&d.Choice==7,
            PcOptionalTrainingPhase.ReserveRefusal=>d.Operation==4&&d.Choice is null,
            PcOptionalTrainingPhase.Continue=>d.Operation==0&&d.Choice is null||d.Operation==1&&d.Choice==42,
            PcOptionalTrainingPhase.Cashout=>d.Operation==(n.AutomaticCashout?0:2)&&d.Choice is null,
            PcOptionalTrainingPhase.Leaving=>d.Operation==(d.Script==29?3:0)&&d.Choice is null,
            _=>d.Operation==0&&d.Choice is null
        };
        if(!cursor)throw new InvalidDataException("Invalid course dialogue cursor.");
    }
}
