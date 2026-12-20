using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeCore.Battle.Power;

namespace DbzLotss.RemakeCore.Battle;

public readonly record struct FollowUpGateResult(int Count, byte ModeFlags, byte FlowFlags)
{
    public bool Succeeded => Count != 0;
}

/// <summary>The $85:BA8B continuation gate. Reads the current RNG latch without advancing it.</summary>
public static class PhysicalFollowUpGate
{
    public static FollowUpGateResult Evaluate(BattleRecord actor, BattleRecord target,
        BattleResultState previous, byte effectId, byte randomLatch, byte modeFlags,
        byte flowFlags, byte stagedMode, byte flags1527, byte flags1528)
    {
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(previous);
        var failure = new FollowUpGateResult(0, modeFlags, flowFlags);
        if (stagedMode == 2 || (flowFlags & 8) != 0 || (modeFlags & 2) != 0) return failure;
        if ((flags1528 & 0x80) != 0)
        {
            if (previous.HitCount != 0 && previous.Rank == 0) return failure;
        }
        else if ((flags1527 & 0x20) != 0)
        {
            if (previous.HitCount != 0) return failure;
            // This tail-call to $B62C does not set mode bit 3 or clear flow bit 6.
            var count = actor.ActionMetadata == 0xFF ? 2 :
                unchecked((byte)(actor.ActionMetadata - target.PriorityValue)) >= (randomLatch & 15) ? 1 : 0;
            return new(count, modeFlags, flowFlags);
        }
        else if (effectId is 0x2A or 0x5F or 0x2C or 0x3A or 0x3D or 0x5A or 0x48 or 0x4B or 0x4D or 0x59)
            return failure;

        // $B582 returns (attribute & $80) XOR $80: normal forms pass, flagged forms do not.
        if (CardBattlePower.IsSpecialCardAttribute(CardBattlePower.GetOriginalCardAttribute(actor.CardId))) return failure;
        if (effectId != 0x51)
        {
            var chance = (10 + actor.Level + actor.PriorityValue) & 0xFF;
            // SEC precedes each subtraction; only the second borrow is tested.
            chance = (chance - DamageFormula.NormalizeCardValue(actor.CardAttack)) & 0xFF;
            if (chance < target.Level) return failure;
            chance = Math.Min(chance - target.Level, 24);
            var mask = effectId is 0x2F or 0x43 ? 15 : 31;
            if ((randomLatch & mask) >= chance) return failure;
        }
        return new(1, (byte)(modeFlags | 8), (byte)(flowFlags & 0xBF));
    }
}
