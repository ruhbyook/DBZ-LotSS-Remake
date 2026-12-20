using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Damage;

namespace DbzLotss.RemakeRuntime;

public static class PcAttackGroups
{
    public static bool Marked(BattleRecord actor) => (actor.SlotFlags & 16) != 0 || (actor.Control & 8) != 0;
    public static int[] Eligible(IReadOnlyList<BattleRecord> targets, bool enemy, IReadOnlyList<int>? formation = null) =>
        Enumerable.Range(0, targets.Count).Where(i => (targets[i].SlotFlags & 64) != 0 && (!enemy || targets[i].Control >= 128))
            .OrderBy(i => enemy || formation is null ? i : formation[i]).ToArray();
    public static bool Forced(int action) => TurnPrioritySelector.IsSpecialMarkerAction(checked((byte)action));
}
public enum PcContinuationKind { None, Physical, Projectile, RetainedProjectile }
public readonly record struct PcAttackContinuation(PcContinuationKind Kind, int Count)
{
    public byte SourceMode14C2 { get; init; }
    public ushort SourceFlags1527 { get; init; }
    public byte SourceFlowAnd { get; init; }
}
public static class PcAttackContinuations
{
    public static PcAttackContinuation Select(BattleRecord actor, BattleRecord target, int action,
        BattleResultState result, byte latch, byte staged, bool enemy, bool grouped, bool restored = false)
    {
        if(grouped || actor.CurrentHp == 0 || (actor.SlotFlags & 64) == 0 || target.CurrentHp == 0 || (target.SlotFlags & 64) == 0) return default;
        var flags27 = (byte)(!restored && (action is 23 or 24 or 50 || action == 63 && actor.CardId == 33) ? 32 : 0);
        var flags28 = (byte)(!restored && action is 19 or 50 or 55 ? 128 : 0);
        // A52E restores a giant before skill flags are applied. Effect51 still
        // takes its retained-damage continuation, but without those flags.
        var effect=(byte)(action+31);
        var gate=PhysicalFollowUpGate.Evaluate(actor,target,result,effect,latch,enemy?(byte)1:(byte)0,0,staged,flags27,flags28);
        if(!gate.Succeeded)return default;
        return new(action==50?PcContinuationKind.RetainedProjectile:action is 23 or 24?PcContinuationKind.Projectile:PcContinuationKind.Physical,gate.Count)
        {
            SourceMode14C2 = gate.ModeFlags,
            SourceFlags1527 = (ushort)(flags27 | flags28 << 8),
            SourceFlowAnd = (byte)((gate.ModeFlags & 8) != 0 ? 0xBF : 0xFF)
        };
    }
}
public sealed partial class PcSession
{
    public const int AllBattleTargets = -1;
    public IReadOnlyList<int> BattleOrderTargets(int player, int card, int skill)
    {
        if(State.Phase!=PcPhase.Battle || State.Battle is not{ScouterScan:null} battle || battle.EventCursor!=battle.Events.Count || !AvailableSkills(player,card).Contains(skill))return [];
        var targets=battle.Enemies.Select((p,i)=>(p,i)).Where(v=>v.p.Hp>0&&!v.p.Unavailable&&v.p.BattlePresent).Select(v=>v.i).ToList();
        if (skill == GrabSkill && card == -1) return targets.Contains(0) ? [0] : [];
        // Jump exercises own their single opponent and direct card handler.
        if(InKingKaiTraining||InGravityTraining||InPiccoloTraining)return targets;
        // 01:9C4A..9CC5 routes favorite/Z/status-marked physical cards
        // to all-target confirmation;01:A0B3 stores control88. The PC
        // confirms that group through its original prompt, without an enemy cursor.
        // 01:9EF0..9F3B also marks forced group skills before targeting.
        // Beginning/continuing Spirit Bomb uses its separate source branch.
        var actor=State.Party[player].ToRecord(Data);
        // Project fighters share the displayed card affinity, but their skill
        // slots do not refer to the template actor's campaign action list.
        bool custom=ModHero(player)!=null;
        var charging=!custom&&State.Party[player].Id==58&&skill==6;
        if(targets.Count!=0&&skill>=0&&!charging&&
            ((actor.SlotFlags&16)!=0||State.Hand[card].Style==7||
             State.Hand[card].Style!=5&&State.Hand[card].Style==actor.FavoriteCardStyle||
             !custom&&PcAttackGroups.Forced(Data.ResolveAction(actor.CardId,skill,State.Hand[card].Attack).ActionId)))
            return [AllBattleTargets];
        return targets;
    }
}
