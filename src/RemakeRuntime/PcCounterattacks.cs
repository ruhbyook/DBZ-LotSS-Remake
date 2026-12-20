using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeCore.Battle.Power;

namespace DbzLotss.RemakeRuntime;

public static class PcCounterattacks
{
    private static long Power(BattleRecord fighter) => CardBattlePower.CalculateEffectiveBattlePower(
        fighter, id => CardBattlePower.IsSpecialCardAttribute(CardBattlePower.GetOriginalCardAttribute(id))) & 0xFFFFFF;

    // Ordinary table/ratio physical effects all share the below20 counter gate.
    // Preserve the separate83 and special-card overlays, which do not share it.
    public static byte PhysicalGateEffect(BattleRecord actor, BattleRecord defender, bool enemy)
    {
        if((enemy?defender:actor).CardId==83)return 0x6B;
        var flags=(CardBattlePower.IsSpecialCardAttribute(CardBattlePower.GetOriginalCardAttribute(actor.CardId))?1:0)|
            (CardBattlePower.IsSpecialCardAttribute(CardBattlePower.GetOriginalCardAttribute(defender.CardId))?2:0);
        return flags==0?(byte)0x1F:(byte)(0x6C+flags);
    }

    // Original05:8BED readiness boundary and05:BBF1. Read the latch without advancing it.
    public static bool Permitted(BattleRecord actor, BattleRecord defender, BattleResultState result,
        byte effect, byte latch, byte mode, byte flow, byte staged)
    {
        if (actor.CurrentHp == 0 || (actor.SlotFlags & 64) == 0 || defender.CurrentHp == 0 ||
            (defender.SlotFlags & 64) == 0 || (mode & 2) != 0 ||
            result.HitCount != 0 && result.Rank >= 2 || (flow & 8) != 0 ||
            defender.StatusCounter >= 128 || actor.ActionId != 0 || effect >= 32 ||
            CardBattlePower.IsSpecialCardAttribute(CardBattlePower.GetOriginalCardAttribute(defender.CardId)) || staged == 2)
            return false;
        return (latch & 3) < (Power(actor) >= Power(defender) ? 2 : 1);
    }

    // Counter mode selects the defender's first physical side data and defense card.
    // Its queued action/card fields are never replaced by this calculation.
    public static BattleResultState Calculate(PcGameData data, BattleRecord counterActor, BattleRecord target,
        byte modifier, byte gohanState, bool enemy, int encounter, byte staged, int repeat)
    {
        var physical = data.Actor(counterActor.CardId).Skills.Single(s => s.Slot == 0);
        var damage = DamageFormula.Calculate(new()
        {
            AttackerEffectiveBattlePower = Power(counterActor), DefenderEffectiveBattlePower = Power(target),
            AttackCardValue = counterActor.CardDefense, DefenseCardValue = target.CardDefense,
            DefenseRepeatCounter = repeat, AttackScale = physical.Scale, AttackScaleModifier = modifier,
            DoubleAttackScale = PcGohanReactions.DoublesScale(counterActor, enemy, gohanState),
            DefenseScale = target.DefenseScale, TargetMaxHp = target.MaxHp, Entry = DamageFormulaEntry.ShiftBy3
        });
        var rank = damage.Rank;
        if ((encounter & 0xFE) == 0x38 && CardBattlePower.GetOriginalCardClass(target.CardId) == 15) rank &= 1;
        else if (encounter == 5 && !enemy) rank = staged < 2 ? rank & 1 : staged == 2 ? rank < 2 ? 1 : 3 : rank;
        return BattleResultState.FromDamage(damage.Damage, 1, Math.Max(1, rank));
    }
}

public sealed partial class PcSession
{
    private void ApplyCounterattack(BattleRecord[] players, BattleRecord[] enemies, int index, bool enemy,
        int targetIndex, BattleResultState previous, byte effect, byte latch, byte modifier, bool followUp,
        DbzLotss.RemakeCore.Random.OriginalRandomState? random = null, int? parentEvent = null)
    {
        var battle = State.Battle!;
        var original = (enemy ? enemies : players)[index];
        var defender = (enemy ? players : enemies)[targetIndex];
        var mode = (byte)((enemy ? 1 : 0) | (followUp ? 8 : 0));
        if (!PcCounterattacks.Permitted(original, defender, previous, effect, latch, mode, 0, (byte)battle.RaditzStage)) return;
        var reversed = !enemy;
        var repeated = new RepeatedTargetState(battle.RepeatedSide, battle.RepeatedTarget, battle.RepeatedCount)
            .Select(reversed ? (byte)1 : (byte)0, (ushort)((enemy ? targetIndex : index) * 32),
                (ushort)(battle.Enemies[enemy ? index : targetIndex].FormationSlot * 32));
        battle.RepeatedSide = repeated.Side; battle.RepeatedTarget = repeated.TargetRecordOffset; battle.RepeatedCount = repeated.Count;
        var result = PcCounterattacks.Calculate(Data, defender, original, modifier, battle.GohanState,
            reversed, battle.Encounter, (byte)battle.RaditzStage, repeated.Count);
        var nativeCounter = CaptureNativePhysicalContinuation(players, enemies, targetIndex, reversed, index,
            result, modifier, latch, (byte)battle.RaditzStage, repeated.Count, random, parentEvent,
            DbzLotss.RemakeCore.Content.Effects.EffectPhysicalContinuationKind.Counter, followUp);
        var before = original.CurrentHp;
        PostDamageController.Apply(original, result, enemy ? BattleSide.Opponent : BattleSide.Player,
            scenarioId: battle.Encounter, bodySwitchState: State.Story?.GinyuSolo?.BodyState ?? 0);
        if (!reversed) PcFriezaThreshold.Apply(original, result);
        battle.AppendEvent(new(targetIndex, reversed, index, 0, before - original.CurrentHp, false,
            original.CurrentHp == 0, PcBattleEventKind.Counterattack));
        if (nativeCounter is not null)
            (battle.NativeSkills ??= []).Add(battle.Events.Count - 1, nativeCounter);
        // Counter presentation uses the reversed fighter's ordinary physical
        // selection card/latch. Its defense card belongs only to damage math.
        var power=CardBattlePower.CalculateEffectiveBattlePower(defender,id=>(CardBattlePowerAttribute(id)&128)!=0)&0xFFFFFF;
        var opposingPower=CardBattlePower.CalculateEffectiveBattlePower(original,id=>(CardBattlePowerAttribute(id)&128)!=0)&0xFFFFFF;
        RecordPhysicalVisual(defender,original,result,latch,power,opposingPower,reversed);
        // The original attack's outer completion owns Ki, upkeep and turn progress.
        // Body/form/KO contact cleanup still runs at that same boundary.
    }
}
