using System.Text.Json;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Random;

namespace DbzLotss.RemakeRuntime;

public static class PcPlayerRunRules
{
    // 03:801D/8034 sums at24 bits,then01:C129 divides by original counts.
    public static int Threshold(IReadOnlyList<BattleRecord> players,IReadOnlyList<BattleRecord> enemies)
    {
        var ready=players.Where(p=>(p.SlotFlags&0xC0)==0xC0).ToArray();
        var party=ready.Length==0?0xFFFFFF:(ready.Sum(p=>p.BaseBattlePower)&0xFFFFFF)/ready.Length;
        var foes=enemies.Count==0?0xFFFFFF:(enemies.Where(p=>(p.SlotFlags&64)!=0).Sum(p=>p.BaseBattlePower)&0xFFFFFF)/enemies.Count;
        // 03:80CC/8123 subtract HIGH words first,then LOW with carry.
        // Keep that source quirk instead of replacing it with a32-bit compare.
        static bool AtLeast(long left,long right)=>(left&65535)-(right&65535)-(left>>16<right>>16?1:0)>=0;
        return !AtLeast(party,foes)?25:!AtLeast(party,foes*2)?40:!AtLeast(party,foes*4)?50:77;
    }
    // 00:82C7 advances attack until low7 is at most100,including100.
    public static byte Roll(OriginalRandomState random)
    {for(var i=0;i<128;i++){var roll=(byte)(random.AdvanceAttack()&127);if(roll<101)return roll;}throw new InvalidDataException("Run random rejection did not terminate.");}
}

public sealed partial class PcSession
{
    public bool CanAttemptRun=>!ItemActivationActive&&State.RunResult is null&&(CanOpenBattleItems||CanRunBounty)&&PlanningPlayers.Count>0;
    public bool TryRun()
    {
        if(!CanAttemptRun)throw new InvalidOperationException("Complete battle presentation before running.");
        var copy=new PcSession(Content,JsonSerializer.Deserialize<PcSave>(Save())!);var b=copy.State.Battle!;
        // Scripted story battles use original no-run control40. Training Stop
        // is owned by its existing training menu rather than this command.
        if(copy.InBountyCourse){copy.FleeBounty();State=copy.State;return true;}
        var success=false;
        if(copy.State.Story is null)
        {
            var random=copy.Random();var roll=PcPlayerRunRules.Roll(random);copy.Keep(random);
            success=roll<PcPlayerRunRules.Threshold(copy.State.Party.Select(p=>p.ToRecord(Data)).ToArray(),b.Enemies.Select(p=>p.ToRecord(Data)).ToArray())&&!b.RunFailureLatched;
        }
        // Script17hex overrides native12's40 with20: this optional early
        // Cui contact always permits Run,without drawing an escape roll.
        else if(copy.NamekWarriorBattleActive||copy.State.Story?.Cui is{Contact:true,Phase:PcNamekCuiPhase.Battle})success=!b.RunFailureLatched;
        if(!success)
        {
            // 01:988C/C492: no enemy round; every hand card loses one point.
            // The signed failure bit stays set until actual round restoration.
            b.RunFailureLatched=true;
            for(var i=0;i<copy.State.Hand.Count;i++){var c=copy.State.Hand[i];copy.State.Hand[i]=c with{Attack=(byte)Math.Max(1,c.Attack-1),Defense=(byte)Math.Max(1,c.Defense-1)};}
        }
        else
        {
            if(copy.NamekWarriorBattleActive||copy.State.Story?.Cui is{Contact:true,Phase:PcNamekCuiPhase.Battle})copy.State.Story=null;
            copy.FinishRun();
        }
        State=copy.State;return success;
    }
    private void FinishRun()
    {
        var b=State.Battle!;RestoreBattlePower(normalizeGiants:false);RemoveVegetaSupport(b);
        // Retain Run's existing separate battle-scratch reset. The shared
        // source field-record cleanup preserves its own C7 entry flags and
        // reloads physical identity Rage/storage without awarding rewards.
        foreach(var fighter in State.Party)fighter.StatusGate=0;
        CleanupFieldBattleReturn(highFlagsOnly:false);
        State.Battle=null;State.Phase=PcPhase.Field;State.EncounterDelay=59;
        LeaveModEvent();
    }
}
