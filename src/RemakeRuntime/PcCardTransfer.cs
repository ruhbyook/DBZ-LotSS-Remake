using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Power;
namespace DbzLotss.RemakeRuntime;

public sealed record PcCardTransferRound(byte Mode,int Actor=-1,int Recipient=-1);
public static class PcCardTransfer
{
    private static readonly byte[] modes=[128,129,130,128,129,130,128,129]; //05:AD95.
    public static bool ValidLatch(byte value)=>value==0||value is >=128 and <=131;
    public static PcCardTransferRound Prepare(IReadOnlyList<BattleRecord> players,byte clock,byte attackLatch,byte previous,out byte persistent)
    {
        if(!ValidLatch(previous)||players.Count>9)throw new ArgumentException("Invalid card-transfer context.");
        persistent=previous;
        var actor=Enumerable.Range(0,players.Count).FirstOrDefault(i=>(players[i].SlotFlags&64)!=0&&CardBattlePower.GetOriginalCardClass(players[i].CardId)==15,-1);
        if(actor<0||players[actor].CardId!=80||players[actor].Control<128)return new(0);
        var mode=modes[clock&7];
        if(mode!=128)
        {
            if(previous<128)persistent=(byte)(128+((clock&3)==0?0:1));
            return new(mode,actor);
        }
        if(players.Count(p=>(p.SlotFlags&64)!=0&&p.Control>=128)>=2){players[actor].Control=0;return new(mode,actor);}
        // Scan all nine physical slots, wrapping atC20. An unassigned ally
        // receives the defensive card and a terminalF0 marker, not a free attack.
        var first=(attackLatch&96)>>5;
        for(var n=0;n<9;n++)
        {
            var target=(first+n)%9;
            if(target>=players.Count||target==actor||(players[target].SlotFlags&64)==0||players[target].OriginalRosterIndex is >=11 and <128)continue;
            var from=players[actor];var to=players[target];to.Control=240;
            to.CardAttack=from.CardAttack;to.CardDefense=from.CardDefense;to.Mode=from.Mode;from.Control=0;
            return new(131,actor,target);
        }
        // PC correction: the source05:AD3D scan wraps forever when no other
        // eligible record exists. Use the existing refusal result instead:
        // release Vegeta's order, retain Ki/RNG/latch and finish the round.
        players[actor].Control=0;return new(mode,actor);
    }
    public static int? ForcedActor(IReadOnlyList<BattleRecord> players,byte previous,out byte persistent)
    {
        persistent=previous;if(previous!=129)return null;persistent=130;
        for(var i=0;i<players.Count;i++)if(CardBattlePower.GetOriginalCardClass(players[i].CardId)==15)return i;
        return null;
    }
}
public sealed partial class PcSession
{
    // The PC battle owner advances its saved clock independently of order input.
    public void TickBattleClock()
    {
        if (SaiyanAmbushActive || HandChangeActive || BattleRecoveryActive || State.Phase != PcPhase.Battle || CardUtilityActive) throw new InvalidOperationException("No active battle clock.");
        if(State.Battle?.PlanningCursor is{HoldTicks:>0} cursor)cursor.HoldTicks--;
        // Combat rolls use the campaign clock. Keep it in step with the
        // underlying move even when repeated custom pictures are skipped.
        int elapsed = State.Battle?.Presentation is {} move ? NextAttackFrame(move) - move.Frame : 1;
        var nextTicks = checked(State.Ticks + elapsed);
        if (State.Battle is { Presentation: { } presentation } battle && presentation.Frame == presentation.Frames - 1)
            ApplyBattleCompletionClockReset(battle, presentation);
        TickIdleNativeGraphicsClock();
        State.Ticks = nextTicks;
    }
}
